using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// Holds a King of the Hill zone: orbits inside it at a share of its radius, weaving in and out so the holder is
    /// never a sitting duck, and swings the orbit toward the nearest known hostile near the hill so the holder meets
    /// intruders instead of showing them its back. Never flies out: the hold spot is clamped to <see cref="maxShare"/> of
    /// the radius, and when momentum would carry the ship past it the spot swings back across the centre. Pick it with
    /// the Current Hill target.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/KOTH/Hold Hill", order = -817)]
    public sealed class HoldHill : ShipTargetMoveBehaviour<ContactsState>
    {
        [Tooltip("Orbit radius as a share of the hill's radius.")]
        [SerializeField, Range(0f, 1f)] private float orbitShare = 0.6f;

        [Tooltip("Hill radius assumed when the target isn't a hill, in metres.")]
        [SerializeField, Min(0.1f)] private float fallbackRadius = 8f;

        [Tooltip("Metres the orbit weaves in and out.")]
        [SerializeField, Min(0f)] private float weave = 1.5f;

        [Tooltip("Degrees per second the hold spot drifts round the orbit when nobody is near.")]
        [SerializeField] private float orbitSpeed = 30f;

        [Tooltip("Only swing toward hostiles within this many metres of the hill's edge.")]
        [SerializeField, Min(0f)] private float watchMargin = 20f;

        [Tooltip("Degrees the hold spot sweeps either side of the nearest hostile, so a holder facing an intruder keeps moving instead of parking.")]
        [SerializeField, Range(0f, 90f)] private float strafeArc = 55f;

        [Tooltip("Sweeps per second across the strafe arc.")]
        [SerializeField, Min(0f)] private float strafeRate = 0.35f;

        [Tooltip("Furthest the hold spot may sit from the centre, as a share of the hill's radius.")]
        [SerializeField, Range(0.1f, 1f)] private float maxShare = 0.75f;

        [Tooltip("Seconds of drift to look ahead: if we'd be past Max Share by then, turn back toward the centre.")]
        [SerializeField, Min(0f)] private float driftLookSeconds = 0.6f;

        [Tooltip("0 = drift lazily round the orbit, 1 = as fast as possible.")]
        [SerializeField, Range(0f, 1f)] private float urgency = 0.6f;

        protected override void Tick(in ShipPilotContext ctx, ContactsState state, in ShipSnapshot target, ref MoveIntent move)
        {
            Vector2 centre = target.Position;
            float hillRadius = ctx.Target.Source is HillObjective hill && hill.Radius > 0f ? hill.Radius : fallbackRadius;
            float orbit = hillRadius * orbitShare;

            Vector2 direction;
            if (state.TryNearestHostile(ctx.Owner, centre, out Vector2 threat)
                && Vector2.Distance(threat, centre) <= hillRadius + watchMargin
                && (threat - centre).sqrMagnitude > 0.01f)
            {
                // Face the intruder but keep sweeping side to side: a parked holder is a free kill and dull to fight.
                float sweep = Mathf.Sin(ctx.Time * strafeRate * 2f * Mathf.PI) * strafeArc * Mathf.Deg2Rad;
                Vector2 toward = (threat - centre).normalized;
                float cos = Mathf.Cos(sweep), sin = Mathf.Sin(sweep);
                direction = new Vector2(toward.x * cos - toward.y * sin, toward.x * sin + toward.y * cos);
            }
            else
            {
                float angle = ctx.Time * orbitSpeed * Mathf.Deg2Rad;
                direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            float wobble = Mathf.Sin(ctx.Time * 1.3f) * weave;
            float radius = Mathf.Clamp(orbit + wobble, 0f, hillRadius * maxShare);
            Vector2 spot = HillGeometry.KeepInside(centre, hillRadius, ctx.Self.Position, ctx.Self.Velocity, driftLookSeconds,
                maxShare, centre + direction * radius);
            move.GoTo(spot, Mathf.Lerp(urgency, 1f, ctx.Boldness), 1f);
        }
    }
}
