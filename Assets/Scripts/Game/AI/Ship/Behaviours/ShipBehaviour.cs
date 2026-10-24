using CQC.Game.AI.Utility.Definitions;
using UnityEngine;


namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// An action that also knows how to carry itself out: pick the asset on a Utility node's Action port, and when that
    /// utility wins a brain bound to <see cref="Channel"/>, the pilot runs it. Derive from
    /// <see cref="ShipMoveBehaviour{TState}"/>, <see cref="ShipFacingBehaviour{TState}"/> or
    /// <see cref="ShipTriggerBehaviour{TState}"/>.
    /// </summary>
    public abstract class ShipBehaviour : UtilityActionId
    {
        /// <summary>Which part of the intent this behaviour writes.</summary>
        public abstract ShipChannel Channel { get; }

        internal abstract object CreateStateObject();

        internal abstract void EnterInternal(in ShipPilotContext context, object state);

        internal abstract void TickInternal(in ShipPilotContext context, object state, ref ShipIntent intent);

        internal abstract void ExitInternal(in ShipPilotContext context, object state);
    }

    /// <summary>
    /// A behaviour with per-pilot state in <typeparamref name="TState"/>. The asset is shared by every AI ship, so keep
    /// tuning in serialized fields and everything that changes at runtime in the state. Each pilot creates its state once
    /// and keeps it, so reset what you need in <see cref="Enter"/>.
    /// </summary>
    public abstract class ShipBehaviour<TState> : ShipBehaviour where TState : class, new()
    {
        /// <summary>This behaviour just started running (it won, or its target changed).</summary>
        protected virtual void Enter(in ShipPilotContext context, TState state) { }

        /// <summary>Another behaviour took over the channel, or the pilot stopped.</summary>
        protected virtual void Exit(in ShipPilotContext context, TState state) { }

        /// <summary>Called every fixed tick while this behaviour runs.</summary>
        protected abstract void Tick(in ShipPilotContext context, TState state, ref ShipIntent intent);

        internal sealed override object CreateStateObject() => new TState();

        internal sealed override void EnterInternal(in ShipPilotContext context, object state) =>
            Enter(in context, (TState)state);

        internal sealed override void TickInternal(in ShipPilotContext context, object state, ref ShipIntent intent) =>
            Tick(in context, (TState)state, ref intent);

        internal sealed override void ExitInternal(in ShipPilotContext context, object state) =>
            Exit(in context, (TState)state);
    }

    /// <summary>Decides where the ship flies. Write <see cref="MoveIntent"/> in <see cref="Tick(in ShipPilotContext, TState, ref MoveIntent)"/>.</summary>
    public abstract class ShipMoveBehaviour<TState> : ShipBehaviour<TState>, IMoveStance where TState : class, new()
    {
        [Tooltip("What this movement is for. The Facing brain reads it: Attack faces the target, Evade may turn to shoot back, Travel faces where it's going.")]
        [SerializeField] private MoveStance stance = MoveStance.Travel;

        public sealed override ShipChannel Channel => ShipChannel.Move;

        public MoveStance Stance => stance;

        protected abstract void Tick(in ShipPilotContext context, TState state, ref MoveIntent move);

        protected sealed override void Tick(in ShipPilotContext context, TState state, ref ShipIntent intent) =>
            Tick(in context, state, ref intent.Move);
    }

    /// <summary>Decides where the nose points. Write <see cref="FacingIntent"/> in <see cref="Tick(in ShipPilotContext, TState, ref FacingIntent)"/>.</summary>
    public abstract class ShipFacingBehaviour<TState> : ShipBehaviour<TState> where TState : class, new()
    {
        public sealed override ShipChannel Channel => ShipChannel.Facing;

        protected abstract void Tick(in ShipPilotContext context, TState state, ref FacingIntent facing);

        protected sealed override void Tick(in ShipPilotContext context, TState state, ref ShipIntent intent) =>
            Tick(in context, state, ref intent.Facing);
    }

    /// <summary>Decides when to shoot. Write <see cref="TriggerIntent"/> in <see cref="Tick(in ShipPilotContext, TState, ref TriggerIntent)"/>.</summary>
    public abstract class ShipTriggerBehaviour<TState> : ShipBehaviour<TState> where TState : class, new()
    {
        public sealed override ShipChannel Channel => ShipChannel.Trigger;

        protected abstract void Tick(in ShipPilotContext context, TState state, ref TriggerIntent trigger);

        protected sealed override void Tick(in ShipPilotContext context, TState state, ref ShipIntent intent) =>
            Tick(in context, state, ref intent.Trigger);
    }
}
