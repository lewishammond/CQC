namespace CQC.Game.AI.Utility.Editor
{
    // Marker port types: only matching ports can be wired together.

    /// <summary>A Value node's scored output, wired into a Utility's Inputs.</summary>
    public sealed class ValueLink { }

    /// <summary>A Precondition node's output, wired into a Utility's Requires.</summary>
    public sealed class RequireLink { }

    /// <summary>A Utility's output, wired into a Brain's Options.</summary>
    public sealed class UtilityLink { }

    /// <summary>A Targets node's output, wired into a Utility's For Each.</summary>
    public sealed class TargetLink { }
}
