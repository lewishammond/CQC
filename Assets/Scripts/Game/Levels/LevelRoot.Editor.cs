#if UNITY_EDITOR
using System.Collections.Generic;
using CQC.Game.ShipSpawner;
using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Levels
{
    public partial class LevelRoot
    {
        private const float k_ViewAspect = 16f / 9f;
        private static readonly List<StartingSpawner> s_GizmoSpawners = new();

        /// <summary>One player's full-screen view centred on <paramref name="centre"/>, for overlays.</summary>
        public Rect PlayerViewRect(Vector2 centre)
        {
            Vector2 size = new(playerViewHalfHeight * 2f * k_ViewAspect, playerViewHalfHeight * 2f);
            return new Rect(centre - size * 0.5f, size);
        }

        /// <summary>
        /// The world area the map-select picture shows, always 16:9. Until one is set it frames the whole arena.
        /// </summary>
        public Rect PreviewArea
        {
            get
            {
                Vector2 centre = previewCentre;
                float width = previewWidth;
                if (width <= 0f)
                {
                    centre = Arena != null ? Arena.Center : (Vector2)transform.position;
                    width = (Arena != null ? Arena.Radius : 40f) * 2.2f * k_ViewAspect;
                }

                var size = new Vector2(width, width / k_ViewAspect);
                return new Rect(centre - size * 0.5f, size);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!showViewOverlay)
                return;

            GetSpawners(s_GizmoSpawners);
            foreach (StartingSpawner spawner in s_GizmoSpawners)
                DrawPlayerView(this, spawner.Position, 0.35f);
            s_GizmoSpawners.Clear();
        }

        /// <summary>Draws one player's view rectangle and a ship silhouette for scale at <paramref name="centre"/>.</summary>
        public static void DrawPlayerView(LevelRoot root, Vector2 centre, float alpha)
        {
            Rect view = root != null ? root.PlayerViewRect(centre) : new Rect(centre, Vector2.zero);
            Color colour = Superficial35Palette.Mint;
            colour.a = alpha;
            Handles.color = colour;
            Vector3 a = new(view.xMin, view.yMin), b = new(view.xMax, view.yMin);
            Vector3 c = new(view.xMax, view.yMax), d = new(view.xMin, view.yMax);
            Handles.DrawDottedLines(new[] { a, b, b, c, c, d, d, a }, 4f);

            colour = Superficial35Palette.Gold;
            colour.a = Mathf.Min(1f, alpha * 2f);
            Handles.color = colour;
            Handles.DrawWireDisc(centre, Vector3.forward, ShipSize * 0.5f);
        }
    }
}
#endif
