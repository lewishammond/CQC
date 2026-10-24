using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// Turns the pilot's intent (go there, face that, fire) into stick input, the same two world-space sticks and trigger
    /// a player has. Arrival, braking, aiming and the like belong here. A profile runs its translators in order on the
    /// same controls, each writing its own part (e.g. one for the move stick, one for aim and trigger). Derive from
    /// <see cref="ShipIntentTranslator{TState}"/>.
    /// </summary>
    public abstract class ShipIntentTranslator : ScriptableObject
    {
        internal abstract object CreateStateObject();

        internal abstract void TranslateInternal(in ShipPilotContext context, object state, ref ShipControls controls);
    }

    /// <summary>
    /// A translator with per-pilot state in <typeparamref name="TState"/>. The asset is shared by every AI ship, so keep
    /// nothing mutable in its fields. Use <see cref="NoState"/> when you need none.
    /// </summary>
    public abstract class ShipIntentTranslator<TState> : ShipIntentTranslator where TState : class, new()
    {
        /// <summary>
        /// Write your part of <paramref name="controls"/> from <c>context.Intent</c>. It starts empty and holds what
        /// earlier translators wrote; leave the parts you don't own alone, and unset channels empty.
        /// </summary>
        protected abstract void Translate(in ShipPilotContext context, TState state, ref ShipControls controls);

        internal sealed override object CreateStateObject() => new TState();

        internal sealed override void TranslateInternal(in ShipPilotContext context, object state, ref ShipControls controls) =>
            Translate(in context, (TState)state, ref controls);
    }
}
