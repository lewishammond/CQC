namespace CQC.Game.AI.Utility
{
    /// <summary>
    /// A scored option a brain can choose. The graph's Utility node compiles to <see cref="GraphUtility"/>; hand-written
    /// implementations are allowed for scoring that does not fit the input/curve model.
    /// </summary>
    public interface IUtility
    {
        string Name { get; }

        /// <summary>Number of input slots <see cref="Evaluate"/> writes to the trace; sizes preallocated buffers.</summary>
        int InputCount { get; }

        /// <summary>Scores the option (0..1) and records why in <paramref name="trace"/>.</summary>
        float Evaluate(IUtilityBrain brain, UtilityScoreTrace trace);
    }
}
