using CQC.Game.GameModes;

namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        private readonly SceneSetupService m_SceneSetup = new();

        private void InitializeSceneSetup(int playerCount, int combatantCount, IGameModeDescription.UIFlags uiFlags)
        {
            m_SceneSetup.Initialize(playerCount, combatantCount, uiFlags);
        }

        private void OnDestroy()
        {
            m_SceneSetup.Dispose();
        }
    }
}
