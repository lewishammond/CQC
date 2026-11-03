#if CQC_DEBUG_ALLOW_FLAG_DEBUG && EXT_DEBUG_ENABLE

using System.Collections.Generic;
using CQC.Game.DebugMenu;
using CQC.Game.Ship;
using extDebug.Menu;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Props.CTF
{
    public partial class FlagAttachment
    {
        private const int DebugPlayerId = 1;

        private readonly List<DMItem> debugItems = new();

        partial void RegisterDebugMenu() {
            string branch = $"{DebugMenuPaths.CaptureTheFlag}{name} [{GetHashCode()}]/";
            debugItems.Add(DM.Add(branch + "Attach To P1", _ => DebugAttachToPlayerOne()));
            debugItems.Add(DM.Add(branch + "Drop Flag", _ => DebugDrop()));
        }

        partial void UnregisterDebugMenu() {
            foreach (DMItem item in debugItems)
                item.Parent?.Remove(item);
            debugItems.Clear();
        }

        // Teleports the flag to its spot behind Player 1's ship, then attaches it there.
        private void DebugAttachToPlayerOne() {
            ShipMovement shipMovement = FindPlayerShip(DebugPlayerId);
            PhysicsPose ship = shipMovement == null ? null : shipMovement.GetComponent<PhysicsPose>();
            if (ship == null) {
                Debug.LogWarning($"{name}: no ship for player {DebugPlayerId} to attach the flag to.", this);
                return;
            }

            PhysicsBody shipBody = ship.body;
            PhysicsBody flagBody = flagPose.body;
            if (!shipBody.isValid || !flagBody.isValid)
                return;

            PhysicsTransform shipTransform = shipBody.transform;
            Vector2 spot = shipTransform.TransformPoint(Vector2.down * followDistance);
            flagBody.transform = new PhysicsTransform(spot, shipTransform.rotation);
            flagBody.linearVelocity = shipBody.linearVelocity;
            flagBody.angularVelocity = shipBody.angularVelocity;

            // Through FlagState so the phase, trigger mode and look follow.
            if (TryGetComponent(out FlagState state))
                state.Pickup(shipMovement);
            else
                AttachTo(ship);
        }

        private void DebugDrop() {
            if (TryGetComponent(out FlagState state))
                state.Drop();
            else
                DetachFrom(carrier);
        }

        private static ShipMovement FindPlayerShip(int playerId) {
            IReadOnlyList<ShipMovement> ships = ShipRegistry.All;
            for (int i = 0; i < ships.Count; i++) {
                if (ShipOwner.IdOf(ships[i].gameObject) == playerId)
                    return ships[i];
            }
            return null;
        }
    }
}

#endif
