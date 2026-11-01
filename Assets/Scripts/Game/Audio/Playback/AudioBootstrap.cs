using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.Audio
{
    /// <summary>
    /// Makes sure every run (menus, a level played straight from the Editor, builds) has
    /// exactly one <see cref="SplitScreenAudioSystem"/> + <see cref="SoundPlayer"/>, kept
    /// across scene loads. A scene that already has its own system is left alone.
    /// </summary>
    internal static class AudioBootstrap
    {
        /// <summary>
        /// Addressable key of the prefab holding the always-on hooks (match, menu, ambience): <c>Assets/Audio/GlobalAudio.prefab</c>.
        /// It is optional; without it only the per-prefab hooks play.
        /// </summary>
        private const string GlobalAudioKey = "GlobalAudio";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            AudioVolumes.LoadSaved();

            // A scene-placed system (e.g. in the Split Screen Camera Controller prefab) dies with its scene, taking
            // the voice pool and GlobalAudio hooks with it, so the persistent one always takes over.
            if (SplitScreenAudioSystem.Instance != null && !SplitScreenAudioSystem.Instance.IsPersistent)
                SplitScreenAudioSystem.Instance.enabled = false;
            if (SplitScreenAudioSystem.Instance != null)
                return;

            var audio = new GameObject("Audio");
            audio.SetActive(false);
            Object.DontDestroyOnLoad(audio);
            audio.AddComponent<AudioListener>();
            audio.AddComponent<SplitScreenAudioSystem>().IsPersistent = true;
            audio.AddComponent<SoundPlayer>();
            audio.AddComponent<SoundLoadGate>();
            audio.SetActive(true);
            SoundLibrary.StartLoading();
            _ = LoadGlobalHooksAsync(audio.transform);
        }

        private static async Awaitable LoadGlobalHooksAsync(Transform parent)
        {
            // The global hooks play menu/match cues as soon as they exist, so they only arrive once every sound is loaded.
            await SoundLibrary.WaitUntilLoadedAsync();
            if (parent == null || parent.Find(GlobalAudioKey) != null)
                return;
            var locations = Addressables.LoadResourceLocationsAsync(GlobalAudioKey);
            locations.Completed += located =>
            {
                var found = located.Status == UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationStatus.Succeeded
                    && located.Result.Count > 0;
                Addressables.Release(located);
                if (!found || parent == null)
                    return;
                var instance = Addressables.InstantiateAsync(GlobalAudioKey, parent);
                instance.Completed += done =>
                {
                    if (done.Result != null)
                        done.Result.name = GlobalAudioKey;
                };
            };
        }
    }
}
