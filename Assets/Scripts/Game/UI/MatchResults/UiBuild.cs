using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.MatchResults
{
    /// <summary>Builds the results screen's graphics in code, the way the match intro does.</summary>
    internal static class UiBuild
    {
        public const float ShadowDrop = 8f;
        public const float ShadowAlpha = 0.6f;

        public static RectTransform Rect(string objectName, Transform parent, Vector2 size)
        {
            var rt = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Plate(string objectName, Transform parent, Vector2 size, Color color, float alpha, Sprite sprite)
        {
            var image = Image(objectName, parent, color, alpha);
            image.sprite = sprite;
            image.type = sprite != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            // Native pixel size, so outlines match the menus' 4px frames.
            image.pixelsPerUnitMultiplier = 1f;
            image.rectTransform.sizeDelta = size;
            return image;
        }

        public static Image Image(string objectName, Transform parent, Color color, float alpha)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = WithAlpha(color, alpha);
            image.raycastTarget = false;
            return image;
        }

        public static TextMeshProUGUI Text(string objectName, Transform parent, TMP_FontAsset font, float size,
            Color color, float width, TextAlignmentOptions alignment)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (font != null)
                text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.rectTransform.sizeDelta = new Vector2(width, size * 1.3f);
            text.text = string.Empty;
            return text;
        }

        /// <summary>Text that shrinks to fit its rect rather than spilling over its plate.</summary>
        public static void AutoSize(TextMeshProUGUI text, float max, float minFraction = 0.5f)
        {
            text.enableAutoSizing = true;
            text.fontSizeMax = max;
            text.fontSizeMin = max * minFraction;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
