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

        private readonly List<IMustLoadBeforePlay> m_Loaders = new();

        public float LoadingProgress { get; private set; }
        public string LoadingStatus { get; private set; } = "Preparing game";
        public bool IsLoading { get; private set; }
        public bool HasLoadingFailed { get; private set; }

        public async void LoadLevel(GameLoadingParams loadingParams)
        {
            IsLoading = true;
            HasLoadingFailed = false;
            SetLoadingState(0f, "Preparing game");

            try
            {
                if (loadingParams == null)
                    throw new ArgumentNullException(nameof(loadingParams));

                await LoadGameAsync(loadingParams);
            }
            catch (Exception e)
            {
                Fail(e.Message);
                Debug.LogException(e);
            }
        }

        private void Fail(string error)
        {
            IsLoading = false;
            HasLoadingFailed = true;
            SetLoadingState(LoadingProgress, error);
            DebugLoadingFailed(error);
            Debug.LogError(error, this);
        }

        private void SetLoadingState(float progress, string status)
        {
            LoadingProgress = Mathf.Clamp01(progress);
            LoadingStatus = string.IsNullOrWhiteSpace(status) ? "Loading" : status;
        }
    }
}
