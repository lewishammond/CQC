using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Keeps the Move channel's target at a preferred distance: backs off when it is too close and closes in when
    /// it is too far, so we fight at the range our guns like best. While at range it keeps circling the target
    /// instead of parking, so gunfights stay on the move. It reverses now and then, and at once when something
    /// blocks it (we stop moving), so a wall or asteroid can't pin it in place.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Hold Range", order = -829)]
    public sealed class HoldRange : ShipTargetMoveBehaviour<HoldRange.State>
    {
        /// <summary>Below this speed (m/s) we count as blocked.</summary>
        private const float StillSpeed = 0.5f;

        public sealed class State
        {
            public int OrbitSign;
            public float NextFlipAt = float.NegativeInfinity;
            public float StillSince = float.NegativeInfinity;
        }

        [Tooltip("The distance to keep from the target, in metres.")]
        [SerializeField, Min(0f)] private float preferredRange = 12f;

        [Tooltip("Metres either side of the preferred range that are close enough.")]
        [SerializeField, Min(0f)] private float tolerance = 2f;

        [Tooltip("How far ahead round the target to aim while circling, in degrees. Bigger = circles faster. 0 = park.")]
        [SerializeField, Range(0f, 90f)] private float orbitLead = 30f;

        [Tooltip("How hard to fly while circling at range, 0–1.")]
        [SerializeField, Range(0f, 1f)] private float orbitUrgency = 0.55f;

        [Tooltip("Seconds between turning round to circle the other way (picked at random between these).")]
        [SerializeField] private Vector2 reverseEvery = new Vector2(3f, 7f);

        [Tooltip("Seconds stopped (blocked by a wall, asteroid or ship) before circling the other way.")]
        [SerializeField, Min(0.1f)] private float blockedReverseAfter = 1.2f;

        protected override void Enter(in ShipPilotContext ctx, State state)
        {
            state.OrbitSign = ctx.Random.Sign() < 0f ? -1 : 1;
            state.NextFlipAt = ctx.Time + ctx.Random.Range(reverseEvery.x, reverseEvery.y);
            state.StillSince = float.NegativeInfinity;
        }

        protected override void Tick(in ShipPilotContext ctx, State state, in ShipSnapshot target, ref MoveIntent move)
        {
            if (state.OrbitSign == 0)
                Enter(ctx, state);

            if (ctx.Self.Velocity.sqrMagnitude < StillSpeed * StillSpeed)
            {
                if (float.IsNegativeInfinity(state.StillSince))
                    state.StillSince = ctx.Time;
                else if (ctx.Time - state.StillSince >= blockedReverseAfter)
                    Reverse(ctx, state);
            }
            else
                state.StillSince = float.NegativeInfinity;

            if (ctx.Time >= state.NextFlipAt)
                Reverse(ctx, state);

            Vector2 awayFromTarget = Steering.Direction(target.Position, ctx.Self.Position, -ctx.Self.Forward);

            // The spot at the preferred range, a little way round the target from us, so we keep circling.
            Vector2 around = Rotate(awayFromTarget, orbitLead * state.OrbitSign * Mathf.Deg2Rad);
            Vector2 spot = target.Position + around * preferredRange;

            // Hurry more the further off the range we are; never slower than the circling pace.
            float distance = Vector2.Distance(ctx.Self.Position, target.Position);
            float rangeError = Mathf.Abs(distance - preferredRange);
            float urgency = Mathf.Max(orbitLead > 0f ? orbitUrgency : 0f,
                Mathf.Clamp01(rangeError / Mathf.Max(1f, preferredRange * 0.5f)));

            move.GoTo(spot, urgency, tolerance);
        }

        private void Reverse(in ShipPilotContext ctx, State state)
        {
            state.OrbitSign = -state.OrbitSign;
            state.NextFlipAt = ctx.Time + ctx.Random.Range(reverseEvery.x, reverseEvery.y);
            state.StillSince = float.NegativeInfinity;
        }

        private static Vector2 Rotate(Vector2 v, float radians)
        {
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }
    }
}
