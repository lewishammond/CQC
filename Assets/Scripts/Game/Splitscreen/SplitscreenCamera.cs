using UnityEngine;

namespace CQC.Game.Splitscreen
{
    public partial class SplitscreenCamera : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;

        internal Camera WorldCamera => worldCamera;

        internal void SetViewPort(Rect rect)
        {
            worldCamera.rect = rect;
        }

        internal void UseSkybox()
        {
            worldCamera.clearFlags = CameraClearFlags.Skybox;
        }

        internal void ConfigureEmptySlot()
        {
            worldCamera.clearFlags = CameraClearFlags.SolidColor;
            worldCamera.backgroundColor = Color.black;
            worldCamera.cullingMask = 0;
            worldCamera.depth = -1f;
        }
    }
}
