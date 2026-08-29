using System.Collections.Generic;
using Game.Utils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Weapons
{
    [DefaultExecutionOrder(-10000)]
    public sealed class GameStartupCoordinator : MonoBehaviour
    {
        [SerializeField] private string gameScenePath = "Assets/Scenes/SampleScene.unity";

        private readonly List<IMustLoadBeforePlay> m_Loaders = new();
        private bool m_IsLoading;
        private bool m_HasFailed;
        private string m_Status = "Preparing game";

        private async void Start()
        {
            await LoadGameAsync();
        }

        private async Awaitable LoadGameAsync()
        {
            m_IsLoading = true;

            var gameSceneLoad = SceneManager.LoadSceneAsync(gameScenePath, LoadSceneMode.Additive);
            if (gameSceneLoad == null)
            {
                Fail($"Could not begin loading game scene '{gameScenePath}'.");
                return;
            }

            gameSceneLoad.allowSceneActivation = false;
            CollectLoadRequirements();

            foreach (var loader in m_Loaders)
            {
                await loader.LoadBeforePlayAsync();
                if (loader.HasLoadFailed)
                {
                    Fail(loader.LoadingStatus);
                    return;
                }
            }

            while (gameSceneLoad.progress < 0.9f)
                await Awaitable.NextFrameAsync();

            m_Status = "Starting game";
            gameSceneLoad.allowSceneActivation = true;
            while (!gameSceneLoad.isDone)
                await Awaitable.NextFrameAsync();

            var gameScene = SceneManager.GetSceneByPath(gameScenePath);
            if (gameScene.IsValid())
                SceneManager.SetActiveScene(gameScene);

            m_IsLoading = false;
            SceneManager.UnloadSceneAsync(gameObject.scene);
        }

        private void CollectLoadRequirements()
        {
            m_Loaders.Clear();
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (behaviour is IMustLoadBeforePlay loader && behaviour.gameObject.scene == gameObject.scene)
                    m_Loaders.Add(loader);
            }
        }

        private void Fail(string error)
        {
            m_HasFailed = true;
            m_Status = error;
            Debug.LogError(error, this);
        }

        private void OnGUI()
        {
            if (!m_IsLoading && !m_HasFailed)
                return;

            GUI.Box(new Rect(0f, 0f, Screen.width, Screen.height), GUIContent.none);
            var message = m_HasFailed ? $"Loading failed\n{m_Status}" : BuildLoadingMessage();
            GUI.Label(new Rect(0f, (Screen.height * 0.5f) - 30f, Screen.width, 60f), message, GUI.skin.label);
        }

        private string BuildLoadingMessage()
        {
            if (m_Loaders.Count == 0)
                return "Loading game scene";

            var progress = 0f;
            foreach (var loader in m_Loaders)
                progress += loader.LoadProgress;

            var activeLoader = m_Loaders.Find(loader => !loader.IsLoaded);
            m_Status = activeLoader?.LoadingStatus ?? "Loading game scene";
            return $"{m_Status}\n{progress / m_Loaders.Count:P0}";
        }
    }
}
