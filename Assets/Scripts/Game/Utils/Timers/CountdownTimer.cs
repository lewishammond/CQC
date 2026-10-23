namespace CQC.Game.Utils.Timers
{
    /// <summary>
    /// The default <see cref="ITimer"/>. Allocation-free, so it can be used per frame.
    /// </summary>
    public class CountdownTimer : ITimer
    {
        private bool m_IsPaused = true;

        public event System.Action<ITimer> Done;

        public float Duration { get; private set; }
        public float Remaining { get; private set; }
        public bool Repeating { get; set; }

        public float Elapsed => Duration - Remaining;

        public float Progress => Duration > 0f ? System.Math.Min(1f, Elapsed / Duration) : 1f;

        public bool IsRunning => !m_IsPaused && Remaining > 0f;

        public CountdownTimer() { }

        public CountdownTimer(bool repeating)
        {
            Repeating = repeating;
        }

        public void Start(float duration)
        {
            Duration = duration;
            Start();
        }

        public void Start()
        {
            Remaining = Duration;
            m_IsPaused = false;
        }

        public void Pause()
        {
            m_IsPaused = true;
        }

        public void Resume()
        {
            m_IsPaused = false;
        }

        public void Reset()
        {
            Remaining = Duration;
            m_IsPaused = true;
        }

        public void Advance(float deltaTime)
        {
            if (m_IsPaused || Remaining <= 0f)
                return;

            Remaining -= deltaTime;
            if (Remaining > 0f)
                return;

            if (!Repeating || Duration <= 0f)
            {
                Remaining = 0f;
                m_IsPaused = true;
                Done?.Invoke(this);
                return;
            }

            // Each full Duration the overshoot covers is one more expiry. Carry the rest into the next cycle.
            int cycles = 1 + (int)(-Remaining / Duration);
            Remaining += cycles * Duration;

            for (var i = 0; i < cycles; i++)
                Done?.Invoke(this);
        }

        public bool IsDone()
        {
            return Remaining <= 0f;
        }
    }
}
