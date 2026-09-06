using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CQC.Game.Tests.PlayMode
{
    public sealed class LoadingScenePlayModeTests
    {
        private const string k_LoadingScenePath = "Assets/Scenes/LoadingScene.unity";

        [UnityTest]
        public IEnumerator LoadingScene_ContainsTheStartupCoordinatorAndLoadingScreen()
        {
            yield return SceneManager.LoadSceneAsync(k_LoadingScenePath, LoadSceneMode.Additive);

            var loadingScene = SceneManager.GetSceneByPath(k_LoadingScenePath);
            Assert.That(loadingScene.IsValid, Is.True, "The loading scene did not load.");
            Assert.That(FindInScene<CQC.Game.Loading.GameStartupCoordinator>(loadingScene), Is.Not.Null,
                "The loading scene is missing its startup coordinator.");
            Assert.That(FindInScene<CQC.Game.Loading.LoadingScreen>(loadingScene), Is.Not.Null,
                "The loading scene is missing its loading screen.");

            yield return SceneManager.UnloadSceneAsync(loadingScene);
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            var roots = scene.GetRootGameObjects();
            foreach (var root in roots)
            {
                var component = root.GetComponentInChildren<T>(true);
                if (component != null)
                    return component;
            }

            return null;
        }
    }
}
