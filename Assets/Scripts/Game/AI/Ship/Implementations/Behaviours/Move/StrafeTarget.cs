using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Circles the Move channel's target while staying out of its gun arc: the target is slow and close, so orbit it
    /// and keep behind or beside its nose (see the Heading To Us value) instead of in front of it.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Strafe Target", order = -832)]
    public sealed class StrafeTarget : ShipTargetMoveBehaviour<StrafeTarget.State>
    {
        /// <summary>Per-ship runtime values.</summary>
        public sealed class State
        {
            /// <summary>+1 = orbiting counter-clockwise, -1 = clockwise, 0 = not chosen yet.</summary>
            public float OrbitDirection;
        }

        [Tooltip("Orbit this many metres from the target.")]
        [SerializeField, Min(0f)] private float orbitRadius = 8f;

        [Tooltip("How far ahead round the circle to aim, in degrees. Bigger = faster, wider orbit.")]
        [SerializeField, Range(5f, 90f)] private float leadAngle = 35f;

        [Tooltip("How far past its nose we must be before switching orbit direction (0..1). Stops flip-flopping behind it.")]
        [SerializeField, Range(0f, 1f)] private float switchHysteresis = 0.3f;

        protected override void Enter(in ShipPilotContext ctx, State state) => state.OrbitDirection = 0f;

        protected override void Tick(in ShipPilotContext ctx, State state, in ShipSnapshot target, ref MoveIntent move)
        {
            Vector2 fromTarget = Steering.Direction(target.Position, ctx.Self.Position, Vector2.up);

            // Orbiting toward the side we're already on carries us round behind the target, away from its nose.
            // side is near +1 when we're on its left, -1 on its right, 0 dead ahead or behind.
            float side = Steering.SideOf(target.Forward, fromTarget);
            bool firstTick = state.OrbitDirection == 0f;
            bool clearlyOtherSide = Mathf.Abs(side) > switchHysteresis && Mathf.Sign(side) != state.OrbitDirection;
            if (firstTick || clearlyOtherSide)
                state.OrbitDirection = side >= 0f ? 1f : -1f;

            Vector2 aheadOnOrbit = Steering.OrbitPoint(target.Position, ctx.Self.Position, orbitRadius,
                state.OrbitDirection * leadAngle);
            move.GoTo(aheadOnOrbit, 1f);
        }
    }
}
