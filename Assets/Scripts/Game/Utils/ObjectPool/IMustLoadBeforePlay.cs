using UnityEngine;

namespace Game.Utils
{
    public interface IMustLoadBeforePlay
    {
        bool IsLoaded { get; }
        bool HasLoadFailed { get; }
        float LoadProgress { get; }
        string LoadingStatus { get; }
        Awaitable LoadBeforePlayAsync();
    }
}
