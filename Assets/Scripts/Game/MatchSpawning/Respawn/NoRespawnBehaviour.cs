namespace CQC.Game.MatchSpawning
{
    /// <summary>Nobody comes back: one life each. Wrap or replace it to give out more lives.</summary>
    public sealed class NoRespawnBehaviour : IMatchRespawnBehaviour
    {
        public RespawnPlan Plan(in RespawnRequest request) => RespawnPlan.Never;

        public bool TrySelectPoint(in RespawnRequest request, out RespawnPoint point)
        {
            point = default;
            return false;
        }
    }
}
