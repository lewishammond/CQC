#if CQC_DEBUG_ALLOW_SPLITCAM_DEBUG && EXT_DEBUG_ENABLE

using UnityEngine;

namespace CQC.Game.Splitscreen
{
    public partial class SplitscreenCamera
    {
        internal void SetDebugColor(Color color)
        {
            worldCamera.clearFlags = CameraClearFlags.SolidColor;
            worldCamera.backgroundColor = color;
        }
    }
}

#endif
