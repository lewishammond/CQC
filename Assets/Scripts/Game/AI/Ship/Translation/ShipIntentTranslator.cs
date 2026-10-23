using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// Turns the pilot's intent (go there, face that, fire) into stick input, the same two world-space sticks and trigger
    /// a player has. Arrival, braking, lead and the like belong here. One per pilot profile. Derive from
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
        /// Write <paramref name="controls"/> (starts empty) from <c>context.Intent</c>. Unset channels should leave
        /// their part of the controls empty.
        /// </summary>
        protected abstract void Translate(in ShipPilotContext context, TState state, ref ShipControls controls);

        internal sealed override object CreateStateObject() => new TState();

        internal sealed override void TranslateInternal(in ShipPilotContext context, object state, ref ShipControls controls) =>
            Translate(in context, (TState)state, ref controls);
    }
}
