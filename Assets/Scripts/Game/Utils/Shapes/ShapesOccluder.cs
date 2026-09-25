using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.Utils.Shapes {
    /// <summary>
    /// Shapes immediate-mode panels are drawn by the canvas after every UI graphic, so sibling order cannot
    /// cover them. Put this on a UI element (e.g. a modal dialog) to hide the Shapes panels that sit beneath it
    /// while it is active. Panels opt in by checking <see cref="IsOccluded"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("CQC/UI/Shapes Occluder")]
    public sealed class ShapesOccluder : MonoBehaviour {
        private static readonly List<ShapesOccluder> Active = new();
        private static readonly Vector3[] Corners = new Vector3[4];

        [SerializeField] private RectTransform coverRect;

        private RectTransform CoverRect => coverRect != null ? coverRect : transform as RectTransform;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Active.Clear();

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        /// <summary>True when an active occluder is drawn after the panel and fully covers its rect.</summary>
        public static bool IsOccluded(RectTransform panel) {
            if (panel == null || Active.Count == 0)
                return false;

            Canvas canvas = panel.GetComponentInParent<Canvas>();
            Canvas rootCanvas = canvas != null ? canvas.rootCanvas : null;
            panel.GetWorldCorners(Corners);

            foreach (ShapesOccluder occluder in Active) {
                RectTransform cover = occluder.CoverRect;
                if (cover == null || !DrawsAfter(cover, panel))
                    continue;

                Canvas coverCanvas = cover.GetComponentInParent<Canvas>();
                if (coverCanvas == null || coverCanvas.rootCanvas != rootCanvas)
                    continue;

                if (Covers(cover, Corners))
                    return true;
            }

            return false;
        }

        internal static bool Covers(RectTransform cover, Vector3[] worldCorners) {
            Rect rect = cover.rect;
            foreach (Vector3 corner in worldCorners) {
                if (!rect.Contains(cover.InverseTransformPoint(corner)))
                    return false;
            }

            return true;
        }

        /// <summary>True when <paramref name="a"/> is drawn after <paramref name="b"/> in canvas hierarchy order.</summary>
        internal static bool DrawsAfter(Transform a, Transform b) {
            if (b.IsChildOf(a))
                return false;
            if (a.IsChildOf(b))
                return true;

            int depthA = Depth(a);
            int depthB = Depth(b);
            while (depthA > depthB) {
                a = a.parent;
                depthA--;
            }

            while (depthB > depthA) {
                b = b.parent;
                depthB--;
            }

            while (a.parent != b.parent) {
                a = a.parent;
                b = b.parent;
            }

            return a.GetSiblingIndex() > b.GetSiblingIndex();
        }

        private static int Depth(Transform transform) {
            int depth = 0;
            for (; transform.parent != null; transform = transform.parent)
                depth++;
            return depth;
        }
    }
}
