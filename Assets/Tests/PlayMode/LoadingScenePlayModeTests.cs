using System.Collections;
using Game.Utils;
using Game.Weapons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class FakeMustLoadBeforePlay : MonoBehaviour, IMustLoadBeforePlay
    {
        private const string k_FakeGameScenePath = "Assets/Tests/PlayMode/Scenes/FakeGameScene.unity";

        public static bool Completed { get; private set; }
        public static bool SawFakeGameSceneActivatedEarly { get; private set; }

        public bool IsLoaded => Completed;
        public bool HasLoadFailed => false;
        public float LoadProgress => Completed ? 1f : 0.5f;
        public string LoadingStatus => "Fake preload";

        public static void Reset()
        {
            Completed = false;
            SawFakeGameSceneActivatedEarly = false;
        }

        public async Awaitable LoadBeforePlayAsync()
        {
            ObserveFakeGameScene();
            await Awaitable.NextFrameAsync();
            ObserveFakeGameScene();
            await Awaitable.NextFrameAsync();
            ObserveFakeGameScene();
            Completed = true;
        }

        private static void ObserveFakeGameScene()
        {
            SawFakeGameSceneActivatedEarly |= SceneManager.GetSceneByPath(k_FakeGameScenePath).isLoaded;
        }
    }

    public sealed class LoadingScenePlayModeTests
    {
        private const string k_LoadingScenePath = "Assets/Tests/PlayMode/Scenes/LoadingScene.unity";
        private const string k_FakeGameScenePath = "Assets/Tests/PlayMode/Scenes/FakeGameScene.unity";

        [UnityTest]
        public IEnumerator LoadingScene_AwaitsPreloadBeforeActivatingFakeGameScene()
        {
            FakeMustLoadBeforePlay.Reset();
            yield return SceneManager.LoadSceneAsync(k_LoadingScenePath, LoadSceneMode.Additive);

            var loadingScene = SceneManager.GetSceneByPath(k_LoadingScenePath);
            var loaderObject = new GameObject(nameof(FakeMustLoadBeforePlay));
            SceneManager.MoveGameObjectToScene(loaderObject, loadingScene);
            loaderObject.AddComponent<FakeMustLoadBeforePlay>();

            var timeout = Time.realtimeSinceStartup + 5f;
            while (!SceneManager.GetSceneByPath(k_FakeGameScenePath).isLoaded && Time.realtimeSinceStartup < timeout)
                yield return null;

            Assert.That(SceneManager.GetSceneByPath(k_FakeGameScenePath).isLoaded, Is.True,
                "The fake game scene was never activated.");
            Assert.That(FakeMustLoadBeforePlay.Completed, Is.True, "The fake preload did not complete.");
            Assert.That(FakeMustLoadBeforePlay.SawFakeGameSceneActivatedEarly, Is.False,
                "The fake game scene activated before IMustLoadBeforePlay completed.");

            var fakeGameScene = SceneManager.GetSceneByPath(k_FakeGameScenePath);
            if (fakeGameScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(fakeGameScene);
        }
    }
}
