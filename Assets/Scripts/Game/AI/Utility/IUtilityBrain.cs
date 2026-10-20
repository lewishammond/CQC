namespace CQC.Game.AI.Utility
{
    /// <summary>
    /// The brain being evaluated, passed to every provider, precondition and utility. Use <see cref="Agent"/> for the
    /// owning GameObject and sibling brains. A utility shared by several brains is scored once per tick, with the first
    /// due brain that needs it.
    /// </summary>
    public interface IUtilityBrain
    {
        UtilityBrainId Id { get; }
        IUtilityAgent Agent { get; }

        /// <summary>The last published decision. Siblings see the previous snapshot, never a half-updated one.</summary>
        BrainDecision Current { get; }

        /// <summary>Time of the evaluation in progress (scaled game time).</summary>
        float Time { get; }

        /// <summary>Seconds since this brain last evaluated.</summary>
        float DeltaTime { get; }
    }
}
