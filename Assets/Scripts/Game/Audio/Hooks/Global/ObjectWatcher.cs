using System;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Finds a scene object that is created at runtime (the match runner, the results screen...) and
    /// tells a global hook when it appears or goes away, so the hook can subscribe and unsubscribe.
    /// Searches at most once per <c>interval</c> seconds while the object is missing; no allocations.
    /// </summary>
    internal sealed class ObjectWatcher<T> where T : UnityEngine.Object
    {
        private readonly Action<T> m_Found;
        private readonly Action<T> m_Lost;
        private readonly float m_Interval;
        private float m_NextSearch;

        public ObjectWatcher(Action<T> found, Action<T> lost, float interval = 0.5f)
        {
            m_Found = found;
            m_Lost = lost;
            m_Interval = interval;
        }

        public T Current { get; private set; }

        public void Tick()
        {
            if (Current != null)
                return;

            if (!ReferenceEquals(Current, null))
            {
                // It was destroyed (Unity null).
                var gone = Current;
                Current = null;
                m_Lost?.Invoke(gone);
            }

            if (Time.unscaledTime < m_NextSearch)
                return;
            m_NextSearch = Time.unscaledTime + m_Interval;

            var found = UnityEngine.Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
            if (found == null)
                return;
            Current = found;
            m_Found?.Invoke(found);
        }

        /// <summary>Unsubscribes from whatever is current (call from OnDisable).</summary>
        public void Release()
        {
            if (ReferenceEquals(Current, null))
                return;
            var old = Current;
            Current = null;
            if (old != null)
                m_Lost?.Invoke(old);
            m_NextSearch = 0f;
        }
    }
}
