using CQC.Game.UI.Palette;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.Koth
{
    /// <summary>
    /// A dark plate with a Black shadow 8px down, a thin colour strip on its left edge and one line of text, sized to the
    /// text (the CTF popup's look). Built in code under a parent; plays the menu entrance, a hold and the exit.
    /// </summary>
    internal sealed class KothPlate
    {
        private const float ShadowDrop = 8f;
        private const float PanelAlpha = 0.6f;

        private readonly KothHudJuice m_Juice;
        private readonly GameObject m_Owner;
        private readonly RectTransform m_Plate;
        private readonly RectTransform m_Shadow;
        private readonly Image m_Accent;
        private readonly TextMeshProUGUI m_Text;
        private readonly CanvasGroup m_Group;
        private Sequence m_Show;

        public RectTransform Root { get; }
        public bool IsShowing => Root.gameObject.activeSelf;

        public KothPlate(string name, Transform parent, KothHudJuice juice, Vector2 anchor, GameObject owner)
        {
            m_Juice = juice;
            m_Owner = owner;
            Root = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            Root.SetParent(parent, false);
            Root.anchorMin = Root.anchorMax = anchor;
            Root.pivot = anchor;
            m_Group = Root.GetComponent<CanvasGroup>();
            m_Group.blocksRaycasts = m_Group.interactable = false;

            m_Shadow = CreatePlate("Shadow", Superficial35Palette.Black, PanelAlpha).rectTransform;
            m_Plate = CreatePlate("Plate", Superficial35Palette.BackgroundElevated, PanelAlpha).rectTransform;
            m_Accent = CreatePlate("Accent", Color.white, 1f);
            m_Accent.sprite = null;
            m_Accent.type = Image.Type.Simple;
            var accent = m_Accent.rectTransform;
            accent.SetParent(m_Plate, false);
            accent.anchorMin = new Vector2(0f, 0f);
            accent.anchorMax = new Vector2(0f, 1f);
            accent.pivot = new Vector2(0f, 0.5f);
            accent.sizeDelta = new Vector2(juice.accentWidth, 0f);

            var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(Root, false);
            m_Text = go.GetComponent<TextMeshProUGUI>();
            if (juice.headingFont != null)
                m_Text.font = juice.headingFont;
            m_Text.color = Color.white;
            m_Text.alignment = TextAlignmentOptions.CenterGeoAligned;
            m_Text.textWrappingMode = TextWrappingModes.NoWrap;
            m_Text.raycastTarget = false;
            Root.gameObject.SetActive(false);
        }

        /// <summary>Sets the text (already upper-cased and colour-tagged), its size and the strip colour, and sizes the plate round it.</summary>
        public void Set(string text, float size, Color accent, Vector2 padding)
        {
            m_Text.text = text;
            m_Text.fontSize = size;
            m_Accent.color = accent;

            Vector2 preferred = m_Text.GetPreferredValues(text);
            var plateSize = new Vector2(preferred.x + padding.x * 2f + m_Juice.accentWidth, preferred.y + padding.y * 2f);
            Root.sizeDelta = plateSize;
            m_Plate.sizeDelta = plateSize;
            m_Shadow.sizeDelta = plateSize;
            m_Shadow.anchoredPosition = new Vector2(0f, -ShadowDrop);
            m_Text.rectTransform.sizeDelta = new Vector2(plateSize.x, preferred.y);
            m_Text.rectTransform.anchoredPosition = new Vector2(m_Juice.accentWidth * 0.5f, 0f);
        }

        /// <summary>
        /// Enters at <paramref name="rest"/> (fade + slide up + settle from <paramref name="settleFrom"/>), holds, exits.
        /// A negative <paramref name="hold"/> stays until <see cref="Exit"/>.
        /// </summary>
        public void Play(Vector2 rest, float settleFrom, float enterTime, float hold, float exitTime)
        {
            m_Show?.Kill();
            Root.gameObject.SetActive(true);
            m_Group.alpha = 0f;
            Vector2 slide = new(0f, m_Juice.enterSlide);
            Root.anchoredPosition = rest - slide;
            Root.localScale = Vector3.one * settleFrom;

            m_Show = DOTween.Sequence().SetUpdate(true).SetLink(m_Owner).SetId(this)
                .Join(m_Group.DOFade(1f, enterTime).SetEase(Ease.OutCubic))
                .Join(Root.DOAnchorPos(rest, enterTime).SetEase(Ease.OutCubic))
                .Join(Root.DOScale(1f, enterTime).SetEase(Ease.OutBack));
            if (hold < 0f)
                return;
            m_Show.AppendInterval(hold)
                .Append(m_Group.DOFade(0f, exitTime).SetEase(Ease.InCubic))
                .Join(Root.DOAnchorPos(rest - slide, exitTime).SetEase(Ease.InCubic))
                .OnComplete(Hide);
        }

        /// <summary>A small settle in place (≤1.15×) for a change while it is showing.</summary>
        public void Settle(float from, float time)
        {
            if (!IsShowing || m_Show is { active: true })
                return;
            Root.DOKill();
            Root.localScale = Vector3.one * from;
            Root.DOScale(1f, time).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(m_Owner);
        }

        public void Exit(float exitTime)
        {
            if (!IsShowing)
                return;
            m_Show?.Kill();
            Vector2 rest = Root.anchoredPosition;
            m_Show = DOTween.Sequence().SetUpdate(true).SetLink(m_Owner).SetId(this)
                .Join(m_Group.DOFade(0f, exitTime).SetEase(Ease.InCubic))
                .Join(Root.DOAnchorPos(rest - new Vector2(0f, m_Juice.enterSlide), exitTime).SetEase(Ease.InCubic))
                .OnComplete(Hide);
        }

        public void Hide()
        {
            m_Show?.Kill();
            Root.DOKill();
            Root.gameObject.SetActive(false);
        }

        public void Kill()
        {
            m_Show?.Kill();
            if (Root != null)
                Root.DOKill();
        }

        private Image CreatePlate(string objectName, Color color, float alpha)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(Root, false);
            var image = go.GetComponent<Image>();
            color.a = alpha;
            image.color = color;
            image.raycastTarget = false;
            image.sprite = m_Juice.plateSprite;
            image.type = m_Juice.plateSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 1f;
            return image;
        }
    }
}
