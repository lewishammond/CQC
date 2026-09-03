using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Splitscreen.Game.Splitscreen
{
    /// <summary>
    /// Creates one HUD instance for each split-screen viewport.  The HUDs remain on an overlay canvas,
    /// but their roots are anchored to the same normalized rectangles as the world cameras.
    /// </summary>
    public class SplitScreenPlayerUiManager : MonoBehaviour
    {
        [SerializeField] private RectTransform playerUiTemplate;

        private readonly List<RectTransform> m_PlayerUiRoots = new();

        internal void SetupPlayerUis(SplitscreenCamera[] cameras)
        {
            if (playerUiTemplate == null)
            {
                Debug.LogWarning("Split-screen UI needs a dedicated player UI prefab assigned.", this);
                return;
            }

            ClearPlayerUis();

            for (var playerIndex = 0; playerIndex < cameras.Length; playerIndex++)
            {
                var playerUi = Instantiate(playerUiTemplate);
                playerUi.name = $"Player {playerIndex + 1} HUD";
                var playerCanvas = playerUi.GetComponent<Canvas>();

                if (playerCanvas == null)
                {
                    Debug.LogWarning("The split-screen UI prefab needs a Canvas on its root.", playerUi);
                    Destroy(playerUi.gameObject);
                    continue;
                }

                playerCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                playerCanvas.worldCamera = cameras[playerIndex].WorldCamera;
                playerCanvas.planeDistance = 1f;
                ConfigureElementScale(playerUi.GetComponent<CanvasScaler>(), cameras[playerIndex].WorldCamera);
                m_PlayerUiRoots.Add(playerUi);
            }
        }

        private void OnDestroy()
        {
            ClearPlayerUis();
        }

        private void ClearPlayerUis()
        {
            foreach (var playerUiRoot in m_PlayerUiRoots)
            {
                if (playerUiRoot != null)
                    Destroy(playerUiRoot.gameObject);
            }

            m_PlayerUiRoots.Clear();
        }

        private static void ConfigureElementScale(CanvasScaler canvasScaler, Camera camera)
        {
            if (canvasScaler == null)
                return;

            canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            var widthScale = Screen.width * camera.rect.width / 1920f;
            var heightScale = Screen.height * camera.rect.height / 1080f;
            canvasScaler.scaleFactor = Mathf.Min(widthScale, heightScale);
        }

    }
}
