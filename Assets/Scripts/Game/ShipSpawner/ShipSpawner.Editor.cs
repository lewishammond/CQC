#if UNITY_EDITOR
using CQC.Game.UI.Palette;
using CQC.Game.Utils;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.ShipSpawner
{
    public partial class ShipSpawner
    {
        // A plain spawner is a respawn point: a faint grey arrow, so it reads apart from the coloured starting spawners.
        /// <summary>Team A's base draws Blue, team B's Red; shared spawners keep <paramref name="shared"/>.</summary>
        protected Color TeamGizmoColour(Color shared) => team switch {
            CQC.Game.Teams.TeamId.A => Superficial35Palette.Blue,
            CQC.Game.Teams.TeamId.B => Superficial35Palette.Red,
            _ => shared
        };

        protected virtual void OnDrawGizmos()
        {
            DrawShipArrow(transform.position, transform.right, TeamGizmoColour(Superficial35Palette.Mist), 0.5f);
        }

        private void OnDrawGizmosSelected()
        {
            Handles.color = Color.red;
            Handles.DrawWireDisc(transform.position, Vector3.forward, occupiedRadius);

            Gizmos.color = Color.red;
            GizmosExtensions.DrawArrow2D(
                transform.position,
                transform.position + transform.right * 0.3f, 0.05f);
        }

        /// <summary>A filled ship-shaped arrow one ship long, pointing along <paramref name="facing"/>.</summary>
        public static void DrawShipArrow(Vector2 centre, Vector2 facing, Color colour, float alpha)
        {
            Vector2 forward = facing.sqrMagnitude > 1e-6f ? facing.normalized : Vector2.up;
            Vector2 side = new(-forward.y, forward.x);
            Vector3 tip = centre + forward * 0.75f, left = centre - forward * 0.55f + side * 0.55f;
            Vector3 right = centre - forward * 0.55f - side * 0.55f, notch = centre - forward * 0.2f;

            Color fill = colour;
            fill.a = 0.85f * alpha;
            Handles.color = fill;
            Handles.DrawAAConvexPolygon(tip, left, notch);
            Handles.DrawAAConvexPolygon(tip, notch, right);
            Color rim = Superficial35Palette.White;
            rim.a = alpha;
            Handles.color = rim;
            Handles.DrawAAPolyLine(2.5f, tip, left, notch, right, tip);
        }
    }
}
#endif
