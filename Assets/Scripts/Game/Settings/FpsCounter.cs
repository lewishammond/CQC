using CQC.Game.Localization;
using CQC.Game.UI.Palette;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Settings
{
    /// <summary>
    /// The "Show FPS" readout: frames per second in the top-right corner, above everything, updated twice a second.
    /// Created on first use and kept across scenes.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class FpsCounter : MonoBehaviour
    {
        private const float k_Interval = 0.5f;
        private const float k_FontSize = 28f;

        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private static FpsCounter s_Instance;

        private TMP_Text m_Text;
        private string m_Format;
        private int m_Frames;
        private float m_Elapsed;

        public static void SetVisible(bool visible)
        {
            if (!visible) {
                if (s_Instance != null)
                    s_Instance.gameObject.SetActive(false);
                return;
            }
            if (s_Instance == null)
                s_Instance = Create();
            s_Instance.gameObject.SetActive(true);
        }

        private static FpsCounter Create()
        {
            var root = new GameObject("FPS Counter");
            DontDestroyOnLoad(root);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var textObject = new GameObject("Text", typeof(RectTransform));
            textObject.transform.SetParent(root.transform, false);
            var rect = (RectTransform)textObject.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-16f, -12f);
            rect.sizeDelta = new Vector2(200f, k_FontSize + 8f);
            var text = textObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = k_FontSize;
            text.alignment = TextAlignmentOptions.TopRight;
            text.color = Superficial35Palette.Primary;
            text.raycastTarget = false;
            text.outlineWidth = 0.2f;
            text.outlineColor = Superficial35Palette.Black;

            var counter = root.AddComponent<FpsCounter>();
            counter.m_Text = text;
            counter.m_Format = "{0} " + TextTables.Ui("Settings.FpsUnit");
            return counter;
        }

        private void Update()
        {
            m_Frames++;
            m_Elapsed += Time.unscaledDeltaTime;
            if (m_Elapsed < k_Interval)
                return;
            m_Text.SetText(m_Format, Mathf.RoundToInt(m_Frames / m_Elapsed));
            m_Frames = 0;
            m_Elapsed = 0f;
        }
    }
}
