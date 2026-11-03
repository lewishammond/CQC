using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Flies to the Move channel's target (a flag, a base, a spot) along the navigation path. With Pass Through the ship
    /// doesn't brake for it, so it grabs a flag at speed instead of stopping on it.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Go To Objective", order = -827)]
    public sealed class GoToObjective : ShipTargetMoveBehaviour<NoState>
    {
        [Tooltip("0 = drift there lazily, 1 = as fast as possible.")]
        [SerializeField, Range(0f, 1f)] private float urgency = 1f;

        [Tooltip("Count as arrived this many metres from the target.")]
        [SerializeField, Min(0f)] private float arriveRadius;

        [Tooltip("Don't brake for the target: touch it at speed (grabbing a flag). Off = stop on it (holding a spot).")]
        [SerializeField] private bool passThrough = true;

        [Tooltip("With Pass Through, plan braking as if the path carried on this many metres past the target.")]
        [SerializeField, Min(0f)] private float carryOn = 12f;

        protected override void Tick(in ShipPilotContext ctx, NoState state, in ShipSnapshot target, ref MoveIntent move)
        {
            // Bolder pilots never dawdle on the objective.
            float hurry = Mathf.Lerp(urgency, 1f, ctx.Boldness);
            move.GoTo(target.Position, hurry, arriveRadius);
            if (passThrough)
                move.BrakeDistance = Vector2.Distance(ctx.Self.Position, target.Position) + carryOn;
        }
    }
}
