using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    using Shapes;
    using UnityEngine;
    using UnityEngine.Rendering;

    public interface ISetCamera
    {
        void SetCamera(Camera camera);
    }
    
    [ExecuteAlways]
    public class ShapesCircleCutout : ImmediateModeShapeDrawer, ISetCamera
    {
        [Header("Overlay")] [SerializeField] private Color overlayColor = new Color(0f, 0f, 0f, 0.75f);

        [Header("Cutout")] [Min(0f)] [SerializeField]
        private float cutoutRadius = 150f; // pixels

        [Header("Camera")] [SerializeField] private Camera targetCamera;

        public void SetCamera(Camera cam)
        {
            targetCamera = cam;
        }

        public override void DrawShapes(Camera cam)
        {
            // Prevent drawing into Scene view / other cameras if desired
            if (targetCamera != null && cam != targetCamera)
                return;

            if (cam.cameraType == CameraType.SceneView)
                return;

            using (Draw.Command(cam))
            {
                Draw.ResetAllDrawStates();

                // This is intended as a screen overlay.
                Draw.BlendMode = ShapesBlendMode.Transparent;
                Draw.ZTest = CompareFunction.Always;
                
                // Keep the hole size independent of camera distance/resolution.
                Draw.RadiusSpace = ThicknessSpace.Noots;
                Draw.ThicknessSpace = ThicknessSpace.Noots;

                float width = cam.pixelWidth;
                float height = cam.pixelHeight;

                // Radius from screen centre to its furthest corner.
                float outerRadius =
                    Mathf.Sqrt(width * width + height * height) * 0.5f + 2f;

                float innerRadius = Mathf.Clamp(
                    cutoutRadius,
                    0f,
                    outerRadius
                );

                // Shapes' ring radius is measured to the centre of its thickness:
                //
                // inner = radius - thickness / 2
                // outer = radius + thickness / 2
                //
                // Therefore:
                float ringThickness = outerRadius - innerRadius;
                float ringRadius = (outerRadius + innerRadius) * 0.5f;

                // Put the ring directly in front of the camera.
                Vector3 position = cam.ViewportToWorldPoint(
                    new Vector3(
                        0.5f,
                        0.5f,
                        cam.nearClipPlane + 0.01f
                    )
                );

                Draw.Ring(
                    pos: position,
                    normal: cam.transform.forward,
                    radius: ringRadius,
                    thickness: ringThickness,
                    colors: DiscColors.Flat(overlayColor)
                );
            }
        }
    }
}