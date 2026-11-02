using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace CQC.Game.Audio.Debugging
{
    /// <summary>
    /// RadioCommsTest scene: plays announcement recordings through the Announcer mixer group so the radio-comms
    /// effects can be tuned by ear. Enter Play Mode, open Window > Audio > Audio Mixer, tick "Edit in Play Mode" and
    /// change the Announcer effects while lines play. A background bed (routed through SFX) lets you hear the voice
    /// over a busy mix and the music duck. In the Editor the clip list refills from the pipeline folders on Play.
    /// </summary>
    public sealed class RadioCommsTestDriver : MonoBehaviour
    {
        [SerializeField] private AudioMixerGroup announcerGroup;
        [Tooltip("Plays the voice with no comms effects, for A/B comparison. Use Master.")]
        [SerializeField] private AudioMixerGroup cleanGroup;
        [SerializeField] private AudioMixerGroup bedGroup;
        [Tooltip("Looping background played under the voice (ambience, engines, combat).")]
        [SerializeField] private AudioClip bedClip;
        [SerializeField] private List<AudioClip> clips = new();
        [Tooltip("Folders scanned for recordings on Play (Editor only).")]
        [SerializeField] private string[] clipFolders = { "Assets/Audio/AnnouncementPipeline/Staging", "Assets/Audio/Announcements" };
        [SerializeField] private float gapSeconds = 0.6f;

        private AudioSource m_Voice;
        private AudioSource m_Bed;
        private int m_Index;
        private bool m_Clean;
        private bool m_Repeat;
        private float m_NextRepeatTime = -1f;
        private Vector2 m_Scroll;

        private void Awake()
        {
#if UNITY_EDITOR
            RefreshClips();
#endif
            m_Voice = gameObject.AddComponent<AudioSource>();
            m_Voice.playOnAwake = false;
            m_Voice.spatialBlend = 0f;
            m_Bed = gameObject.AddComponent<AudioSource>();
            m_Bed.playOnAwake = false;
            m_Bed.loop = true;
            m_Bed.spatialBlend = 0f;
            m_Bed.outputAudioMixerGroup = bedGroup;
            m_Bed.clip = bedClip;
        }

        private void Update()
        {
            if (!m_Repeat || m_Voice.isPlaying)
                return;
            if (m_NextRepeatTime < 0f)
                m_NextRepeatTime = Time.unscaledTime + gapSeconds;
            else if (Time.unscaledTime >= m_NextRepeatTime)
                Play(m_Index);
        }

        private void Play(int index)
        {
            if (clips.Count == 0)
                return;
            m_Index = (index % clips.Count + clips.Count) % clips.Count;
            m_Voice.outputAudioMixerGroup = m_Clean ? cleanGroup : announcerGroup;
            m_Voice.clip = clips[m_Index];
            m_Voice.Play();
            m_NextRepeatTime = -1f;
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(16, 16, 460, Screen.height - 32), GUI.skin.box);
            GUILayout.Label("Radio comms test — Audio Mixer > Edit in Play Mode, tweak the Announcer group");
            GUILayout.Label(clips.Count == 0 ? "No recordings found. Record some in the Announcement Voice Pipeline."
                : $"{m_Index + 1}/{clips.Count}: {clips[m_Index].name}" + (m_Voice.isPlaying ? "  ▶" : ""));

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("◀ Prev")) Play(m_Index - 1);
            if (GUILayout.Button("Play")) Play(m_Index);
            if (GUILayout.Button("Next ▶")) Play(m_Index + 1);
            if (GUILayout.Button("Stop")) { m_Repeat = false; m_Voice.Stop(); }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            m_Repeat = GUILayout.Toggle(m_Repeat, "Repeat");
            bool clean = GUILayout.Toggle(m_Clean, "Clean (bypass comms)");
            if (clean != m_Clean) { m_Clean = clean; m_Voice.outputAudioMixerGroup = m_Clean ? cleanGroup : announcerGroup; }
            bool bed = GUILayout.Toggle(m_Bed.isPlaying, "Background bed");
            if (bed != m_Bed.isPlaying) { if (bed && m_Bed.clip != null) m_Bed.Play(); else m_Bed.Stop(); }
            GUILayout.EndHorizontal();

#if UNITY_EDITOR
            if (GUILayout.Button("Rescan recordings")) RefreshClips();
#endif
            m_Scroll = GUILayout.BeginScrollView(m_Scroll);
            for (int i = 0; i < clips.Count; i++)
                if (clips[i] != null && GUILayout.Button(clips[i].name, GUI.skin.label)) Play(i);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

#if UNITY_EDITOR
        private void RefreshClips()
        {
            var folders = new List<string>();
            foreach (string folder in clipFolders)
                if (UnityEditor.AssetDatabase.IsValidFolder(folder))
                    folders.Add(folder);
            if (folders.Count == 0)
                return;
            clips.Clear();
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:AudioClip", folders.ToArray()))
                clips.Add(UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)));
            m_Index = Mathf.Clamp(m_Index, 0, Mathf.Max(0, clips.Count - 1));
        }
#endif
    }
}
