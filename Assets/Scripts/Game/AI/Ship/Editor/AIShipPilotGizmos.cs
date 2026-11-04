using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.AI.Ship.Editor
{
    /// <summary>
    /// Scene view gizmos for a selected AI pilot: where it wants to go and face, its perceived vs real target, the
    /// clean vs humanised sticks, and its navigation path (legs through small rocks in orange, a red ring while stuck,
    /// and the brushing speed as a label).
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

            DrawNavigation(pilot.Navigator, self);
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

        private static void DrawNavigation(Navigation.ShipNavigator navigator, Vector3 self)
        {
            if (navigator == null)
                return;

            if (navigator.IsFollowingPath)
            {
                var waypoints = navigator.Path.Waypoints;
                var softLegs = navigator.Path.SoftLegs;
                Vector3 previous = self;
                for (int i = navigator.WaypointIndex; i < waypoints.Count; i++)
                {
                    bool soft = i < softLegs.Count && softLegs[i];
                    Gizmos.color = soft ? Superficial35Palette.Orange : Superficial35Palette.Mint;
                    Vector3 next = waypoints[i];
                    Gizmos.DrawLine(previous, next);
                    Gizmos.DrawWireSphere(next, k_MarkerRadius * 0.5f);
                    previous = next;
                }
            }

            if (navigator.IsStuck)
            {
                Gizmos.color = Superficial35Palette.Red;
                Gizmos.DrawWireSphere(self, 1.5f);
            }

            if (navigator.BrushingAllowed)
                Handles.Label(self + Vector3.down * 1.2f, $"brush {navigator.ToleratedImpactSpeed:0.0} m/s");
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
