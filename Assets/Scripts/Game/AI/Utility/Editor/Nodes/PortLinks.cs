namespace CQC.Game.AI.Utility.Editor.Nodes
{
    // Marker port types: only matching ports can be wired together. A wire takes its colour from its type.

    /// <summary>A Value node's scored output, wired into a Utility's Inputs.</summary>
    public class ValueLink { }

    /// <summary>A per-target Value's output (TargetValue): still a Value, but its wire is coloured like the node.</summary>
    public sealed class PerTargetValueLink : ValueLink { }

    /// <summary>A Precondition node's output, wired into a Utility's Requires.</summary>
    public class RequireLink { }

    /// <summary>A per-target Precondition's output (TargetPrecondition), coloured like the node.</summary>
    public sealed class PerTargetRequireLink : RequireLink { }

    /// <summary>A Utility's output, wired into a Brain's Options.</summary>
    public sealed class UtilityLink { }

    /// <summary>A Targets node's output, wired into a Utility's For Each.</summary>
    public sealed class TargetLink { }
}
