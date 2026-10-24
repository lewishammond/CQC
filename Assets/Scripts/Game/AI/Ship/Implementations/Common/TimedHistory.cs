using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// The last few seconds of some value (a stick, a snapshot), so a stage can use what it was a moment ago: reaction
    /// delay, latency, replays. Fixed size and allocated once, so recording every tick never allocates. Keep one in a
    /// stage's state.
    /// </summary>
    public sealed class TimedHistory<T>
    {
        private readonly T[] m_Values;
        private readonly float[] m_Times;
        private int m_Newest = -1;
        private int m_Count;

        /// <param name="capacity">How many entries to keep. 128 fixed steps is over two seconds at 50 Hz.</param>
        public TimedHistory(int capacity = 128)
        {
            m_Values = new T[capacity];
            m_Times = new float[capacity];
        }

        public int Count => m_Count;

        public void Clear()
        {
            m_Newest = -1;
            m_Count = 0;
        }

        /// <summary>Adds <paramref name="value"/> as of <paramref name="time"/>; the oldest entry drops off when full.</summary>
        public void Record(float time, in T value)
        {
            m_Newest = (m_Newest + 1) % m_Values.Length;
            m_Values[m_Newest] = value;
            m_Times[m_Newest] = time;
            m_Count = Mathf.Min(m_Count + 1, m_Values.Length);
        }

        /// <summary>
        /// The newest value recorded at or before <paramref name="time"/>; the oldest kept when they are all newer, and
        /// <paramref name="fallback"/> when nothing has been recorded.
        /// </summary>
        public T ValueAt(float time, T fallback = default)
        {
            if (m_Count == 0)
                return fallback;

            // Walk back from the newest entry until one is old enough.
            int index = m_Newest;
            for (int stepsBack = 0; stepsBack < m_Count; stepsBack++)
            {
                index = (m_Newest - stepsBack + m_Values.Length) % m_Values.Length;
                if (m_Times[index] <= time)
                    return m_Values[index];
            }

            // Everything kept is newer than that: the oldest entry is the closest we have.
            return m_Values[index];
        }
    }
}
