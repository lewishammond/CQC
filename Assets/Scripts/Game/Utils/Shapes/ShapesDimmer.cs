using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Utils.Shapes {
    /// <summary>
    /// Shapes immediate-mode panels are drawn by the canvas after every UI graphic, so a dimming overlay cannot
    /// darken them. Put this on the overlay (e.g. a black semi-transparent Image) so Shapes panels that sit beneath
    /// it and are fully covered by it are tinted with the overlay's colour instead. Panels opt in by passing their
    /// colours through <see cref="Apply"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Graphic))]
    [AddComponentMenu("CQC/UI/Shapes Dimmer")]
    public sealed class ShapesDimmer : MonoBehaviour {
        private static readonly List<ShapesDimmer> Active = new();
        private static readonly Vector3[] Corners = new Vector3[4];

        private Graphic graphic;

        private Graphic Overlay => graphic != null ? graphic : graphic = GetComponent<Graphic>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Active.Clear();

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        /// <summary>Returns <paramref name="color"/> blended with every active dimmer drawn after and covering the panel.</summary>
        public static Color Apply(RectTransform panel, Color color) {
            if (panel == null || Active.Count == 0)
                return color;

            Canvas canvas = panel.GetComponentInParent<Canvas>();
            Canvas rootCanvas = canvas != null ? canvas.rootCanvas : null;
            panel.GetWorldCorners(Corners);

            foreach (ShapesDimmer dimmer in Active) {
                Graphic overlay = dimmer.Overlay;
                if (overlay == null || !overlay.isActiveAndEnabled)
                    continue;

                RectTransform cover = overlay.rectTransform;
                if (!ShapesOccluder.DrawsAfter(cover, panel))
                    continue;

                Canvas coverCanvas = cover.GetComponentInParent<Canvas>();
                if (coverCanvas == null || coverCanvas.rootCanvas != rootCanvas)
                    continue;

                if (!ShapesOccluder.Covers(cover, Corners))
                    continue;

                Color tint = overlay.color;
                float alpha = tint.a * overlay.canvasRenderer.GetInheritedAlpha();
                float alphaKept = color.a;
                color = Color.Lerp(color, tint, alpha);
                color.a = alphaKept;
            }

            return color;
        }
    }
}
