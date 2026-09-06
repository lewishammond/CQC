using System;
using System.Collections.Generic;
using Eflatun.SceneReference;
using UnityEngine;

namespace CQC.Game.Loading
{
    [DefaultExecutionOrder(-10000)]
    public sealed partial class GameStartupCoordinator : MonoBehaviour
    {
        private const float k_SceneLoadTimeoutSeconds = 30f;

        [SerializeField] private SceneReference GameScene;
        [SerializeField] private LoadingStateConfiguration LoadingStates;

        private readonly List<IMustLoadBeforePlay> m_Loaders = new();

        public float LoadingProgress { get; private set; }
        public string LoadingStatus { get; private set; } = "Preparing game";
        public bool IsLoading { get; private set; }
        public bool HasLoadingFailed { get; private set; }

        public async void LoadLevel(GameLoadingParams loadingParams)
        {
            try
            {
                IsLoading = true;
                HasLoadingFailed = false;
                SetLoadingState(LoadingState.PreparingGame);

                try
                {
                    if (loadingParams == null)
                        throw new ArgumentNullException(nameof(loadingParams));

                    InitializeSceneSetup(loadingParams.PlayerCount, loadingParams.GameModeDescription.UIMode);
                    await LoadGameAsync(loadingParams);
                }
                catch (Exception e)
                {
                    Fail(e.Message);
                    Debug.LogException(e);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private void Fail(string error)
        {
            IsLoading = false;
            HasLoadingFailed = true;
            LoadingStatus = "Failed to Load Game";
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
                LoadingProgress = LoadingStates.GetProgress(index, progressWithinState);
                var description = definition.GetDescription(detail);
                LoadingStatus = string.IsNullOrWhiteSpace(description) ? "Loading" : description;
                return;
            }

            LoadingProgress = Mathf.Clamp01(progressWithinState);
            LoadingStatus = string.IsNullOrWhiteSpace(detail) ? "Loading" : detail;
            Debug.LogWarning($"No loading state definition was found for '{state}'.", this);
        }
    }
}
