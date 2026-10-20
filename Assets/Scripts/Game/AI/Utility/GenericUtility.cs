using System;

namespace CQC.Game.AI.Utility
{
    /// <summary>
    /// The plain utility behind the graph's built-in Utility node: multiplies its inputs, no code hooks. Named on the
    /// node; derive your own <see cref="Utility"/> only when you need to override <c>CanRun</c> or <c>Combine</c>.
    /// </summary>
    [Serializable]
    public sealed class GenericUtility : Utility
    {
    }
}
