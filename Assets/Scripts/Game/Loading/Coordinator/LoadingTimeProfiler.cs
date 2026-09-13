using System.Diagnostics;
using UnityEngine;

namespace CQC.Game.Loading
{
    internal sealed class LoadingTimeProfiler
    {
        private readonly Stopwatch m_Stopwatch = new();

        public double LastDurationMilliseconds { get; private set; }

        public void Start()
        {
            LastDurationMilliseconds = 0d;
            m_Stopwatch.Restart();
        }

        public void Stop(bool failed, Object context)
        {
            if (!m_Stopwatch.IsRunning)
                return;

            m_Stopwatch.Stop();
            LastDurationMilliseconds = m_Stopwatch.Elapsed.TotalMilliseconds;
#if CQC_DEBUG_LOADING_TIME
            var outcome = failed ? "failed" : "completed";
            UnityEngine.Debug.Log($"[Loading] Game loading {outcome} in {LastDurationMilliseconds:F1} ms.", context);
            extDebug.Notifications.DN.Notify($"Finished Loading {outcome} in {LastDurationMilliseconds:F1} ms.");
#endif
        }
    }
}
