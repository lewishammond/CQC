using CQC.Game.GameModes;

namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        private readonly SceneSetupService m_SceneSetup = new();

        private void InitializeSceneSetup(int playerCount, IGameModeDescription.UIFlags uiFlags)
        {
            m_SceneSetup.Initialize(playerCount, uiFlags);
        }

        private void OnDestroy()
        {
            m_SceneSetup.Dispose();
        }
    }
}
