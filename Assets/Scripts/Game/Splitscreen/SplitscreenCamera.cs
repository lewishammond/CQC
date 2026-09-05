using UnityEngine;

namespace CQC.Game.Splitscreen
{
    public partial class SplitscreenCamera : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;

        internal Camera WorldCamera => GetWorldCamera();

        private Camera GetWorldCamera()
        {
            // Empty split-screen slots are created at runtime with AddComponent, so there is
            // no serialized camera reference to restore before they are configured.
            if (worldCamera == null)
                worldCamera = GetComponent<Camera>();

            return worldCamera;
        }

        internal void SetViewPort(Rect rect)
        {
            GetWorldCamera().rect = rect;
        }

        internal void UseSkybox()
        {
            GetWorldCamera().clearFlags = CameraClearFlags.Skybox;
        }

        internal void ConfigureEmptySlot()
        {
            var camera = GetWorldCamera();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = 0;
            camera.depth = -1f;
        }
    }
}
