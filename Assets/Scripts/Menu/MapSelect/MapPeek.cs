using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CQC.Game.Menu.MapSelect
{
    /// <summary>
    /// Greyed, dimmed preview of the neighbouring map beside the hero. Brightens on hover; a click steps toward it.
    /// Give the preview a CQC/UI/Desaturate material to drain its colour; the tint below darkens it.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Map Peek")]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class MapPeek : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image preview;
        [SerializeField] private TMP_Text label;
        [SerializeField, Tooltip("-1 for the previous map, +1 for the next.")] private int direction = 1;
        [SerializeField, Range(0f, 1f)] private float idleAlpha = 0.35f;
        [SerializeField, Range(0f, 1f)] private float hoverAlpha = 0.75f;
        [SerializeField, Tooltip("Multiplied into the preview at rest.")] private Color idleTint = new(0.45f, 0.45f, 0.45f, 1f);
        [SerializeField, Tooltip("Multiplied into the preview while hovered.")] private Color hoverTint = new(0.8f, 0.8f, 0.8f, 1f);
        [SerializeField, Min(0f)] private float fadeDuration = 0.18f;

        /// <summary>Raised with this peek's direction when it is clicked.</summary>
        public event Action<int> Clicked;

        private CanvasGroup m_Group;
        private bool m_Hovered;

        private CanvasGroup Group => m_Group != null ? m_Group : m_Group = GetComponent<CanvasGroup>();
        private float RestAlpha => m_Hovered ? hoverAlpha : idleAlpha;
        private Color RestTint => m_Hovered ? hoverTint : idleTint;

        public void Show(Sprite sprite, string mapName, bool visible, bool animate)
        {
            gameObject.SetActive(visible);
            if (!visible)
                return;

            if (preview != null) {
                preview.sprite = sprite;
                preview.enabled = sprite != null;
                // CrossFadeColor tints the CanvasRenderer, which multiplies with Graphic.color, so keep that white.
                preview.color = Color.white;
                preview.CrossFadeColor(RestTint, 0f, true, false);
            }
            if (label != null)
                label.text = mapName;

            Group.DOKill();
            if (animate) {
                Group.alpha = 0f;
                FadeTo(RestAlpha);
            } else {
                Group.alpha = RestAlpha;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                Clicked?.Invoke(direction);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            m_Hovered = true;
            FadeTo(hoverAlpha);
            Tint(hoverTint);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            m_Hovered = false;
            FadeTo(idleAlpha);
            Tint(idleTint);
        }

        private void Tint(Color color)
        {
            if (preview != null)
                preview.CrossFadeColor(color, fadeDuration, true, false);
        }

        private void FadeTo(float alpha)
        {
            Group.DOKill();
            Group.DOFade(alpha, fadeDuration).SetUpdate(true).SetLink(gameObject);
        }

        private void OnDisable()
        {
            m_Hovered = false;
            if (preview != null)
                preview.CrossFadeColor(idleTint, 0f, true, false);
            Group.DOKill();
        }
    }
}
