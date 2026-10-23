using System;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Utility.Nodes
{
    /// <summary>
    /// A Precondition about one target, e.g. "in line of sight". Under a utility's For Each it is checked once per
    /// target, and a target that fails is skipped. Fails when there is no target or it isn't a <typeparamref name="T"/>.
    /// Mark subclasses <c>[Serializable]</c> and <see cref="UtilityPreconditionAttribute"/> like any Precondition.
    /// </summary>
    [Serializable]
    public abstract class TargetPrecondition<T> : IPrecondition, IReadsTarget where T : UnityEngine.Object
    {
        public bool IsMet(IUtilityBrain brain) => brain.Target is T target && IsMet(brain, target);

        /// <summary>True if <paramref name="target"/> may be picked.</summary>
        protected abstract bool IsMet(IUtilityBrain brain, T target);
    }
}
