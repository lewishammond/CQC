using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// Holds a King of the Hill zone: orbits inside it at a share of its radius, weaving in and out so the holder is
    /// never a sitting duck, and swings the orbit toward the nearest known hostile near the hill so the holder meets
    /// intruders instead of showing them its back. Pick it with the Current Hill target.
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
                direction = (threat - centre).normalized;
            }
            else
            {
                float angle = ctx.Time * orbitSpeed * Mathf.Deg2Rad;
                direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            float wobble = Mathf.Sin(ctx.Time * 1.3f) * weave;
            float radius = Mathf.Clamp(orbit + wobble, 0f, hillRadius * 0.9f);
            move.GoTo(centre + direction * radius, Mathf.Lerp(urgency, 1f, ctx.Boldness), 1f);
        }
    }
}
