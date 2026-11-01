using CQC.Game.UI.Player;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Beeps for the final seconds of the match clock. Lives on the GlobalAudio prefab and finds the
    /// match timer HUD when it appears. Use a "Heard Everywhere" cue.
    /// </summary>
    public sealed class MatchTimeAudio : MonoBehaviour
    {
        [Tooltip("Each second of the final countdown.")]
        [SerializeField] private SoundCue tick;
        [Tooltip("Replaces the tick for the very last seconds.")]
        [SerializeField] private SoundCue lastTick;
        [Tooltip("How many of the last seconds use the last tick.")]
        [SerializeField, Min(0)] private int lastTickSeconds = 3;

        private ObjectWatcher<MatchTimeUI> m_Timer;

        private void Awake() => m_Timer = new ObjectWatcher<MatchTimeUI>(
            timer => timer.FinalTicked += OnTick, timer => timer.FinalTicked -= OnTick);

        private void OnDisable() => m_Timer.Release();
        private void Update() => m_Timer.Tick();

        private void OnTick(float secondsLeft)
        {
            var cue = secondsLeft <= lastTickSeconds && lastTick != null ? lastTick : tick;
            Sound.Player.Play(cue, Vector2.zero, this);
        }
    }
}
