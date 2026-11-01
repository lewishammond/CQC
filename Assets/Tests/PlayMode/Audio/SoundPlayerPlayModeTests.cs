using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.TestTools;

namespace CQC.Game.Audio.PlayMode.Tests
{
    public sealed class SoundPlayerPlayModeTests
    {
        private GameObject m_PlayerObject;
        private SoundPlayer m_Player;
        private AudioClip m_Clip;
        private readonly List<Object> m_Made = new();
        private GameObject m_PausedGlobalAudio;

        [SetUp]
        public void SetUp()
        {
            // The always-on hooks (ambience, menus) would otherwise play into this test's player and skew its counts.
            var gate = Object.FindAnyObjectByType<SoundLoadGate>();
            var global = gate != null ? gate.transform.Find("GlobalAudio") : null;
            if (global != null && global.gameObject.activeSelf)
            {
                m_PausedGlobalAudio = global.gameObject;
                m_PausedGlobalAudio.SetActive(false);
            }

            m_Clip = AudioClip.Create("test", 44100, 1, 44100, false);
            m_Made.Add(m_Clip);
            m_PlayerObject = new GameObject("TestSoundPlayer");
            m_PlayerObject.SetActive(false);
            m_Player = m_PlayerObject.AddComponent<SoundPlayer>();
            SetField(m_Player, "voiceCount", 8);
            m_PlayerObject.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(m_PlayerObject);
            if (m_PausedGlobalAudio != null)
                m_PausedGlobalAudio.SetActive(true);
            m_PausedGlobalAudio = null;
            foreach (var made in m_Made)
                Object.Destroy(made);
            m_Made.Clear();
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private SoundCue MakeCue(int maxAtOnce = 4, float minGap = 0f, int importance = 128, bool withClip = true)
        {
            var cue = ScriptableObject.CreateInstance<SoundCue>();
            m_Made.Add(cue);
            cue.SetLoadedClipsForTests(withClip ? new AudioResource[] { m_Clip } : new AudioResource[0]);
            SetField(cue, "maxAtOnce", maxAtOnce);
            SetField(cue, "minGap", minGap);
            SetField(cue, "importance", importance);
            return cue;
        }

        private int Busy()
        {
            var count = 0;
            foreach (var voice in m_Player.Voices)
                if (voice.IsBusy)
                    count++;
            return count;
        }

        [UnityTest]
        public IEnumerator PlayTakesAVoiceAndRecordsIt()
        {
            m_Player.Play(MakeCue(), Vector2.zero, m_Player);
            yield return null;
            Assert.AreEqual(1, Busy());
            Assert.AreEqual(1, m_Player.HistoryCount);
            Assert.IsFalse(m_Player.GetHistory(0).Dropped);
        }

        [Test]
        public void CueWithoutClipsIsDropped()
        {
            m_Player.Play(MakeCue(withClip: false), Vector2.zero, m_Player);
            Assert.AreEqual(0, Busy());
            Assert.IsTrue(m_Player.GetHistory(0).Dropped);
        }

        [Test]
        public void CueWhoseClipsAreNotLoadedIsDroppedAsNotLoaded()
        {
            var cue = ScriptableObject.CreateInstance<SoundCue>();
            m_Made.Add(cue);
            SetField(cue, "clipReferences", new[] { new UnityEngine.AddressableAssets.AssetReferenceT<AudioResource>("0123456789abcdef0123456789abcdef") });
            m_Player.Play(cue, Vector2.zero, m_Player);
            Assert.AreEqual(0, Busy());
            Assert.AreEqual(SoundPlayer.DropReason.NotLoaded, m_Player.GetHistory(0).Reason);
        }

        [UnityTest]
        public IEnumerator LibraryFindsAndLoadsEveryAddressableCue()
        {
            SoundLibrary.StartLoading();
            var deadline = Time.realtimeSinceStartup + 60f;
            while (!SoundLibrary.IsLoaded && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.IsTrue(SoundLibrary.IsLoaded, "sounds did not finish loading");
            Assert.IsFalse(SoundLibrary.HasFailed);
            Assert.Greater(SoundLibrary.CueCount, 0, "no Addressable cues were found, so nothing would play");
        }

        [Test]
        public void NullCueIsIgnored()
        {
            m_Player.Play(null, Vector2.zero, m_Player);
            Assert.AreEqual(0, Busy());
        }

        [Test]
        public void MinGapDropsAQuickSecondPlay()
        {
            var cue = MakeCue(minGap: 5f);
            m_Player.Play(cue, Vector2.zero, m_Player);
            m_Player.Play(cue, Vector2.zero, m_Player);
            Assert.AreEqual(1, Busy());
            Assert.IsTrue(m_Player.GetHistory(0).Dropped);
        }

        [Test]
        public void MaxAtOnceCutsTheOldestCopy()
        {
            var cue = MakeCue(maxAtOnce: 2);
            for (var i = 0; i < 5; i++)
                m_Player.Play(cue, Vector2.zero, m_Player);
            // Cut copies fade out briefly (no click) on their own voice, so count only the ones still sounding.
            var sounding = 0;
            foreach (var voice in m_Player.Voices)
                if (voice.IsBusy && !voice.IsFading)
                    sounding++;
            Assert.AreEqual(2, sounding);
        }

        [Test]
        public void FullPoolStealsFromLessImportantCueOnly()
        {
            var weak = MakeCue(maxAtOnce: 8, importance: 10);
            for (var i = 0; i < 8; i++)
                m_Player.Play(weak, Vector2.zero, m_Player);
            Assert.AreEqual(8, Busy());

            var weakerStill = MakeCue(importance: 5);
            m_Player.Play(weakerStill, Vector2.zero, m_Player);
            Assert.IsTrue(m_Player.GetHistory(0).Dropped, "a less important cue must not steal a voice");

            var strong = MakeCue(importance: 200);
            m_Player.Play(strong, Vector2.zero, m_Player);
            Assert.IsFalse(m_Player.GetHistory(0).Dropped);
            Assert.AreEqual(8, Busy());
        }

        [UnityTest]
        public IEnumerator StoppedLoopFreesItsVoice()
        {
            var follow = new GameObject("follow").transform;
            m_Made.Add(follow.gameObject);
            var loop = m_Player.StartLoop(MakeCue(), follow, m_Player);
            yield return null;
            Assert.IsTrue(loop.IsPlaying);
            loop.Stop(0f);
            yield return null;
            yield return null;
            Assert.IsFalse(loop.IsPlaying);
            Assert.AreEqual(0, Busy());
        }

        [UnityTest]
        public IEnumerator StaleLoopHandleIsHarmlessAfterVoiceIsReused()
        {
            var follow = new GameObject("follow").transform;
            m_Made.Add(follow.gameObject);
            var loop = m_Player.StartLoop(MakeCue(), follow, m_Player);
            loop.Stop(0f);
            yield return null;
            yield return null;
            m_Player.Play(MakeCue(), Vector2.zero, m_Player);
            loop.Stop(0f); // must not stop the new sound
            yield return null;
            Assert.IsFalse(loop.IsPlaying);
            Assert.AreEqual(1, Busy());
        }
    }
}
