using System;
using CQC.Game.Menu.GameModeSelect;
using TMPro;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CQC.Game.Menu.MapSelect
{
    /// <summary>
    /// One variant tab. Not a Selectable, so focus stays on the carousel; gamepad cycles variants with the shoulders
    /// and the mouse clicks tabs directly.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Map Variant Tab")]
    public sealed class MapVariantTab : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Graphic background;
        [SerializeField] private TMP_Text label;

        [Header("Colours")]
        [SerializeField] private GameModeSelectButton.StateColors idle = new(Superficial35Palette.Ocean, Superficial35Palette.Ice);
        [SerializeField] private GameModeSelectButton.StateColors hovered = new(Superficial35Palette.Cyan, Superficial35Palette.Black);
        [SerializeField, Tooltip("The variant that will be played.")]
        private GameModeSelectButton.StateColors active = new(Superficial35Palette.Ice, Superficial35Palette.Black);
        [SerializeField, Min(0f)] private float fadeDuration = 0.08f;

        /// <summary>Raised with this tab's index when clicked.</summary>
        public event Action<int> Clicked;

        private int m_Index;
        private bool m_Active;
        private bool m_Hovered;

        public void Setup(int index, string text, bool isActive)
        {
            m_Index = index;
            if (label != null)
                label.text = text;
            SetActive(isActive, true);
        }

        public void SetActive(bool isActive, bool instant = false)
        {
            m_Active = isActive;
            Refresh(instant);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                Clicked?.Invoke(m_Index);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!PointerHover.Allowed)
                return;
            m_Hovered = true;
            Refresh(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            m_Hovered = false;
            Refresh(false);
        }

        private void OnDisable() => m_Hovered = false;

        private void Refresh(bool instant)
        {
            var colors = m_Active ? active : m_Hovered ? hovered : idle;
            float duration = instant ? 0f : fadeDuration;
            Fade(background, colors.background, duration);
            Fade(label, colors.foreground, duration);
        }

        private static void Fade(Graphic graphic, Color color, float duration)
        {
            if (graphic == null)
                return;
            graphic.color = Color.white;
            graphic.CrossFadeColor(color, duration, true, true);
        }
    }
}
