using CQC.Game.Localization;
using CQC.Game.UI.MatchIntro;
using CQC.Game.UI.Palette;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.MatchResults
{
    /// <summary>
    /// The playlist's next match, the screen's last beat: the map's preview framed in the next mode's colour, with the
    /// mode's name rolling in beneath it and the map's name under that.
    /// </summary>
    internal sealed class NextMatchCard
    {
        private const float Inset = 8f;

        private readonly MatchResultsJuice m_Juice;
        private readonly object m_TweenId;
        private readonly CanvasGroup m_Group;
        private readonly RectTransform m_Frame;
        private readonly Image m_Preview;
        private readonly Image m_Border;
        private readonly Image m_EdgeLeft;
        private readonly Image m_EdgeRight;
        private readonly TextMeshProUGUI m_Mode;
        private readonly TextMeshProUGUI m_Map;
        private TextRoll m_ModeRoll;
        private Color m_Color;
        private Vector2 m_Home;

        public NextMatchCard(RectTransform parent, MatchResultsJuice juice, object tweenId)
        {
            m_Juice = juice;
            m_TweenId = tweenId;
            var size = juice.nextPreviewSize;
            Root = UiBuild.Rect("Next Match", parent, size);
            m_Group = Root.gameObject.AddComponent<CanvasGroup>();
            m_Group.alpha = 0f;

            m_Frame = UiBuild.Rect("Preview Frame", Root, size);
            var shadow = UiBuild.Plate("Shadow", m_Frame, size, Superficial35Palette.Black, UiBuild.ShadowAlpha, juice.plateSprite);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -UiBuild.ShadowDrop);
            UiBuild.Plate("Fill", m_Frame, size, Superficial35Palette.BackgroundElevated, 1f, juice.plateSprite);
            m_Preview = UiBuild.Image("Preview", m_Frame, Superficial35Palette.White, 1f);
            m_Preview.preserveAspect = true;
            m_Preview.rectTransform.sizeDelta = size - Vector2.one * Inset * 2f;
            m_Border = UiBuild.Plate("Frame", m_Frame, size, Superficial35Palette.Primary, 1f, juice.frameSprite);
            m_EdgeLeft = Edge("Edge Left", size, -1f);
            m_EdgeRight = Edge("Edge Right", size, 1f);

            float modeY = -size.y * 0.5f - UiBuild.ShadowDrop - 24f - juice.nextModeNameSize * 0.55f;
            m_Mode = UiBuild.Text("Mode", Root, juice.headingFont, juice.nextModeNameSize, Superficial35Palette.White,
                size.x * 1.4f, TextAlignmentOptions.CenterGeoAligned);
            UiBuild.AutoSize(m_Mode, juice.nextModeNameSize, 0.5f);
            m_Mode.characterSpacing = juice.bannerLetterSpacing * 0.5f;
            m_Mode.rectTransform.anchoredPosition = new Vector2(0f, modeY);
            m_Map = UiBuild.Text("Map", Root, juice.bodyFont, juice.nextMapNameSize, Superficial35Palette.Text,
                size.x * 1.4f, TextAlignmentOptions.CenterGeoAligned);
            m_Map.rectTransform.anchoredPosition =
                new Vector2(0f, modeY - juice.nextModeNameSize * 0.55f - 10f - juice.nextMapNameSize * 0.5f);
            Root.gameObject.SetActive(false);
        }

        public RectTransform Root { get; }

        /// <summary>Height from the top of the preview to the bottom of the map name, for centring.</summary>
        public float BlockHeight => m_Juice.nextPreviewSize.y + UiBuild.ShadowDrop + 24f + m_Juice.nextModeNameSize * 1.1f +
                                    10f + m_Juice.nextMapNameSize;

        /// <param name="preview">The map's preview; without one the mode's <paramref name="icon"/> fills the frame.</param>
        public void Bind(string modeName, string mapName, Sprite preview, Sprite icon, Color color, Vector2 home)
        {
            m_Color = color;
            m_ModeRoll = new TextRoll((modeName ?? string.Empty).ToUpperForLocale());
            m_Mode.text = string.Empty;
            m_Map.text = (mapName ?? string.Empty).ToUpperForLocale();
            var j = m_Juice;
            m_Preview.sprite = preview != null ? preview : icon;
            m_Preview.enabled = m_Preview.sprite != null;
            m_Preview.rectTransform.sizeDelta = preview != null
                ? j.nextPreviewSize - Vector2.one * Inset * 2f
                : Vector2.one * Mathf.Min(j.nextPreviewSize.x, j.nextPreviewSize.y) * 0.45f;
            m_Border.color = color;
            m_EdgeLeft.color = m_EdgeRight.color = color;
            m_Home = home;
            Root.anchoredPosition = home;
            m_Group.alpha = 0f;
            Root.gameObject.SetActive(true);
        }

        /// <summary>
        /// The preview opens from a thin line and its frame flashes, then the mode's name rolls in and the map's name
        /// arrives on its own beat. Returns its length.
        /// </summary>
        public float Play()
        {
            var j = m_Juice;
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            m_Group.alpha = 1f;
            m_Frame.localScale = new Vector3(1f, 0.02f, 1f);
            seq.Insert(0f, m_Frame.DOScaleY(1f, j.partIn).SetEase(Ease.OutCubic));
            m_Border.color = UiBuild.WithAlpha(Superficial35Palette.White, 1f);
            seq.Insert(j.partIn * 0.6f, m_Border.DOColor(m_Color, j.partIn).SetEase(Ease.OutCubic));
            if (m_Preview.enabled)
            {
                m_Preview.color = UiBuild.WithAlpha(Superficial35Palette.White, 0f);
                seq.Insert(j.partIn * 0.5f, m_Preview.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            }

            float modeAt = MatchIntroTiming.OnGrid(j.partIn, j.beat);
            seq.Insert(modeAt, DOTween.To(() => 0f, t => m_Mode.text = m_ModeRoll.Evaluate(t), 1f, j.titleRoll).SetEase(Ease.Linear));

            float mapAt = MatchIntroTiming.OnGrid(modeAt + j.titleRoll, j.beat);
            var map = m_Map.rectTransform;
            var home = map.anchoredPosition;
            map.anchoredPosition = home - new Vector2(0f, j.partSlide);
            m_Map.color = UiBuild.WithAlpha(m_Map.color, 0f);
            seq.Insert(mapAt, map.DOAnchorPos(home, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(mapAt, m_Map.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            return mapAt + j.partIn;
        }

        public Tween Exit()
        {
            var j = m_Juice;
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            seq.Insert(0f, Root.DOAnchorPos(m_Home - new Vector2(0f, j.partSlide), j.partOut).SetEase(Ease.InCubic));
            seq.Insert(0f, m_Group.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
            seq.OnComplete(Hide);
            return seq;
        }

        public void Hide()
        {
            m_Group.alpha = 0f;
            Root.gameObject.SetActive(false);
        }

        private Image Edge(string objectName, Vector2 size, float side)
        {
            var edge = UiBuild.Image(objectName, m_Frame, Superficial35Palette.Primary, 1f);
            edge.rectTransform.sizeDelta = new Vector2(m_Juice.strokeWeight * 2f, size.y - Inset * 2f);
            edge.rectTransform.anchoredPosition = new Vector2(side * (size.x * 0.5f - Inset - m_Juice.strokeWeight), 0f);
            return edge;
        }
    }
}
