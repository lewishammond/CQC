using System;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Utility.Nodes
{
    /// <summary>
    /// A Value about one target, e.g. distance to it. Under a utility's For Each it is read once per target, with that
    /// target passed in. Scores 0 when there is no target or it isn't a <typeparamref name="T"/>. Mark subclasses
    /// <c>[Serializable]</c> and <see cref="UtilityValueProviderAttribute"/> like any Value.
    /// </summary>
    [Serializable]
    public abstract class TargetValue<T> : IUtilityValueProvider, IReadsTarget where T : UnityEngine.Object
    {
        public float GetValue(IUtilityBrain brain) => brain.Target is T target ? GetValue(brain, target) : 0f;

        /// <summary>The raw value for <paramref name="target"/>, in its own units (metres, degrees…).</summary>
        protected abstract float GetValue(IUtilityBrain brain, T target);
    }
}
