using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// The carrier waits near home while the enemy holds our flag (it can't score until ours is back): hangs back from
    /// the base on the side away from the nearest known hostile and keeps moving. Pick it with the Own Base target.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/CTF/Hold With Flag", order = -818)]
    public sealed class HoldWithFlag : ShipTargetMoveBehaviour<ContactsState>
    {
        [Tooltip("Metres from our base to wait.")]
        [SerializeField, Min(0f)] private float holdDistance = 10f;

        [Tooltip("Metres of slow weaving around the hold spot, so the carrier isn't a sitting duck.")]
        [SerializeField, Min(0f)] private float weave = 3f;

        protected override void Tick(in ShipPilotContext ctx, ContactsState state, in ShipSnapshot target, ref MoveIntent move)
        {
            Vector2 home = target.Position;
            Vector2 away = state.TryNearestHostile(ctx.Owner, ctx.Self.Position, out Vector2 threat)
                ? (home - threat).normalized
                : (ctx.Self.Position - home).normalized;
            if (away.sqrMagnitude < 0.01f)
                away = Vector2.down;

            Vector2 across = new(-away.y, away.x);
            Vector2 spot = home + away * holdDistance + across * (Mathf.Sin(ctx.Time * 0.8f) * weave);
            move.GoTo(spot, 0.7f, 1f);
        }
    }
}
