using CQC.Game.Loading;
using UnityEngine;

namespace CQC.Game.Audio
{
    /// <summary>
    /// Makes match loading (and the dev entry points that check <see cref="IMustLoadBeforePlay"/>) wait until
    /// <see cref="SoundLibrary"/> has every sound loaded. Added to the persistent Audio object by <see cref="AudioBootstrap"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SoundLoadGate : MonoBehaviour, IMustLoadBeforePlay
    {
        public bool IsLoaded => SoundLibrary.IsLoaded;
        public bool HasLoadFailed => SoundLibrary.HasFailed;
        public float LoadProgress => SoundLibrary.Progress;
        public string LoadingStatus => SoundLibrary.Status;
        public Awaitable LoadBeforePlayAsync() => SoundLibrary.WaitUntilLoadedAsync();
    }
}
