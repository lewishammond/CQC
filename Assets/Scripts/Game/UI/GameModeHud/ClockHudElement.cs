using UnityEngine;

namespace CQC.Game.UI.GameModeHud
{
    /// <summary>
    /// Base for timers. Reads the mode's <see cref="CQC.Game.GameModes.Modes.Rules.IMatchClock"/> and hands over new
    /// text only when the shown value changes, so it doesn't allocate every frame.
    /// </summary>
    public abstract class ClockHudElement : GameModeHudElement
    {
        private enum Direction
        {
            /// <summary>Counts down the time limit; shows elapsed time when unlimited.</summary>
            Remaining,
            Elapsed,
        }

        [SerializeField] private HudTimeFormat format = HudTimeFormat.MinutesSeconds;
        [SerializeField] private Direction direction = Direction.Remaining;

        private int m_ShownValue = int.MinValue;

        protected override void OnObserve(GameModeHudContext context)
        {
            m_ShownValue = int.MinValue;
            if (context.Clock == null)
                OnNoClock();
        }

        protected override void OnStopObserving(GameModeHudContext context)
        {
        }

        protected virtual void Update()
        {
            var clock = IsObserving ? Context.Clock : null;
            if (clock == null)
                return;

            float seconds = direction == Direction.Remaining && !clock.IsUnlimited
                ? clock.RemainingSeconds
                : clock.ElapsedSeconds;
            int value = HudTimeText.Quantize(seconds, format);
            if (value == m_ShownValue)
                return;

            m_ShownValue = value;
            OnTimeChanged(seconds, HudTimeText.Format(seconds, format));
        }

        /// <summary>The shown time changed. <paramref name="text"/> is already formatted.</summary>
        protected abstract void OnTimeChanged(float seconds, string text);

        /// <summary>The mode keeps no time; hides the timer by default.</summary>
        protected virtual void OnNoClock() => gameObject.SetActive(false);
    }
}
