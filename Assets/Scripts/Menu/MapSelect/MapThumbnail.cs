using System;
using DG.Tweening;
using TMPro;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CQC.Game.Menu.MapSelect
{
    /// <summary>
    /// One tile in the map strip. Not a Selectable, so focus stays on the carousel; the mouse clicks tiles directly.
    /// Unselected tiles are dimmed and greyed with the idle material; the selected one grows and lights its frame.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Map Thumbnail")]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class MapThumbnail : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("Parts")]
        [SerializeField, Tooltip("Scaled up when selected. A child, so the layout slot keeps its size.")]
        private RectTransform scaleRoot;
        [SerializeField] private Image preview;
        [SerializeField, Tooltip("Shown instead of the preview on the Random tile.")] private GameObject randomGlyph;
        [SerializeField] private Graphic frame;
        [SerializeField] private TMP_Text label;
        [SerializeField, Tooltip("Shown while the map is locked in this build. Optional.")] private GameObject lockIcon;
        [SerializeField, Tooltip("CQC/UI/Desaturate material put on the preview while unselected.")]
        private Material idleMaterial;

        [Header("Look")]
        [SerializeField, Min(0f)] private float selectedScale = 1.12f;
        [SerializeField, Range(0f, 1f)] private float idleAlpha = 0.6f;
        [SerializeField, Range(0f, 1f)] private float hoverAlpha = 0.9f;
        [SerializeField] private Color idleFrame = Superficial35Palette.Ocean;
        [SerializeField] private Color hoverFrame = Superficial35Palette.Cyan;
        [SerializeField] private Color selectedFrame = Superficial35Palette.Ice;
        [SerializeField, Min(0f)] private float fadeDuration = 0.15f;

        /// <summary>Raised with this tile's index when clicked.</summary>
        public event Action<int> Clicked;

        private CanvasGroup m_Group;
        private int m_Index;
        private bool m_Selected;
        private bool m_Hovered;
        private bool m_Locked;

        private CanvasGroup Group => m_Group != null ? m_Group : m_Group = GetComponent<CanvasGroup>();

        public void Setup(int index, Sprite sprite, string text, bool isRandom, bool locked = false)
        {
            m_Index = index;
            m_Locked = locked;
            SetPreview(sprite, isRandom);
            if (label != null)
                label.text = text;
            if (lockIcon != null)
                lockIcon.SetActive(locked);
            Refresh(true);
        }

        public void SetPreview(Sprite sprite, bool isRandom = false)
        {
            if (randomGlyph != null)
                randomGlyph.SetActive(isRandom);
            if (preview == null)
                return;
            preview.sprite = sprite;
            preview.enabled = !isRandom && sprite != null;
        }

        public void SetSelected(bool selected, bool instant)
        {
            m_Selected = selected;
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

        private void OnDisable()
        {
            m_Hovered = false;
            Group.DOKill();
            if (scaleRoot != null)
                scaleRoot.DOKill();
        }

        private void Refresh(bool instant)
        {
            float duration = instant ? 0f : fadeDuration;
            float alpha = m_Selected ? 1f : m_Hovered ? hoverAlpha : idleAlpha;
            Color frameColor = m_Selected ? selectedFrame : m_Hovered ? hoverFrame : idleFrame;
            float scale = m_Selected ? selectedScale : 1f;

            if (preview != null)
                // Locked maps stay greyed, like locked game modes.
                preview.material = (m_Selected || m_Hovered) && !m_Locked ? null : idleMaterial;

            Group.DOKill();
            if (scaleRoot != null)
                scaleRoot.DOKill();
            if (instant) {
                Group.alpha = alpha;
                if (scaleRoot != null)
                    scaleRoot.localScale = Vector3.one * scale;
            } else {
                Group.DOFade(alpha, duration).SetUpdate(true).SetLink(gameObject);
                if (scaleRoot != null)
                    scaleRoot.DOScale(scale, duration).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
            }

            if (frame != null) {
                // CrossFadeColor tints the CanvasRenderer, which multiplies with Graphic.color, so keep that white.
                frame.color = Color.white;
                frame.CrossFadeColor(frameColor, duration, true, true);
            }
        }
    }
}
