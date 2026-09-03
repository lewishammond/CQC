using UnityEngine;

namespace CQC.Game.Splitscreen
{
    public partial class SplitscreenCamera : MonoBehaviour
    {
        private Camera m_WorldCamera;

        internal Camera WorldCamera => m_WorldCamera;

        private void Awake()
        {
            m_WorldCamera = GetComponent<Camera>();
        }

        internal void SetViewPort(Rect rect)
        {
            m_WorldCamera.rect = rect;
        }

        internal void UseSkybox()
        {
            m_WorldCamera.clearFlags = CameraClearFlags.Skybox;
        }

        internal void ConfigureEmptySlot()
        {
            m_WorldCamera.clearFlags = CameraClearFlags.SolidColor;
            m_WorldCamera.backgroundColor = Color.black;
            m_WorldCamera.cullingMask = 0;
            m_WorldCamera.depth = -1f;
        }
    }
}
