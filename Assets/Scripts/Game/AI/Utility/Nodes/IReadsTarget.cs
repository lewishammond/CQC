namespace CQC.Game.AI.Utility.Nodes
{
    /// <summary>
    /// Marks a Value or Precondition that scores "the target being scored" (<see cref="IUtilityBrain.Target"/>), so it
    /// gives a different answer per target under a utility's For Each. Don't implement it directly: derive from
    /// <see cref="TargetValue{T}"/> or <see cref="TargetPrecondition{T}"/>. The graph labels these nodes "per target"
    /// and warns when they are used without For Each, or when For Each has none of them.
    /// </summary>
    public interface IReadsTarget
    {
    }
}
