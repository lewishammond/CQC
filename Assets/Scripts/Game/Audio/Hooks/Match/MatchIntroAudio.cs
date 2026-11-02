using CQC.Game.GameModes;
using CQC.Game.UI.MatchIntro;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Sounds for the match intro (mode card, ship tags, 3-2-1, GO). Lives on the GlobalAudio prefab and
    /// subscribes the moment an intro starts, so no beat is missed. Every cue should be "Heard Everywhere".
    /// </summary>
    public sealed class MatchIntroAudio : MonoBehaviour
    {
        [Tooltip("Default intro music when the mode card slams in (a game mode description can override it). Fades out across the countdown, silent by GO.")]
        [SerializeField] private SoundCue cardSlam;
        [Tooltip("A ship's name tag lands. Plays once per ship.")]
        [SerializeField] private SoundCue tagLand;
        [Tooltip("Each 3-2-1 beat.")]
        [SerializeField] private SoundCue countdownBeat;
        [SerializeField] private SoundCue go;

        private MatchIntroSequence m_Intro;
        private SoundLoop m_Music;

        private void OnEnable() => MatchIntroSequence.Started += OnStarted;

        private void OnDisable()
        {
            MatchIntroSequence.Started -= OnStarted;
            Unwatch();
        }

        private void OnStarted(MatchIntroSequence intro)
        {
            Unwatch();
            m_Intro = intro;
            m_Intro.Beat += OnBeat;
        }

        private void Unwatch()
        {
            if (m_Intro != null)
                m_Intro.Beat -= OnBeat;
            m_Intro = null;
            m_Music.Stop(0.3f);
            m_Music = default;
        }


        private void OnBeat(MatchIntroBeat beat)
        {
            if (beat == MatchIntroBeat.CardSlam)
            {
                m_Music.Stop(0.3f);
                var mode = m_Intro != null ? m_Intro.ModeAsset as GameModeDescription : null;
                var music = mode != null && mode.IntroMusic != null ? mode.IntroMusic : cardSlam;
                m_Music = Sound.Player.PlayTracked(music, Vector2.zero, this);
                if (mode != null)
                    Sound.Player.Play(mode.AnnouncerLine, Vector2.zero, this);
                return;
            }
            if (beat == MatchIntroBeat.CountdownStart)
            {
                m_Music.Stop(Mathf.Max(0.05f, m_Intro.CountdownSeconds));
                return;
            }
            if (beat == MatchIntroBeat.Go)
                m_Music.Stop(0.05f);

            var cue = beat switch
            {
                MatchIntroBeat.TagLand => tagLand,
                MatchIntroBeat.CountdownBeat => countdownBeat,
                MatchIntroBeat.Go => go,
                _ => null,
            };
            Sound.Player.Play(cue, Vector2.zero, this);
        }
    }
}
