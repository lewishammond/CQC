using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.AI.Ship.Editor
{
    /// <summary>
    /// Scene view gizmos for a selected AI pilot: where it wants to go and face, its perceived vs real target, and the
    /// clean vs humanised sticks.
    /// </summary>
    internal static class AIShipPilotGizmos
    {
        private const float k_StickLength = 3f;
        private const float k_MarkerRadius = 0.3f;

        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void Draw(AIShipPilot component, GizmoType type)
        {
            ShipPilot pilot = component.Pilot;
            if (!Application.isPlaying || pilot == null || !pilot.Self.IsValid)
                return;

            Vector3 self = pilot.Self.Position;
            ShipIntent intent = pilot.Intent;

            if (intent.Move.Mode == MoveMode.ToPoint)
            {
                Gizmos.color = Superficial35Palette.Lime;
                Gizmos.DrawLine(self, intent.Move.Point);
                Gizmos.DrawWireSphere(intent.Move.Point, Mathf.Max(k_MarkerRadius, intent.Move.ArriveRadius));
            }
            else if (intent.Move.Mode == MoveMode.AtVelocity)
            {
                Gizmos.color = Superficial35Palette.Lime;
                Gizmos.DrawLine(self, self + (Vector3)intent.Move.Velocity);
            }

            Vector2 facing = intent.Facing.DirectionFrom(pilot.Self.Position);
            if (facing.sqrMagnitude > 0f)
            {
                Gizmos.color = Superficial35Palette.Cyan;
                Gizmos.DrawLine(self, self + (Vector3)(facing.normalized * k_StickLength * 1.5f));
            }

            DrawTarget(pilot.GetTarget(ShipChannel.Move));
            DrawTarget(pilot.GetTarget(ShipChannel.Facing));

            Gizmos.color = Superficial35Palette.Gray;
            Gizmos.DrawLine(self, self + (Vector3)(pilot.Translated.Aim * k_StickLength));
            Gizmos.DrawLine(self, self + (Vector3)(pilot.Translated.Move * k_StickLength));

            Gizmos.color = pilot.Controls.PrimaryFire ? Superficial35Palette.Red : Superficial35Palette.Yellow;
            Gizmos.DrawLine(self, self + (Vector3)(pilot.Controls.Aim * k_StickLength));
            Gizmos.color = Superficial35Palette.Orange;
            Gizmos.DrawLine(self, self + (Vector3)(pilot.Controls.Move * k_StickLength));
        }

        private static void DrawTarget(IPerceivedTarget target)
        {
            if (target == null)
                return;

            if (target.Truth.IsValid)
            {
                Gizmos.color = Superficial35Palette.Mist;
                Gizmos.DrawWireSphere(target.Truth.Position, k_MarkerRadius);
            }

            if (target.Perceived.IsValid)
            {
                Gizmos.color = Superficial35Palette.Magenta;
                Gizmos.DrawWireSphere(target.Perceived.Position, k_MarkerRadius * 1.5f);
                if (target.Truth.IsValid)
                    Gizmos.DrawLine(target.Perceived.Position, target.Truth.Position);
            }
        }
    }
}
