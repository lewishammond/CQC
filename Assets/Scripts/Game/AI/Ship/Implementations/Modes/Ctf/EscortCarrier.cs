using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// Escorts a teammate carrying the enemy flag home: holds a slot a little ahead of the carrier, between it and the
    /// nearest known threat, so attackers meet the escort first. Pick it with the Friendly Carrier target.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/CTF/Escort Carrier", order = -820)]
    public sealed class EscortCarrier : ShipTargetMoveBehaviour<ContactsState>
    {
        [Tooltip("Metres from the carrier to hold.")]
        [SerializeField, Min(1f)] private float escortDistance = 6f;

        [Tooltip("How far ahead of the carrier (along its travel) the slot leans, in seconds of its velocity.")]
        [SerializeField, Min(0f)] private float leadSeconds = 0.5f;

        protected override void Tick(in ShipPilotContext ctx, ContactsState state, in ShipSnapshot target, ref MoveIntent move)
        {
            CtfIntel.TeammateCarrying(ctx.Owner, out ShipMovement carrier);
            Vector2 carrierPosition = carrier != null ? carrier.Position : target.Position;
            Vector2 carrierVelocity = carrier != null ? carrier.Velocity : target.Velocity;
            Vector2 ahead = carrierPosition + carrierVelocity * leadSeconds;

            Vector2 side = state.TryNearestHostile(ctx.Owner, carrierPosition, out Vector2 threat)
                ? (threat - carrierPosition).normalized
                : carrierVelocity.sqrMagnitude > 0.25f ? carrierVelocity.normalized : (ctx.Self.Position - carrierPosition).normalized;
            if (side.sqrMagnitude < 0.01f)
                side = Vector2.up;

            move.GoTo(ahead + side * escortDistance, 1f, 1.5f);
        }
    }
}
