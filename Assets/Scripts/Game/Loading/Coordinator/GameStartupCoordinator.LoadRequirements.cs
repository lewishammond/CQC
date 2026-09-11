namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        private void CollectLoadRequirements()
        {
            m_Loaders.Clear();
            m_Loaders.AddRange(LoadRequirementCollector.Collect());
        }
    }
}
