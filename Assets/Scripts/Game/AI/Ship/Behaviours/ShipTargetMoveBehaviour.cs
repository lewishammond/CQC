namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// A Move behaviour that only makes sense with a target (chase it, orbit it, run from it). Does nothing while the
    /// target is unknown, and hands <see cref="Tick(in ShipPilotContext, TState, in ShipSnapshot, ref MoveIntent)"/>
    /// the target as the pilot perceives it, so you don't repeat the check in every behaviour.
    /// </summary>
    public abstract class ShipTargetMoveBehaviour<TState> : ShipMoveBehaviour<TState> where TState : class, new()
    {
        /// <summary>Called every fixed tick while this behaviour runs and its target is perceived.</summary>
        protected abstract void Tick(in ShipPilotContext context, TState state, in ShipSnapshot target,
            ref MoveIntent move);

        protected sealed override void Tick(in ShipPilotContext context, TState state, ref MoveIntent move)
        {
            if (!context.HasTarget)
                return;

            ShipSnapshot target = context.Target.Perceived;
            Tick(in context, state, in target, ref move);
        }
    }
}
