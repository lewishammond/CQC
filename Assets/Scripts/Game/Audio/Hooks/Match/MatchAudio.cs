using CQC.Game.GameModes;
using CQC.Game.Match;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Match-wide sounds that don't belong to one object: the match ending, a flag capture.
    /// (The start is covered by MatchIntroAudio's card slam.)
    /// Lives on the GlobalAudio prefab. The match runner and context are created at runtime, so this
    /// watches for them and subscribes when they appear.
    /// </summary>
    public sealed class MatchAudio : MonoBehaviour
    {
        [Tooltip("The match is over (the results follow).")]
        [SerializeField] private SoundCue matchEnded;
        [Tooltip("A team scores a flag capture. Everyone hears it. Optional: empty = only the flag's own capture sound plays.")]
        [SerializeField] private SoundCue flagCaptured;

        private ObjectWatcher<MatchRunner> m_Runner;
        private MatchContext m_Context;

        private void Awake() => m_Runner = new ObjectWatcher<MatchRunner>(OnRunnerFound, OnRunnerLost);

        private void OnDisable()
        {
            m_Runner.Release();
            Unwatch();
        }

        private void Update()
        {
            m_Runner.Tick();
            if (m_Context == null && MatchContext.TryGetInstance(out var context))
            {
                m_Context = context;
                m_Context.FlagCaptured += OnFlagCaptured;
            }
        }

        private void Unwatch()
        {
            if (m_Context != null)
                m_Context.FlagCaptured -= OnFlagCaptured;
            m_Context = null;
        }

        private void OnRunnerFound(MatchRunner runner)
        {
            runner.MatchEnded += OnEnded;
        }

        private void OnRunnerLost(MatchRunner runner) => runner.MatchEnded -= OnEnded;

        private void OnEnded() => Sound.Player.Play(matchEnded, Vector2.zero, this);
        // Optional: the flag's own FlagAudio already plays a capture sound at the base; leave empty to rely on that alone.
        private void OnFlagCaptured(FlagCapturedEvent _)
        {
            if (flagCaptured != null)
                Sound.Player.Play(flagCaptured, Vector2.zero, this);
        }
    }
}
