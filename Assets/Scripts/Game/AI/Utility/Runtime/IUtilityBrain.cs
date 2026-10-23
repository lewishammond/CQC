using CQC.Game.AI.Utility.Definitions;


namespace CQC.Game.AI.Utility.Runtime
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

        /// <summary>
        /// While a utility with a For Each node is scored: the target being scored. Otherwise the current winner's
        /// target, or null. Value and Precondition nodes read it to score "this enemy".
        /// </summary>
        UnityEngine.Object Target { get; }
    }
}
