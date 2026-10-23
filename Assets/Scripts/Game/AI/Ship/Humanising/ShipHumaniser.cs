using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// Makes clean stick input look human: aim wander and overshoot, sticks that ramp rather than snap, trigger
    /// hesitation. Humanisers run in the profile's order after the translator, each on the previous one's output.
    /// Derive from <see cref="ShipHumaniser{TState}"/>.
    /// </summary>
    public abstract class ShipHumaniser : ScriptableObject
    {
        internal abstract object CreateStateObject();

        internal abstract void ApplyInternal(in ShipPilotContext context, object state, in ShipControls translated,
            ref ShipControls controls);
    }

    /// <summary>
    /// A humaniser with per-pilot state in <typeparamref name="TState"/>. The asset is shared by every AI ship, so keep
    /// tuning in serialized fields (a <c>ResponseCurve</c> over difficulty works well) and runtime values in the state.
    /// </summary>
    public abstract class ShipHumaniser<TState> : ShipHumaniser where TState : class, new()
    {
        /// <summary>
        /// Modify <paramref name="controls"/>, which holds the previous humaniser's output. <paramref name="translated"/>
        /// is the translator's clean output, before any humaniser.
        /// </summary>
        protected abstract void Apply(in ShipPilotContext context, TState state, in ShipControls translated,
            ref ShipControls controls);

        internal sealed override object CreateStateObject() => new TState();

        internal sealed override void ApplyInternal(in ShipPilotContext context, object state, in ShipControls translated,
            ref ShipControls controls) => Apply(in context, (TState)state, in translated, ref controls);
    }
}
