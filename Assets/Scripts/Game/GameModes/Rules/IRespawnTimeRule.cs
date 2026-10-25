namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>A rule that sets how long a dead ship waits to respawn. RespawnTimeRule is the standard one.</summary>
    public interface IRespawnTimeRule : IMatchRule
    {
        /// <summary>Seconds from death to respawn; 0 = instant.</summary>
        float RespawnSeconds { get; }
    }
}
