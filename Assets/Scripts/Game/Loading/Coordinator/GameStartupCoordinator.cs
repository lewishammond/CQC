using System;
using System.Collections.Generic;
using Eflatun.SceneReference;
using Game.Player;
using UnityEngine;
using CQC.Game.GameModes;
using CQC.Game.Localization;

namespace CQC.Game.Loading
{
    [DefaultExecutionOrder(-10000)]
    public sealed partial class GameStartupCoordinator : MonoBehaviour
    {
        private const float k_SceneLoadTimeoutSeconds = 30f;

        [SerializeField] private SceneReference GameScene;
        [SerializeField] private LoadingStateConfiguration LoadingStates;
        [SerializeField, Tooltip("Resolves the selected game mode description to the implementation that runs it.")]
        private GameModeImplementationRegistry implementationRegistry;

        private readonly List<IMustLoadBeforePlay> m_Loaders = new();
        private readonly LoadingTimeProfiler m_LoadingTimeProfiler = new();

        public float LoadingProgress { get; private set; }
        public string LoadingStatus { get; private set; }
        public bool IsLoading { get; private set; }
        public bool HasLoadingFailed { get; private set; }
        public double LastLoadingDurationMilliseconds => m_LoadingTimeProfiler.LastDurationMilliseconds;

        private void Start()
        {
            TryLoadFromStartupInfo();
        }

        /// <summary>
        /// Starts loading the match described by <see cref="GameStartupInfo"/>, clearing its one-off choices once the
        /// params are built. The playlist is kept so later matches can be loaded from it.
        /// Safe to call more than once: returns false while loading or when nothing is pending.
        /// </summary>
        public bool TryLoadFromStartupInfo()
        {
            if (IsLoading)
                return false;
            DebugAssignMissingShips(IPlayerDatabase.Get());
            if (!GameStartupInfo.TryCreateLoadingParams(IPlayerDatabase.Get(), out var loadingParams))
                return false;

            GameStartupInfo.ClearMatchChoices();
            LoadLevel(loadingParams);
            return true;
        }

        public async void LoadLevel(GameLoadingParams loadingParams)
        {
            m_LoadingTimeProfiler.Start();
            try
            {
                loadingParams.ThrowIfInvalid();
                
                IsLoading = true;
                HasLoadingFailed = false;
                LoadingProgress = 0f;
                SetLoadingState(LoadingState.PreparingGame);

                ResolveImplementation(loadingParams);
                ValidateLoadingParams(loadingParams);
                InitializeSceneSetup(loadingParams.PlayerCount, loadingParams.TotalCombatants, loadingParams.GameModeDescription.UIMode);
                await LoadGameAsync(loadingParams);
            }
            catch (Exception e)
            {
                Fail(e.Message);
                Debug.LogException(e);
            }
            finally
            {
                m_LoadingTimeProfiler.Stop(HasLoadingFailed, this);
            }
        }

        /// <summary>Fills in the implementation from the registry unless the caller (e.g. the editor toolbar) chose one.</summary>
        private void ResolveImplementation(GameLoadingParams loadingParams)
        {
            if (loadingParams.GameModeImplementationPrefab != null || implementationRegistry == null)
                return;

            loadingParams.GameModeImplementationPrefab =
                implementationRegistry.GetImplementation(loadingParams.GameModeDescription);
        }

        private static void ValidateLoadingParams(GameLoadingParams loadingParams)
        {
            if (loadingParams == null)
                throw new ArgumentNullException(nameof(loadingParams));
            if (loadingParams.GameModeDescription == null)
                throw new ArgumentException("A game mode description is required.", nameof(loadingParams));
            if (loadingParams.GameModeImplementationPrefab == null)
                throw new ArgumentException("A game mode implementation is required.", nameof(loadingParams));
        }

        private void Fail(string error)
        {
            IsLoading = false;
            HasLoadingFailed = true;
            LoadingStatus = TextTables.Ui("Loading.Failed");
            DebugLoadingFailed(error);
            Debug.LogError(error, this);
        }

        private void SetLoadingState(LoadingState state, string detail = null)
        {
            SetLoadingState(state, 0f, detail);
        }

        private void SetLoadingState(LoadingState state, float progressWithinState, string detail = null)
        {
            if (LoadingStates != null && LoadingStates.TryGetState(state, out var definition, out var index))
            {
                // States can repeat or run out of order (e.g. load requirements run twice), so never go backwards.
                LoadingProgress = Mathf.Max(LoadingProgress, LoadingStates.GetProgress(index, progressWithinState));
                var description = definition.GetDescription(detail);
                LoadingStatus = string.IsNullOrWhiteSpace(description) ? TextTables.Ui("Loading.Generic") : description;
                return;
            }

            LoadingProgress = Mathf.Clamp01(progressWithinState);
            LoadingStatus = string.IsNullOrWhiteSpace(detail) ? TextTables.Ui("Loading.Generic") : detail;
            Debug.LogWarning($"No loading state definition was found for '{state}'.", this);
        }
    }
}
