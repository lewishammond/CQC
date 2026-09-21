using UnityEngine;

namespace CQC.Game.Loading
{
    public interface IMustLoadBeforePlay
    {
        bool IsLoaded { get; }
        bool HasLoadFailed { get; }
        float LoadProgress { get; }
        string LoadingStatus { get; }
        Awaitable LoadBeforePlayAsync();
    }

    /// <summary>
    /// Allows expensive worker-thread preparation to be scheduled for every
    /// loader before the coordinator starts awaiting individual completions.
    /// Unity-object creation remains in the completion phase on the main thread.
    /// </summary>
    public interface IBatchedLoadBeforePlay : IMustLoadBeforePlay
    {
        void ScheduleLoadBeforePlay();
        Awaitable CompleteLoadBeforePlayAsync();
    }
}
