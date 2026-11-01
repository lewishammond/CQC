using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace CQC.Game.Audio
{
    /// <summary>
    /// Loads every Addressable <see cref="SoundCue"/> and all of its clips once at startup and keeps them loaded for
    /// the whole session. Cues are found by type, so any SoundCue in any Addressables group is picked up with no
    /// labels or lists. Started by <see cref="AudioBootstrap"/>; matches wait on it through <see cref="SoundLoadGate"/>.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class SoundLibrary
    {
        private static readonly List<AsyncOperationHandle> s_Handles = new();
        private static bool s_Started;
        private static int s_CueCount;
        private static int s_LoadedCueCount;

        // Survives statics cleanup on purpose: cues compare against it to ignore clips from an earlier Play Mode session.
        [NoAutoStaticsCleanup] private static int s_Session;

        /// <summary>Bumped on each load so cues ignore clips loaded in an earlier Play Mode session.</summary>
        public static int Session => s_Session;

        public static bool IsLoaded { get; private set; }
        public static bool HasFailed { get; private set; }
        public static float Progress => IsLoaded ? 1f : s_CueCount == 0 ? 0f : s_LoadedCueCount / (float)s_CueCount;
        public static string Status => IsLoaded ? $"Sounds loaded ({s_CueCount} cues)" : $"Loading sounds ({s_LoadedCueCount}/{s_CueCount})";

        /// <summary>How many Addressable cues were found to load.</summary>
        public static int CueCount => s_CueCount;

        /// <summary>Starts loading every Addressable cue. Safe to call more than once; only the first call loads.</summary>
        public static void StartLoading()
        {
            if (s_Started)
                return;
            s_Started = true;
            _ = RunAsync();
        }

        // Never leaves waiters hanging: a failure still ends the load, with whatever got loaded.
        private static async Awaitable RunAsync()
        {
            var session = s_Session + 1;
            try
            {
                await LoadAllAsync();
            }
            catch (System.Exception exception)
            {
                HasFailed = true;
                Debug.LogException(exception);
            }

            if (session == s_Session)
                IsLoaded = true;
        }

        /// <summary>Starts loading if needed and completes once every cue is loaded. Each call gets its own awaitable.</summary>
        public static async Awaitable WaitUntilLoadedAsync()
        {
            StartLoading();
            while (!IsLoaded)
                await Awaitable.NextFrameAsync();
        }

        private static async Awaitable LoadAllAsync()
        {
            var session = ++s_Session;

            var init = Addressables.InitializeAsync(false);
            while (!init.IsDone)
                await Awaitable.NextFrameAsync();
            Addressables.Release(init);

            var locations = FindCueLocations();
            s_CueCount = locations.Count;
            if (locations.Count == 0)
            {
                IsLoaded = true;
                return;
            }

            var cuesHandle = Addressables.LoadAssetsAsync<SoundCue>(locations, null);
            s_Handles.Add(cuesHandle);
            while (!cuesHandle.IsDone)
                await Awaitable.NextFrameAsync();
            if (session != Session)
                return;
            if (cuesHandle.Status != AsyncOperationStatus.Succeeded)
            {
                HasFailed = true;
                Debug.LogError($"[Sound] Loading sound cues failed: {cuesHandle.OperationException?.Message}");
                IsLoaded = true;
                return;
            }

            // Start every cue's clip loads before waiting on any of them.
            var cues = cuesHandle.Result;
            var loads = new Awaitable[cues.Count];
            for (var index = 0; index < cues.Count; index++)
                loads[index] = cues[index].LoadClipsAsync(session, s_Handles);
            for (var index = 0; index < loads.Length; index++)
            {
                try
                {
                    await loads[index];
                }
                catch (System.Exception exception)
                {
                    HasFailed = true;
                    Debug.LogException(exception, cues[index]);
                }

                s_LoadedCueCount++;
            }

            if (session == Session)
                IsLoaded = true;
        }

        /// <summary>Every catalog location whose asset is a SoundCue, one per asset.</summary>
        private static List<IResourceLocation> FindCueLocations()
        {
            var found = new List<IResourceLocation>();
            var seen = new HashSet<string>();
            foreach (var locator in Addressables.ResourceLocators)
            {
                var any = false;
                foreach (var location in locator.AllLocations)
                {
                    any = true;
                    if (location.ResourceType == typeof(SoundCue) && seen.Add(location.InternalId))
                        found.Add(location);
                }

                // Some locators (the Editor's "Use Asset Database" one) list no locations, only keys.
                if (any)
                    continue;
                foreach (var key in locator.Keys)
                {
                    if (!locator.Locate(key, typeof(SoundCue), out var located))
                        continue;
                    foreach (var location in located)
                    {
                        if (seen.Add(location.InternalId))
                            found.Add(location);
                    }
                }
            }

            return found;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            foreach (var handle in s_Handles)
            {
                if (handle.IsValid())
                    Addressables.Release(handle);
            }

            s_Handles.Clear();
            s_Started = false;
            s_CueCount = s_LoadedCueCount = 0;
            IsLoaded = HasFailed = false;
        }
    }
}
