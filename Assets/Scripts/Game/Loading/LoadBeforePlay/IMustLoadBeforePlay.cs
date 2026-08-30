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
}
