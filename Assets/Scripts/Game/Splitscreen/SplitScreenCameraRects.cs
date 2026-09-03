using UnityEngine;

namespace CQC.Game.Splitscreen.Game.Splitscreen
{
    public class SplitScreenCameraRects : MonoBehaviour
    {
        internal void SetupCameraRects(int cameraCount, in SplitscreenCamera[] cameras, SplitScreenMode splitMode)
        {
            Debug.Assert(cameraCount is >= 1 and <= 8 && cameraCount <= cameras.Length);

            switch (cameraCount)
            {
                case 1:
                    cameras[0].SetViewPort(new Rect(0f, 0f, 1f, 1f));
                    break;
                case 2 when splitMode == SplitScreenMode.LeftRight:
                    cameras[0].SetViewPort(new Rect(0f, 0f, 0.5f, 1f));
                    cameras[1].SetViewPort(new Rect(0.5f, 0f, 0.5f, 1f));
                    break;
                case 2 when splitMode == SplitScreenMode.TopBottom:
                    cameras[0].SetViewPort(new Rect(0f, 0.5f, 1f, 0.5f));
                    cameras[1].SetViewPort(new Rect(0f, 0f, 1f, 0.5f));
                    break;
                case >= 3 and <= 8:
                    int columns = Mathf.CeilToInt(cameraCount / 2f);
                    float width = 1f / columns;

                    for (int i = 0; i < cameraCount; i++)
                    {
                        int row = i / columns;
                        float x = i % columns * width;
                        float y = 0.5f - row * 0.5f;
                        cameras[i].SetViewPort(new Rect(x, y, width, 0.5f));
                    }
                    break;
            }
        }
    }
}
