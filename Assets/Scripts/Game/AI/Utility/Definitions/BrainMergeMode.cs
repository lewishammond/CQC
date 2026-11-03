namespace CQC.Game.AI.Utility.Definitions
{
    /// <summary>How a mode layer's brain combines with the core graph's brain of the same id.</summary>
    public enum BrainMergeMode
    {
        /// <summary>The layer's options compete alongside the core brain's options.</summary>
        Add = 0,

        /// <summary>The layer's options replace the core brain's options outright.</summary>
        Replace = 1,
    }
}
