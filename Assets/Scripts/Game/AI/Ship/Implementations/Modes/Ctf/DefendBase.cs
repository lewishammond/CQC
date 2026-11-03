using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// Guards our base: holds a spot on a ring around it, swung toward the nearest known hostile, so the defender meets
    /// raiders on their way in. Pick it with the Own Base target.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/CTF/Defend Base", order = -819)]
    public sealed class DefendBase : ShipTargetMoveBehaviour<ContactsState>
    {
        [Tooltip("Ring radius around the base, in metres.")]
        [SerializeField, Min(0f)] private float guardRadius = 8f;

        [Tooltip("Only swing toward hostiles within this many metres of the base.")]
        [SerializeField, Min(0f)] private float watchRadius = 35f;

        [Tooltip("Degrees per second the guard spot drifts round the ring when no one is near.")]
        [SerializeField] private float patrolSpeed = 20f;

        protected override void Tick(in ShipPilotContext ctx, ContactsState state, in ShipSnapshot target, ref MoveIntent move)
        {
            Vector2 centre = target.Position;
            Vector2 direction;
            if (state.TryNearestHostile(ctx.Owner, centre, out Vector2 threat) && Vector2.Distance(threat, centre) <= watchRadius)
            {
                direction = (threat - centre).normalized;
            }
            else
            {
                float angle = ctx.Time * patrolSpeed * Mathf.Deg2Rad;
                direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            move.GoTo(centre + direction * guardRadius, 0.6f, 1.5f);
        }
    }
}
