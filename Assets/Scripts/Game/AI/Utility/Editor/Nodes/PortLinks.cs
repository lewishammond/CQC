namespace CQC.Game.AI.Utility.Editor
{
    // Marker port types: only matching ports can be wired together. Scores themselves travel on float ports so
    // constants, variables and unconnected default values plug straight into math nodes.

    /// <summary>Carries a response curve from a curve node to an Input block or Curve math node.</summary>
    public sealed class CurveLink { }

    /// <summary>Carries a score combiner from a combiner node to a Utility node.</summary>
    public sealed class CombinerLink { }

    /// <summary>Carries a selector from a selector node to a Brain node.</summary>
    public sealed class SelectorLink { }
}
