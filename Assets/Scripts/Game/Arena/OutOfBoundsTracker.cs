using System.Collections.Generic;

namespace CQC.Game.Arena
{
    /// <summary>What happened to a ship's out-of-bounds countdown on one <see cref="OutOfBoundsTracker.Tick"/>.</summary>
    public enum OutOfBoundsChange
    {
        None,
        /// <summary>It just left the arena; the countdown started.</summary>
        Left,
        /// <summary>It flew back in before the countdown ran out.</summary>
        Returned,
        /// <summary>The countdown ran out: self-destruct now.</summary>
        Expired,
    }

    /// <summary>
    /// Per-ship self-destruct countdowns for ships outside the arena. Plain logic so it can be tested without a scene:
    /// feed it each ship's inside/outside state and the time, and act on what comes back.
    /// </summary>
    public sealed class OutOfBoundsTracker
    {
        private readonly Dictionary<int, float> m_Deadlines = new();

        /// <summary>Seconds a ship may stay outside before it self-destructs.</summary>
        public float CountdownSeconds { get; set; }

        public OutOfBoundsTracker(float countdownSeconds)
        {
            CountdownSeconds = countdownSeconds;
        }

        /// <summary>
        /// Updates ship <paramref name="shipId"/>. <paramref name="deadline"/> is when it self-destructs while it is
        /// outside. After <see cref="OutOfBoundsChange.Expired"/> the ship is forgotten, so a ship that survives the
        /// self-destruct and stays out starts a fresh countdown.
        /// </summary>
        public OutOfBoundsChange Tick(int shipId, bool inside, float now, out float deadline)
        {
            bool tracked = m_Deadlines.TryGetValue(shipId, out deadline);
            if (inside)
            {
                if (!tracked)
                    return OutOfBoundsChange.None;
                m_Deadlines.Remove(shipId);
                return OutOfBoundsChange.Returned;
            }

            if (!tracked)
            {
                deadline = now + CountdownSeconds;
                m_Deadlines.Add(shipId, deadline);
                return OutOfBoundsChange.Left;
            }

            if (now < deadline)
                return OutOfBoundsChange.None;
            m_Deadlines.Remove(shipId);
            return OutOfBoundsChange.Expired;
        }

        public bool IsCountingDown(int shipId) => m_Deadlines.ContainsKey(shipId);

        /// <summary>Drops ship <paramref name="shipId"/>'s countdown; true when it had one.</summary>
        public bool Forget(int shipId) => m_Deadlines.Remove(shipId);

        public void Clear() => m_Deadlines.Clear();
    }
}
