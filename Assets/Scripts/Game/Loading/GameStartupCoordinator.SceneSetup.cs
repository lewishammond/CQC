using System.Collections.Generic;
using CQC.Game.GameModes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        private readonly List<GameObject> m_SceneRoots = new();
        private readonly List<MonoBehaviour> m_SceneSetupBehaviours = new();

        private int m_PlayerCount;
        private IGameModeDescription.UIFlags m_UIFlags;
        private bool m_HasSceneSetup;

        private void InitializeSceneSetup(int playerCount, IGameModeDescription.UIFlags uiFlags)
        {
            m_PlayerCount = playerCount;
            m_UIFlags = uiFlags;
            m_HasSceneSetup = true;

            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;

            SetupLoadedScenes(playerCount, uiFlags);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode _)
        {
            if (m_HasSceneSetup)
                SetupScene(scene, m_PlayerCount, m_UIFlags);
        }

        private void SetupLoadedScenes(int playerCount, IGameModeDescription.UIFlags uiFlags)
        {
            for (var sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
                SetupScene(SceneManager.GetSceneAt(sceneIndex), playerCount, uiFlags);
        }

        private void SetupScene(Scene scene, int playerCount, IGameModeDescription.UIFlags uiFlags)
        {
            if (!scene.isLoaded)
                return;

            m_SceneRoots.Clear();
            scene.GetRootGameObjects(m_SceneRoots);

            foreach (var root in m_SceneRoots)
            {
                if (root != null)
                    SetupRootForPlayerCount(root, playerCount);
            }

            // Player-count setup can create or replace scene roots (the split-screen HUD does
            // this). Refresh the roots before applying UI flags so the generated components are
            // configured as well.
            m_SceneRoots.Clear();
            scene.GetRootGameObjects(m_SceneRoots);

            foreach (var root in m_SceneRoots)
            {
                if (root != null)
                    SetupRootForUIFlags(root, uiFlags);
            }
        }

        private void SetupRoot(GameObject root, int playerCount, IGameModeDescription.UIFlags uiFlags)
        {
            SetupRootForPlayerCount(root, playerCount);
            SetupRootForUIFlags(root, uiFlags);
        }

        private void SetupRootForPlayerCount(GameObject root, int playerCount)
        {
            m_SceneSetupBehaviours.Clear();
            root.GetComponentsInChildren(includeInactive: true, m_SceneSetupBehaviours);

            foreach (var behaviour in m_SceneSetupBehaviours)
            {
                if (behaviour is IRequiresPlayerCountSetup playerCountSetup)
                    playerCountSetup.SetupForPlayers(playerCount);
            }
        }

        private void SetupRootForUIFlags(GameObject root, IGameModeDescription.UIFlags uiFlags)
        {
            m_SceneSetupBehaviours.Clear();
            root.GetComponentsInChildren(includeInactive: true, m_SceneSetupBehaviours);

            foreach (var behaviour in m_SceneSetupBehaviours)
            {
                if (behaviour is IRequiresUIFlagsSetup uiFlagsSetup)
                    uiFlagsSetup.SetupForUIFlags(uiFlags);
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
    }
}
