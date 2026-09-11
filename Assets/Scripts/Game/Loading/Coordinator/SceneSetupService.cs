using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Splitscreen;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Loading
{
    internal sealed class SceneSetupService : IDisposable
    {
        private readonly List<GameObject> m_SceneRoots = new();
        private readonly List<MonoBehaviour> m_SceneSetupBehaviours = new();
        private int m_PlayerCount;
        private IGameModeDescription.UIFlags m_UIFlags;
        private bool m_IsInitialized;

        public void Initialize(int playerCount, IGameModeDescription.UIFlags uiFlags)
        {
            m_PlayerCount = playerCount;
            m_UIFlags = uiFlags;
            m_IsInitialized = true;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SetupLoadedScenes();
        }

        public void Dispose()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode _)
        {
            if (m_IsInitialized)
                SetupScene(scene);
        }

        private void SetupLoadedScenes()
        {
            for (var sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
                SetupScene(SceneManager.GetSceneAt(sceneIndex));
        }

        private void SetupScene(Scene scene)
        {
            if (!scene.isLoaded)
                return;

            m_SceneRoots.Clear();
            scene.GetRootGameObjects(m_SceneRoots);
            foreach (var root in m_SceneRoots)
            {
                if (root != null)
                    SetupRootForPlayerCount(root);
            }

            m_SceneRoots.Clear();
            scene.GetRootGameObjects(m_SceneRoots);
            foreach (var root in m_SceneRoots)
            {
                if (root != null)
                    SetupRootForUIFlags(root);
            }
        }

        private void SetupRootForPlayerCount(GameObject root)
        {
            m_SceneSetupBehaviours.Clear();
            root.GetComponentsInChildren(includeInactive: true, m_SceneSetupBehaviours);
            foreach (var behaviour in m_SceneSetupBehaviours)
            {
                if (behaviour is IRequiresPlayerCountSetup playerCountSetup)
                    playerCountSetup.SetupForPlayers(m_PlayerCount);
            }
        }

        private void SetupRootForUIFlags(GameObject root)
        {
            m_SceneSetupBehaviours.Clear();
            root.GetComponentsInChildren(includeInactive: true, m_SceneSetupBehaviours);
            foreach (var behaviour in m_SceneSetupBehaviours)
            {
                if (behaviour is IRequiresUIFlagsSetup uiFlagsSetup)
                    uiFlagsSetup.SetupForUIFlags(m_UIFlags);
            }
        }
    }
}
