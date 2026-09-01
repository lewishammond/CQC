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

        public async void LoadLevel(GameLoadingParams loadingParams)
        {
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
            DebugLoadingFailed(error);
            Debug.LogError(error, this);
        }
    }
}
