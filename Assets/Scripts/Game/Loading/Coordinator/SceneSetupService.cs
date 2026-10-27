using System;
using CQC.Game.GameModes;
using CQC.Game.Splitscreen;
using CQC.Game.Utils;
using UnityEngine.SceneManagement;

namespace CQC.Game.Loading
{
    internal sealed class SceneSetupService : IDisposable
    {
        private int m_PlayerCount;
        private int m_CombatantCount;
        private IGameModeDescription.UIFlags m_UIFlags;
        private bool m_IsInitialized;

        public void Initialize(int playerCount, int combatantCount, IGameModeDescription.UIFlags uiFlags)
        {
            m_PlayerCount = playerCount;
            m_CombatantCount = combatantCount;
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

            MonoBehaviourUtils.FindMonoBehavioursInSceneThatImplements<IRequiresPlayerCountSetup>(
                playerCountSetup => playerCountSetup.SetupForPlayers(m_PlayerCount));

            MonoBehaviourUtils.FindMonoBehavioursInSceneThatImplements<IRequiresCombatantCountSetup>(
                combatantCountSetup => combatantCountSetup.SetupForCombatants(m_CombatantCount));

            MonoBehaviourUtils.FindMonoBehavioursInSceneThatImplements<IRequiresUIFlagsSetup>(
                uiFlagsSetup => uiFlagsSetup.SetupForUIFlags(m_UIFlags));
        }
    }
}
