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
    /// One match award on a dark plate: a strip in the pilot's colour along the top, the award's title, the pilot's
    /// ship and callsign, and the stat behind it in the pilot's colour.
    /// </summary>
    internal sealed class AwardCard
    {
        private const float Inset = 8f;

        private readonly MatchResultsJuice m_Juice;
        private readonly object m_TweenId;
        private readonly CanvasGroup m_Group;
        private readonly Image m_Shadow;
        private readonly Image m_Plate;
        private readonly Image m_Frame;
        private readonly Image m_Edge;
        private readonly TextMeshProUGUI m_Title;
        private readonly Image m_Ship;
        private readonly TextMeshProUGUI m_Name;
        private readonly TextMeshProUGUI m_Detail;
        private Vector2 m_Home;
        private TextRoll m_NameRoll;

        public AwardCard(RectTransform parent, MatchResultsJuice juice, object tweenId, int index)
        {
            m_Juice = juice;
            m_TweenId = tweenId;
            var size = juice.cardSize;
            Root = UiBuild.Rect($"Award {index}", parent, size);
            m_Group = Root.gameObject.AddComponent<CanvasGroup>();
            m_Group.alpha = 0f;

            m_Shadow = UiBuild.Plate("Shadow", Root, size, Superficial35Palette.Black, UiBuild.ShadowAlpha, juice.plateSprite);
            m_Shadow.rectTransform.anchoredPosition = new Vector2(0f, -UiBuild.ShadowDrop);
            m_Plate = UiBuild.Plate("Plate", Root, size, Superficial35Palette.BackgroundElevated, juice.panelFillAlpha, juice.plateSprite);
            m_Frame = UiBuild.Plate("Frame", Root, size, Superficial35Palette.Primary, 0f, juice.frameSprite);
            m_Edge = UiBuild.Image("Edge", Root, Superficial35Palette.Primary, 1f);
            m_Edge.rectTransform.sizeDelta = new Vector2(size.x - Inset * 2f, juice.strokeWeight);
            m_Edge.rectTransform.anchoredPosition = new Vector2(0f, size.y * 0.5f - Inset - juice.strokeWeight * 0.5f);

            float width = size.x - 32f;
            float top = size.y * 0.5f - Inset - juice.strokeWeight;
            m_Title = UiBuild.Text("Title", Root, juice.bodyFont, juice.awardTitleSize, Superficial35Palette.TextMuted, width,
                TextAlignmentOptions.CenterGeoAligned);
            UiBuild.AutoSize(m_Title, juice.awardTitleSize);
            m_Title.rectTransform.anchoredPosition = new Vector2(0f, top - 14f - juice.awardTitleSize * 0.5f);

            m_Ship = UiBuild.Image("Ship", Root, Superficial35Palette.White, 1f);
            m_Ship.preserveAspect = true;
            m_Ship.rectTransform.sizeDelta = Vector2.one * juice.awardShipSize;

            m_Name = UiBuild.Text("Name", Root, juice.headingFont, juice.awardNameSize, Superficial35Palette.White, width,
                TextAlignmentOptions.CenterGeoAligned);
            UiBuild.AutoSize(m_Name, juice.awardNameSize, 0.6f);
            m_Detail = UiBuild.Text("Detail", Root, juice.headingFont, juice.awardDetailSize, Superficial35Palette.Primary, width,
                TextAlignmentOptions.CenterGeoAligned);
            UiBuild.AutoSize(m_Detail, juice.awardDetailSize);

            float bottom = -size.y * 0.5f + Inset;
            m_Detail.rectTransform.anchoredPosition = new Vector2(0f, bottom + 16f + juice.awardDetailSize * 0.6f);
            m_Name.rectTransform.anchoredPosition = new Vector2(0f, m_Detail.rectTransform.anchoredPosition.y +
                juice.awardDetailSize * 0.6f + 6f + juice.awardNameSize * 0.6f);
            float shipTop = m_Title.rectTransform.anchoredPosition.y - juice.awardTitleSize * 0.6f;
            float shipBottom = m_Name.rectTransform.anchoredPosition.y + juice.awardNameSize * 0.6f;
            m_Ship.rectTransform.anchoredPosition = new Vector2(0f, (shipTop + shipBottom) * 0.5f);
            Root.gameObject.SetActive(false);
        }

        public RectTransform Root { get; }

        /// <param name="edgeColor">The top strip: the pilot's colour, or their team's for a team MVP.</param>
        public void Bind(string title, string name, string detail, Color color, Color edgeColor, Sprite ship)
        {
            m_Title.text = (title ?? string.Empty).ToUpperForLocale();
            m_NameRoll = new TextRoll(name);
            m_Name.text = name;
            m_Detail.text = (detail ?? string.Empty).ToUpperForLocale();
            m_Detail.color = color;
            m_Edge.color = edgeColor;
            m_Frame.color = UiBuild.WithAlpha(color, 0f);
            m_Ship.sprite = ship;
            m_Ship.enabled = ship != null;
            m_Group.alpha = 0f;
            Root.localScale = Vector3.one;
            Root.gameObject.SetActive(true);
        }

        public void SetHome(Vector2 home)
        {
            m_Home = home;
            Root.anchoredPosition = home;
        }

        /// <summary>Menu entrance; the callsign rolls in, the ship settles and the frame flashes once and fades.</summary>
        public Sequence Enter()
        {
            var j = m_Juice;
            Root.anchoredPosition = m_Home - new Vector2(0f, j.partSlide);
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            seq.Insert(0f, Root.DOAnchorPos(m_Home, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(0f, m_Group.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            m_Name.text = m_NameRoll.Evaluate(0f);
            seq.Insert(j.partStagger, DOTween.To(() => 0f, t => m_Name.text = m_NameRoll.Evaluate(t), 1f, j.nameRoll)
                .SetEase(Ease.Linear));
            if (m_Ship.enabled)
            {
                var ship = m_Ship.rectTransform;
                ship.localScale = Vector3.one * j.rowSettleScale;
                seq.Insert(j.partStagger, ship.DOScale(1f, j.partIn).SetEase(Ease.OutCubic));
            }
            m_Frame.color = UiBuild.WithAlpha(Superficial35Palette.White, 1f);
            seq.Insert(j.partIn * 0.5f, m_Frame.DOFade(0f, j.partIn * 1.5f).SetEase(Ease.OutCubic));
            return seq;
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
    }
}
