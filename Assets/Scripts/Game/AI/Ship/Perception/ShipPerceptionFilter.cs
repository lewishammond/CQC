using UnityEngine;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// Changes what a pilot believes about its target before behaviours see it: reaction delay, late noticing, noisy
    /// estimates. Filters run in the profile's order, each on the previous one's output. Derive from
    /// <see cref="ShipPerceptionFilter{TState}"/>.
    /// </summary>
    public abstract class ShipPerceptionFilter : ScriptableObject
    {
        internal abstract object CreateStateObject();

        internal abstract void TargetChangedInternal(in ShipPilotContext context, object state);

        internal abstract void PerceiveInternal(in ShipPilotContext context, object state, in ShipSnapshot truth,
            ref ShipSnapshot perceived);
    }

    /// <summary>
    /// A perception filter with per-pilot, per-channel state in <typeparamref name="TState"/>. The asset is shared by
    /// every AI ship, so keep nothing mutable in its fields. Use <see cref="NoState"/> when you need none.
    /// </summary>
    public abstract class ShipPerceptionFilter<TState> : ShipPerceptionFilter where TState : class, new()
    {
        /// <summary>The channel's target changed; <c>context.Target</c> is the new one. Reset history here.</summary>
        protected virtual void OnTargetChanged(in ShipPilotContext context, TState state) { }

        /// <summary>
        /// Rewrite <paramref name="perceived"/>, which already holds the previous filter's output (the truth for the first
        /// filter). <paramref name="truth"/> is the target's real state this tick.
        /// </summary>
        protected abstract void Perceive(in ShipPilotContext context, TState state, in ShipSnapshot truth,
            ref ShipSnapshot perceived);

        internal sealed override object CreateStateObject() => new TState();

        internal sealed override void TargetChangedInternal(in ShipPilotContext context, object state) =>
            OnTargetChanged(in context, (TState)state);

        internal sealed override void PerceiveInternal(in ShipPilotContext context, object state, in ShipSnapshot truth,
            ref ShipSnapshot perceived) => Perceive(in context, (TState)state, in truth, ref perceived);
    }
}
