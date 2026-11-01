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
        [SerializeField] private SoundCue cardSlam;
        [Tooltip("A ship's name tag lands. Plays once per ship.")]
        [SerializeField] private SoundCue tagLand;
        [Tooltip("Each 3-2-1 beat.")]
        [SerializeField] private SoundCue countdownBeat;
        [SerializeField] private SoundCue go;

        private MatchIntroSequence m_Intro;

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
        }

        private void OnBeat(MatchIntroBeat beat)
        {
            var cue = beat switch
            {
                MatchIntroBeat.CardSlam => cardSlam,
                MatchIntroBeat.TagLand => tagLand,
                MatchIntroBeat.CountdownBeat => countdownBeat,
                MatchIntroBeat.Go => go,
                _ => null,
            };
            Sound.Player.Play(cue, Vector2.zero, this);
        }
    }
}
