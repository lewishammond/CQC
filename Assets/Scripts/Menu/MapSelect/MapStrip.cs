using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.MapSelect
{
    /// <summary>
    /// Row of thumbnails for every entry on the map screen. Scrolls so the selected one sits as close to the
    /// middle as the ends allow, and shows a position counter.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Map Strip")]
    public sealed class MapStrip : MonoBehaviour
    {
        [SerializeField, Tooltip("Masked area the content scrolls inside.")] private RectTransform viewport;
        [SerializeField, Tooltip("Left-anchored, left-pivoted row with a HorizontalLayoutGroup.")] private RectTransform content;
        [SerializeField, Tooltip("Inactive template cloned per entry.")] private MapThumbnail template;
        [SerializeField] private TMP_Text counter;

        [Header("Scroll")]
        [SerializeField, Min(0f)] private float scrollDuration = 0.3f;
        [SerializeField] private Ease scrollEase = Ease.OutCubic;

        /// <summary>Raised with the entry index when a thumbnail is clicked.</summary>
        public event Action<int> Clicked;

        private readonly List<MapThumbnail> m_Thumbs = new();
        private int m_Count;
        private int m_Selected = -1;
        private HorizontalLayoutGroup m_Layout;

        private void Awake()
        {
            if (template != null)
                template.gameObject.SetActive(false);
            if (content != null)
                content.TryGetComponent(out m_Layout);
        }

        private void OnDisable()
        {
            if (content != null)
                content.DOKill();
        }

        /// <summary>Thumbnails are reused; extra ones are deactivated rather than destroyed.</summary>
        public void SetCount(int count)
        {
            m_Count = template != null ? Mathf.Max(0, count) : 0;
            m_Selected = -1;
            while (m_Thumbs.Count < m_Count) {
                var thumb = Instantiate(template, content != null ? content : template.transform.parent);
                thumb.name = $"Thumb {m_Thumbs.Count}";
                thumb.Clicked += OnThumbClicked;
                m_Thumbs.Add(thumb);
            }
            for (int i = 0; i < m_Thumbs.Count; i++)
                m_Thumbs[i].gameObject.SetActive(i < m_Count);
        }

        public void SetEntry(int index, Sprite preview, string text, bool isRandom, bool locked = false)
        {
            if (index >= 0 && index < m_Count)
                m_Thumbs[index].Setup(index, preview, text, isRandom, locked);
        }

        public void SetPreview(int index, Sprite preview)
        {
            if (index >= 0 && index < m_Count)
                m_Thumbs[index].SetPreview(preview);
        }

        public void SetCounter(string text)
        {
            if (counter != null)
                counter.text = text;
        }

        public void Select(int index, bool animate)
        {
            for (int i = 0; i < m_Count; i++) {
                bool selected = i == index;
                // Only tiles whose state changes animate, so the rest don't restart their fades.
                if (m_Selected < 0 || selected || i == m_Selected)
                    m_Thumbs[i].SetSelected(selected, !animate || m_Selected < 0);
            }
            m_Selected = index;
            ScrollTo(index, animate);
        }

        private void ScrollTo(int index, bool animate)
        {
            if (content == null || viewport == null || template == null)
                return;
            float spacing = m_Layout != null ? m_Layout.spacing : 0f;
            float paddingLeft = m_Layout != null ? m_Layout.padding.left : 0f;
            float paddingRight = m_Layout != null ? m_Layout.padding.right : 0f;
            float itemWidth = ((RectTransform)template.transform).rect.width;
            float x = StripLayout.CenteredOffset(index, m_Count, itemWidth, spacing, paddingLeft, paddingRight,
                viewport.rect.width);

            content.DOKill();
            var target = new Vector2(x, content.anchoredPosition.y);
            if (animate)
                content.DOAnchorPos(target, scrollDuration).SetEase(scrollEase).SetUpdate(true).SetLink(gameObject);
            else
                content.anchoredPosition = target;
        }

        private void OnThumbClicked(int index) => Clicked?.Invoke(index);
    }
}
