using System;
using System.Collections.Generic;
using System.Threading;
using CQC.Game.Loading;
using CQC.Game.ShipSpawner;
using Eflatun.SceneReference;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CQC.Game.Match.Debug
{
    /// <summary>Loads the real game, split-screen and level scenes for dev scenes, in the loading coordinator's order.</summary>
    internal static class DevScenes
    {
        /// <summary>Shared scenes and their pools first, then the level, which becomes the active scene.</summary>
        public static async Awaitable LoadGameAsync(SceneReference gameScene, SceneReference splitScreenScene,
            SceneReference levelScene, CancellationToken cancellationToken)
        {
            await LoadSceneAsync(gameScene, cancellationToken);
            await LoadSceneAsync(splitScreenScene, cancellationToken);
            await LoadBeforePlayAsync();
            await LoadSceneAsync(levelScene, cancellationToken);
            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(levelScene.Path));
            await Awaitable.NextFrameAsync(cancellationToken);
            await LoadBeforePlayAsync();
        }

        public static List<IStartingSpawner> FindStartingSpawners()
        {
            var spawners = new List<IStartingSpawner>();
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
            {
                if (behaviour is IStartingSpawner spawner)
                    spawners.Add(spawner);
            }
            return spawners;
        }

        private static async Awaitable LoadSceneAsync(SceneReference scene, CancellationToken cancellationToken)
        {
            if (scene == null || scene.UnsafeReason != SceneReferenceUnsafeReason.None)
                throw new InvalidOperationException("Assign the game, split-screen and level scenes.");

            var operation = EditorSceneManager.LoadSceneAsyncInPlayMode(scene.Path,
                new LoadSceneParameters(LoadSceneMode.Additive));
            while (!operation.isDone)
                await Awaitable.NextFrameAsync(cancellationToken);
        }

        private static async Awaitable LoadBeforePlayAsync()
        {
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
            {
                if (behaviour is IMustLoadBeforePlay loader && !loader.IsLoaded)
                    await loader.LoadBeforePlayAsync();
            }
        }
    }
}
