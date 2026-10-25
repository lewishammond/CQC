namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>A rule that keeps match time, for timers to observe. TimeLimitRule is the standard one.</summary>
    public interface IMatchClock : IMatchRule
    {
        bool IsUnlimited { get; }
        float DurationSeconds { get; }
        float ElapsedSeconds { get; }
        /// <summary>Seconds left; infinity when <see cref="IsUnlimited"/>.</summary>
        float RemainingSeconds { get; }
    }
}
