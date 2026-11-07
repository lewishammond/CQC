using CQC.Game.Settings;
using System.Collections.Generic;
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
    /// The full-screen results layer: a dim tinted to the mode, letterbox bars, a title plate that hugs its text, the
    /// winner banner, and the result rows. Built in code so it needs no prefab; every look
    /// comes from <see cref="MatchResultsJuice"/>. <see cref="MatchResultsScreen"/> decides when each part plays.
    /// </summary>
    public sealed class MatchResultsOverlay : MonoBehaviour
    {
        private const int SortingOrder = 520;
        private const float ReferenceWidth = 1920f;
        private const float ReferenceHeight = 1080f;
        private const float Margin = 24f;
        private const float IconGap = 28f;
        private const float SubtitleGap = 14f;
        private const float BannerGap = 22f;
        private const int MaxRows = 8;
        private const int MaxCards = 4;
        private const int MaxChampions = 4;

        private readonly List<ResultRow> m_Rows = new();
        private readonly List<AwardCard> m_Cards = new();
        private readonly List<ChampionShowcase> m_Champions = new();
        private readonly List<Image> m_Waves = new();
        private MatchResultsJuice m_Juice;
        private RectTransform m_Root;
        private Image m_Dim;
        private RectTransform m_LetterboxTop;
        private RectTransform m_LetterboxBottom;
        private TextMeshProUGUI m_SkipPrompt;
        private CanvasGroup m_SkipPromptGroup;
        private RectTransform m_Content;
        private Color m_Theme = Superficial35Palette.Primary;

        private RectTransform m_Title;
        private CanvasGroup m_TitleGroup;
        private Image m_TitleShadow;
        private Image m_TitlePlate;
        private TextMeshProUGUI m_TitleText;
        private Image m_Icon;
        private TextMeshProUGUI m_Subtitle;
        private CanvasGroup m_SubtitleGroup;

        private RectTransform m_Banner;
        private Image m_BannerPlate;
        private Image m_BannerFrame;
        private Image m_BannerEdgeLeft;
        private Image m_BannerEdgeRight;
        private TextMeshProUGUI m_BannerText;
        private Vector2 m_BannerSize;
        private Vector2 m_BannerBox;
        private bool m_BannerOpen;
        private Image m_Flash;
        private ConfettiLayer m_Confetti;
        private TextMeshProUGUI m_Rivalry;
        private CanvasGroup m_RivalryGroup;
        private NextMatchCard m_NextMatch;
        private LaterMatchStrip m_Later;
        private int m_RowCount;

        private float m_ScreenWidth;
        private float m_BannerY;
        private float m_RowsTop;
        private float m_RowsBottom;
        private Vector2 m_RowSize;
        private float m_UnitWidth;

        public object TweenId => this;
        /// <summary>The mode's colour, for anything the mode rather than a pilot owns.</summary>
        public Color Theme => m_Theme;
        public RectTransform Root => m_Root;
        public int RowCapacity => MaxRows;
        public int CardCapacity => MaxCards;

        public void Build(MatchResultsJuice juice)
        {
            m_Juice = juice;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.matchWidthOrHeight = 1f;
            m_Root = (RectTransform)transform;
            // The canvas scales with height, so the screen is this wide in reference pixels.
            m_ScreenWidth = ReferenceHeight * Screen.width / Mathf.Max(1f, Screen.height);

            m_Dim = UiBuild.Image("Dim", m_Root, Superficial35Palette.Background, 0f);
            UiBuild.Stretch(m_Dim.rectTransform);
            m_LetterboxTop = CreateBar("Letterbox Top", top: true);
            m_LetterboxBottom = CreateBar("Letterbox Bottom", top: false);
            // In front of the letterbox so it fills the whole screen, behind every plate so it never covers text.
            var confetti = new GameObject("Confetti", typeof(RectTransform));
            confetti.transform.SetParent(m_Root, false);
            m_Confetti = confetti.AddComponent<ConfettiLayer>();
            m_Confetti.Build(juice, m_ScreenWidth);
            m_Content = UiBuild.Rect("Content", m_Root, Vector2.zero);

            BuildLayout();
            BuildTitle();
            BuildBanner();
            for (int i = 0; i < MaxRows; i++)
                m_Rows.Add(new ResultRow(m_Content, juice, TweenId, i));
            for (int i = 0; i < MaxCards; i++)
                m_Cards.Add(new AwardCard(m_Content, juice, TweenId, i));
            for (int i = 0; i < MaxChampions; i++)
                m_Champions.Add(new ChampionShowcase(m_Content, juice, TweenId, i));
            m_NextMatch = new NextMatchCard(m_Content, juice, TweenId);
            m_Later = new LaterMatchStrip(m_Content, juice, TweenId);

            m_Rivalry = UiBuild.Text("Rivalry", m_Content, juice.bodyFont, juice.rivalryTextSize, Superficial35Palette.Text,
                m_ScreenWidth, TextAlignmentOptions.CenterGeoAligned);
            m_Rivalry.richText = true;
            m_Rivalry.fontStyle = FontStyles.UpperCase;
            m_RivalryGroup = m_Rivalry.gameObject.AddComponent<CanvasGroup>();
            m_RivalryGroup.alpha = 0f;

            m_Flash = UiBuild.Image("Flash", m_Root, Superficial35Palette.Primary, 0f);
            UiBuild.Stretch(m_Flash.rectTransform);
        }

        // Top to bottom between the letterbox bars: title plate, subtitle, banner slot, rows.
        private void BuildLayout()
        {
            var j = m_Juice;
            float top = ReferenceHeight * 0.5f - ReferenceHeight * j.letterboxHeight - Margin;
            float titleHeight = TitleHeight;
            float subtitleY = top - titleHeight - SubtitleGap - j.subtitleSize * 0.5f;
            m_BannerY = subtitleY - j.subtitleSize * 0.5f - BannerGap - j.bannerHeight * 0.5f;
            m_RowsTop = m_BannerY - j.bannerHeight * 0.5f - BannerGap * 1.5f;
            m_RowsBottom = -ReferenceHeight * 0.5f + ReferenceHeight * j.letterboxHeight + Margin;
        }

        private float TitleHeight => m_Juice.titleSize * 1.15f + m_Juice.titlePadding.y * 2f;

        // ---- Theme ---------------------------------------------------------------------------------------------------

        /// <summary>Colours the mode-owned parts: title plate and dim tint.</summary>
        public void SetTheme(Color theme)
        {
            m_Theme = theme;
            var dim = m_Juice.tintDim ? MatchIntroOverlay.DeepShade(theme, m_Juice.dimTintDepth) : Superficial35Palette.Background;
            m_Dim.color = UiBuild.WithAlpha(dim, m_Dim.color.a);
            m_TitlePlate.color = theme;
        }

        // ---- Backdrop ------------------------------------------------------------------------------------------------

        public Tween ShowBackdrop()
        {
            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
            seq.Insert(0f, m_Dim.DOFade(m_Juice.dimAlpha, m_Juice.partIn * 1.5f).SetEase(Ease.OutCubic));
            seq.Insert(0f, Letterbox(true));
            return seq;
        }

        /// <summary>Everything leaves together: rows, banner, title, dim and bars. Returns its length.</summary>
        public float Close()
        {
            var j = m_Juice;
            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
            float rows = ExitRows(seq, 0f);
            seq.Insert(0f, HideBanner());
            seq.Insert(rows * 0.5f, m_TitleGroup.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
            seq.Insert(rows * 0.5f, m_SubtitleGroup.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
            seq.Insert(rows, m_Dim.DOFade(0f, j.partIn).SetEase(Ease.InCubic));
            m_Confetti.FadeOut(rows + j.partIn);
            ShowSkipPrompt(false);
            seq.Insert(rows, Letterbox(false));
            return rows + j.partIn;
        }

        // ---- Title ---------------------------------------------------------------------------------------------------

        private void BuildTitle()
        {
            var j = m_Juice;
            float top = ReferenceHeight * 0.5f - ReferenceHeight * j.letterboxHeight - Margin;
            m_Title = UiBuild.Rect("Title", m_Content, new Vector2(400f, TitleHeight));
            m_Title.anchoredPosition = new Vector2(0f, top - TitleHeight * 0.5f);
            m_TitleGroup = m_Title.gameObject.AddComponent<CanvasGroup>();
            m_TitleGroup.alpha = 0f;

            m_TitleShadow = UiBuild.Plate("Shadow", m_Title, m_Title.sizeDelta, Superficial35Palette.Black, UiBuild.ShadowAlpha, j.plateSprite);
            m_TitleShadow.rectTransform.anchoredPosition = new Vector2(0f, -UiBuild.ShadowDrop);
            m_TitlePlate = UiBuild.Plate("Plate", m_Title, m_Title.sizeDelta, Superficial35Palette.Primary, 1f, j.plateSprite);
            m_TitleText = UiBuild.Text("Title Text", m_Title, j.headingFont, j.titleSize, Superficial35Palette.Black,
                m_ScreenWidth, TextAlignmentOptions.CenterGeoAligned);
            m_Icon = UiBuild.Image("Mode Icon", m_Title, Superficial35Palette.White, 1f);
            m_Icon.preserveAspect = true;
            m_Icon.rectTransform.sizeDelta = Vector2.one * j.iconSize;

            m_Subtitle = UiBuild.Text("Subtitle", m_Content, j.bodyFont, j.subtitleSize, Superficial35Palette.Text,
                m_ScreenWidth, TextAlignmentOptions.CenterGeoAligned);
            m_Subtitle.rectTransform.anchoredPosition =
                new Vector2(0f, top - TitleHeight - SubtitleGap - j.subtitleSize * 0.5f);
            m_SubtitleGroup = m_Subtitle.gameObject.AddComponent<CanvasGroup>();
            m_SubtitleGroup.alpha = 0f;
        }

        /// <summary>
        /// The title plate fades and slides in, hugging its text as the letters roll in; the mode icon spins down
        /// beside it. A beat later the subtitle arrives on its own. Returns the clock offset the subtitle lands at.
        /// </summary>
        public float PlayTitle(string title, Sprite icon, string subtitle)
        {
            var j = m_Juice;
            title = (title ?? string.Empty).ToUpperForLocale();
            var roll = new TextRoll(title);
            m_Icon.sprite = icon;
            m_Icon.enabled = icon != null;
            float plateWidth = PlateWidth(title);
            SetPlateWidth(plateWidth);
            m_TitleText.text = string.Empty;

            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
            float home = m_Title.anchoredPosition.y;
            m_Title.anchoredPosition = new Vector2(0f, home - j.partSlide);
            seq.Insert(0f, m_Title.DOAnchorPosY(home, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(0f, m_TitleGroup.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(j.partStagger, DOTween.To(() => 0f, t => m_TitleText.text = roll.Evaluate(t), 1f, j.titleRoll)
                .SetEase(Ease.Linear));
            if (j.spinModeIcon && icon != null)
            {
                var iconRect = m_Icon.rectTransform;
                // One full turn that settles square, so the pixel art ends on its grid.
                iconRect.localEulerAngles = Vector3.zero;
                iconRect.localScale = Vector3.one * 1.5f;
                seq.Insert(j.partStagger, iconRect.DOLocalRotate(new Vector3(0f, 0f, -360f), j.partIn * 1.6f,
                    RotateMode.FastBeyond360).SetEase(Ease.OutCubic));
                seq.Insert(j.partStagger, iconRect.DOScale(1f, j.partIn * 1.6f).SetEase(Ease.OutCubic));
            }

            float subtitleAt = MatchIntroTiming.OnGrid(j.titleRoll + j.partStagger, j.beat);
            seq.Insert(subtitleAt, SubtitleIn(subtitle));
            return subtitleAt;
        }

        /// <summary>
        /// Hands the screen to a new context (e.g. the playlist after the mode): the title re-rolls to
        /// <paramref name="title"/> with its plate stretching to hug it, the icon spins in, the plate and dim shift to
        /// <paramref name="theme"/>, and the subtitle swaps.
        /// </summary>
        public float Retitle(string title, string subtitle, Sprite icon, Color theme)
        {
            var j = m_Juice;
            title = (title ?? string.Empty).ToUpperForLocale();
            var roll = new TextRoll(title);
            float from = m_TitlePlate.rectTransform.sizeDelta.x;
            m_Icon.sprite = icon;
            m_Icon.enabled = icon != null;
            float to = PlateWidth(title);
            m_Theme = theme;
            var dim = j.tintDim ? MatchIntroOverlay.DeepShade(theme, j.dimTintDepth) : Superficial35Palette.Background;

            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
            seq.Insert(0f, DOTween.To(() => from, SetPlateWidth, to, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(0f, m_TitlePlate.DOColor(theme, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(0f, m_Dim.DOColor(UiBuild.WithAlpha(dim, m_Dim.color.a), j.partIn * 2f).SetEase(Ease.OutCubic));
            if (j.spinModeIcon && icon != null)
            {
                var iconRect = m_Icon.rectTransform;
                iconRect.localEulerAngles = Vector3.zero;
                iconRect.localScale = Vector3.one * 1.5f;
                seq.Insert(0f, iconRect.DOLocalRotate(new Vector3(0f, 0f, -360f), j.partIn * 1.6f, RotateMode.FastBeyond360)
                    .SetEase(Ease.OutCubic));
                seq.Insert(0f, iconRect.DOScale(1f, j.partIn * 1.6f).SetEase(Ease.OutCubic));
            }
            seq.Insert(0f, DOTween.To(() => 0f, t => m_TitleText.text = roll.Evaluate(t), 1f, j.titleRoll).SetEase(Ease.Linear));
            seq.Insert(0f, m_SubtitleGroup.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
            float subtitleAt = MatchIntroTiming.OnGrid(j.partOut + j.partStagger, j.beat);
            seq.Insert(subtitleAt, SubtitleIn(subtitle));
            return subtitleAt + j.partIn;
        }

        /// <summary>The subtitle swaps to <paramref name="subtitle"/>: the old line drops away and the new one rises.</summary>
        public float SetSubtitle(string subtitle)
        {
            var j = m_Juice;
            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
            seq.Insert(0f, m_SubtitleGroup.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
            seq.Insert(j.partOut, SubtitleIn(subtitle));
            return j.partOut + j.partIn;
        }

        private Tween SubtitleIn(string subtitle)
        {
            var j = m_Juice;
            var rt = m_Subtitle.rectTransform;
            float home = m_Title.anchoredPosition.y - TitleHeight * 0.5f - SubtitleGap - j.subtitleSize * 0.5f;
            var seq = DOTween.Sequence();
            seq.AppendCallback(() =>
            {
                m_Subtitle.text = (subtitle ?? string.Empty).ToUpperForLocale();
                rt.anchoredPosition = new Vector2(0f, home - j.partSlide);
            });
            seq.Append(rt.DOAnchorPosY(home, j.partIn).SetEase(Ease.OutCubic));
            seq.Join(m_SubtitleGroup.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            return seq;
        }

        private float PlateWidth(string title) => m_TitleText.GetPreferredValues(title).x + m_Juice.titlePadding.x * 2f;

        // Icon and plate sit together as one centred group.
        private void SetPlateWidth(float width)
        {
            var size = new Vector2(width, TitleHeight);
            m_TitleShadow.rectTransform.sizeDelta = size;
            m_TitlePlate.rectTransform.sizeDelta = size;
            float iconWidth = m_Icon.enabled ? m_Juice.iconSize + IconGap : 0f;
            float left = -(iconWidth + width) * 0.5f;
            m_Icon.rectTransform.anchoredPosition = new Vector2(left + m_Juice.iconSize * 0.5f, 0f);
            float plateX = left + iconWidth + width * 0.5f;
            m_TitleShadow.rectTransform.anchoredPosition = new Vector2(plateX, -UiBuild.ShadowDrop);
            m_TitlePlate.rectTransform.anchoredPosition = new Vector2(plateX, 0f);
            m_TitleText.rectTransform.anchoredPosition = new Vector2(plateX, 0f);
        }

        // ---- Rows ----------------------------------------------------------------------------------------------------

        /// <summary>Sizes <paramref name="count"/> rows to fit the space under the banner. <paramref name="units"/> sizes the unit column.</summary>
        public void LayOutRows(int count, string units)
        {
            var j = m_Juice;
            count = Mathf.Clamp(count, 1, MaxRows);
            m_RowCount = count;
            float available = m_RowsTop - m_RowsBottom;
            float height = Mathf.Clamp((available - (count - 1) * j.rowGap) / count, j.minRowHeight, j.maxRowHeight);
            m_RowSize = new Vector2(m_ScreenWidth * j.rowWidth, height);

            m_UnitWidth = Mathf.Ceil(MeasureUnit(units));
            foreach (var row in m_Rows)
            {
                row.Layout(m_RowSize, m_UnitWidth);
                row.Hide();
            }

            // Short tables leave room below; drop the whole composition so it sits centred between the bars.
            float block = count * height + (count - 1) * j.rowGap;
            float spare = Mathf.Max(0f, available - block);
            m_Content.DOAnchorPosY(-spare * 0.5f, j.partIn).SetEase(Ease.OutCubic).SetId(TweenId).SetUpdate(true);
        }

        private float MeasureUnit(string units)
        {
            var text = UiBuild.Text("Measure", m_Content, m_Juice.bodyFont, m_Juice.unitSize, Color.clear, 1f,
                TextAlignmentOptions.MidlineRight);
            float width = text.GetPreferredValues(units ?? string.Empty).x;
            Destroy(text.gameObject);
            return width;
        }

        internal ResultRow Row(int index) => m_Rows[index];

        /// <summary>The resting height of slot <paramref name="index"/>, top first, under the banner.</summary>
        public float SlotY(int index)
        {
            float step = m_RowSize.y + m_Juice.rowGap;
            return m_RowsTop - m_RowSize.y * 0.5f - index * step;
        }

        // ---- Award cards ---------------------------------------------------------------------------------------------

        /// <summary>Places <paramref name="count"/> cards side by side, centred in the space under the subtitle.</summary>
        public void LayOutCards(int count)
        {
            var j = m_Juice;
            count = Mathf.Clamp(count, 1, MaxCards);
            float width = count * j.cardSize.x + (count - 1) * j.cardGap;
            float y = (m_BannerY + j.bannerHeight * 0.5f + m_RowsBottom) * 0.5f;
            m_Content.DOAnchorPosY(0f, j.partIn).SetEase(Ease.OutCubic).SetId(TweenId).SetUpdate(true);
            for (int i = 0; i < m_Cards.Count; i++)
            {
                m_Cards[i].Hide();
                m_Cards[i].SetHome(new Vector2(-width * 0.5f + j.cardSize.x * 0.5f + i * (j.cardSize.x + j.cardGap), y));
            }
        }

        internal AwardCard Card(int index) => m_Cards[index];

        // ---- Callouts ------------------------------------------------------------------------------------------------

        /// <summary>A line under the table calling out the closest race, e.g. "ZAP is 2 pts behind POO".</summary>
        public float ShowRivalry(string richText)
        {
            var j = m_Juice;
            // Caps by font style, so the colour tags inside stay intact.
            m_Rivalry.text = richText ?? string.Empty;
            float home = SlotY(m_RowCount - 1) - m_RowSize.y * 0.5f - UiBuild.ShadowDrop - 22f - j.rivalryTextSize * 0.5f;
            var rt = m_Rivalry.rectTransform;
            rt.anchoredPosition = new Vector2(0f, home - j.partSlide);
            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
            seq.Insert(0f, rt.DOAnchorPosY(home, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(0f, m_RivalryGroup.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            return j.partIn;
        }

        // ---- Next match ----------------------------------------------------------------------------------------------

        /// <summary>
        /// The next match's card with the rest of the playlist (<paramref name="later"/>, from match
        /// <paramref name="laterNumber"/>) in a strip beneath, centred together in the space under the subtitle and
        /// scaled down to fit it. Plays the card and returns its length; <see cref="PlayLaterMatches"/> plays the strip.
        /// </summary>
        internal float PlayNextMatch(CQC.Game.MatchResults.INextMatchPreview next, IReadOnlyList<CQC.Game.MatchResults.INextMatchPreview> later, int laterNumber)
        {
            var j = m_Juice;
            m_Content.DOAnchorPosY(0f, j.partIn).SetEase(Ease.OutCubic).SetId(TweenId).SetUpdate(true);
            float top = m_BannerY + j.bannerHeight * 0.5f;
            float space = top - m_RowsBottom;
            int laterCount = m_Later.Bind(later, laterNumber, 0f);
            float nextBlock = m_NextMatch.BlockHeight;
            float total = laterCount > 0 ? nextBlock + j.laterGap * 2f + m_Later.BlockHeight : nextBlock;
            float scale = Mathf.Min(1f, space / total);
            float blockTop = (top + m_RowsBottom) * 0.5f + total * scale * 0.5f;

            m_NextMatch.Root.localScale = Vector3.one * scale;
            m_NextMatch.Bind(next.ModeName, next.MapName, next.MapPreview, next.ModeIcon, next.ThemeColor,
                new Vector2(0f, blockTop - j.nextPreviewSize.y * scale * 0.5f));
            if (laterCount > 0)
            {
                m_Later.Root.localScale = Vector3.one * scale;
                m_Later.Root.anchoredPosition = new Vector2(0f, blockTop - (nextBlock + j.laterGap * 2f) * scale);
            }
            return m_NextMatch.Play();
        }

        /// <summary>The rest of the playlist's thumbnails, each on its own beat. Returns its length (0 with none).</summary>
        internal float PlayLaterMatches() => m_Later.Play();

        // ---- Champion ------------------------------------------------------------------------------------------------

        /// <summary>
        /// The playlist's climax: each champion (several only when the win is shared) gets their showcase, the dim
        /// takes the champion's colour and the screen flashes. Returns the time the showcase settles.
        /// </summary>
        internal float PlayChampions(IReadOnlyList<CQC.Game.MatchResults.IPlaylistStanding> champions,
            IReadOnlyList<CQC.Game.MatchResults.IMatchAward> highlights)
        {
            var j = m_Juice;
            int count = Mathf.Clamp(champions.Count, 1, MaxChampions);
            var size = j.championPlateSize;
            float scale = Mathf.Min(1f, (m_ScreenWidth * 0.92f - (count - 1) * j.championGap) / (count * size.x));

            // Plate and match chips together, centred in the space under the subtitle.
            float block = size.y + UiBuild.ShadowDrop + 28f + j.championChipSize.y + m_Champions[0].HighlightHeight;
            float top = m_BannerY + j.bannerHeight * 0.5f;
            // Shrink to fit between the subtitle and the bottom bar when the block is taller than the space.
            scale = Mathf.Min(scale, (top - m_RowsBottom) / block);
            float centre = (top + m_RowsBottom) * 0.5f;
            float y = centre + (block - size.y) * 0.5f * scale;
            float step = (size.x + j.championGap) * scale;
            float left = -(count - 1) * step * 0.5f;
            m_Content.DOAnchorPosY(0f, j.partIn).SetEase(Ease.OutCubic).SetId(TweenId).SetUpdate(true);

            float length = 0f;
            for (int i = 0; i < m_Champions.Count; i++)
            {
                var showcase = m_Champions[i];
                if (i >= count)
                {
                    showcase.Hide();
                    continue;
                }
                var champion = champions[i];
                var highlight = HighlightFor(highlights, champion.Pilot.Id);
                showcase.Bind(champion.Pilot.Name.ToUpperForLocale(), champion.Pilot.Color, champion.Pilot.Ship, 0,
                    champion.Total, champion.Wins, champion.MatchPlacements, highlight?.Title, highlight?.Detail);
                showcase.Root.localScale = Vector3.one * scale;
                showcase.Root.anchoredPosition = new Vector2(left + i * step, y);
                // Ships come in from the side they sit on; a centred one comes straight up from the bottom.
                float x = left + i * step;
                showcase.EntrySide = Mathf.Abs(x) < 1f ? 0f : Mathf.Sign(x);
                length = Mathf.Max(length, showcase.Play());
            }

            // A sole champion owns the moment; a shared win stays in the playlist's colour.
            var color = count == 1 ? champions[0].Pilot.Color : m_Theme;
            var dim = j.tintDim ? MatchIntroOverlay.DeepShade(color, j.dimTintDepth) : Superficial35Palette.Background;
            m_Dim.DOColor(UiBuild.WithAlpha(dim, m_Dim.color.a), j.partIn * 2f).SetEase(Ease.OutCubic).SetId(TweenId).SetUpdate(true);
            Flash(j.flash, color);
            if (j.confetti)
            {
                m_Confetti.Burst(color, Superficial35PaletteUtility.Nearest(Color.Lerp(color, Superficial35Palette.White, 0.45f)));
                m_Confetti.SetDrizzle(true);
            }
            return length;
        }

        private static CQC.Game.MatchResults.IMatchAward HighlightFor(
            IReadOnlyList<CQC.Game.MatchResults.IMatchAward> highlights, int pilotId)
        {
            if (highlights == null)
                return null;
            foreach (var highlight in highlights)
            {
                if (highlight != null && highlight.Pilot.Id == pilotId)
                    return highlight;
            }
            return null;
        }

        /// <summary>Every visible row and award card leaves, bottom first. Returns its length.</summary>
        public float ClearRows()
        {
            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
            return ExitRows(seq, 0f);
        }

        private float ExitRows(Sequence seq, float at)
        {
            int shown = 0;
            for (int i = m_Rows.Count - 1; i >= 0; i--)
            {
                var row = m_Rows[i];
                if (!row.Root.gameObject.activeSelf)
                    continue;
                seq.Insert(at + shown * m_Juice.partStagger, row.Exit());
                shown++;
            }
            for (int i = m_Cards.Count - 1; i >= 0; i--)
            {
                var card = m_Cards[i];
                if (!card.Root.gameObject.activeSelf)
                    continue;
                seq.Insert(at + shown * m_Juice.partStagger, card.Exit());
                shown++;
            }
            foreach (var champion in m_Champions)
            {
                if (!champion.Root.gameObject.activeSelf)
                    continue;
                seq.Insert(at, champion.Exit());
                shown = Mathf.Max(shown, 1);
            }
            if (m_NextMatch.Root.gameObject.activeSelf)
            {
                seq.Insert(at, m_NextMatch.Exit());
                shown = Mathf.Max(shown, 1);
            }
            if (m_Later.IsShown)
            {
                m_Later.Exit(seq, at);
                shown = Mathf.Max(shown, 1);
            }
            if (m_RivalryGroup.alpha > 0f)
                seq.Insert(at, m_RivalryGroup.DOFade(0f, m_Juice.partOut).SetEase(Ease.InCubic));
            return shown * m_Juice.partStagger + m_Juice.partOut;
        }

        // ---- Banner --------------------------------------------------------------------------------------------------

        private void BuildBanner()
        {
            var j = m_Juice;
            m_BannerSize = new Vector2(m_ScreenWidth * j.bannerWidth, j.bannerHeight);
            m_BannerBox = new Vector2(j.bannerHeight * 2.4f, j.bannerHeight);

            for (int i = 0; i < j.shockwaves; i++)
            {
                var wave = UiBuild.Plate($"Shockwave {i}", m_Content, m_BannerSize, Superficial35Palette.Primary, 0f, j.frameSprite);
                wave.rectTransform.anchoredPosition = new Vector2(0f, m_BannerY);
                m_Waves.Add(wave);
            }

            m_Banner = UiBuild.Rect("Banner", m_Content, m_BannerSize);
            m_Banner.anchoredPosition = new Vector2(0f, m_BannerY);
            var shadow = UiBuild.Plate("Shadow", m_Banner, m_BannerSize, Superficial35Palette.Black, UiBuild.ShadowAlpha, j.plateSprite);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -UiBuild.ShadowDrop);
            m_BannerPlate = UiBuild.Plate("Plate", m_Banner, m_BannerSize, Superficial35Palette.BackgroundElevated, j.bannerFillAlpha, j.plateSprite);
            m_BannerFrame = UiBuild.Plate("Frame", m_Banner, m_BannerSize, Superficial35Palette.Primary, 1f, j.frameSprite);
            m_BannerEdgeLeft = BannerEdge("Edge Left", -1f);
            m_BannerEdgeRight = BannerEdge("Edge Right", 1f);
            // A sibling of the bar, not a child, so the burst's stretch never squashes the words.
            m_BannerText = UiBuild.Text("Banner Text", m_Content, j.headingFont, j.bannerTextSize, Superficial35Palette.White,
                m_BannerSize.x - 80f, TextAlignmentOptions.CenterGeoAligned);
            m_BannerText.rectTransform.anchoredPosition = new Vector2(0f, m_BannerY);
            m_BannerText.rectTransform.sizeDelta = new Vector2(m_BannerSize.x - 80f, j.bannerHeight - 24f);
            UiBuild.AutoSize(m_BannerText, j.bannerTextSize, 0.4f);
            m_BannerText.characterSpacing = j.bannerLetterSpacing;

            m_Banner.gameObject.SetActive(false);
            m_BannerText.gameObject.SetActive(false);
        }

        // A solid strip in the winner's colour inside each end of the banner.
        private Image BannerEdge(string objectName, float side)
        {
            float inset = 8f;
            var edge = UiBuild.Image(objectName, m_Banner, Superficial35Palette.Primary, 1f);
            edge.rectTransform.sizeDelta = new Vector2(m_Juice.strokeWeight * 2f, m_BannerSize.y - inset * 2f);
            edge.rectTransform.anchoredPosition = new Vector2(side * (m_BannerSize.x * 0.5f - inset - m_Juice.strokeWeight), 0f);
            return edge;
        }

        /// <summary>The empty banner opens vertically, framed in the context colour, ready for the drumroll.</summary>
        public float OpenBanner()
        {
            var j = m_Juice;
            SetBannerColor(m_Theme);
            m_BannerText.text = string.Empty;
            m_Banner.gameObject.SetActive(true);
            m_BannerText.gameObject.SetActive(true);
            m_BannerText.rectTransform.localScale = Vector3.one;
            m_Banner.localScale = new Vector3(1f, 0f, 1f);
            m_BannerOpen = true;
            m_Banner.DOScaleY(1f, j.partIn).SetEase(Ease.OutCubic).SetId(TweenId).SetUpdate(true);
            return j.partIn;
        }

        /// <summary>
        /// One drumroll step: <paramref name="name"/> takes the banner and its frame and edges take
        /// <paramref name="color"/>. Cycling names show dimmed; the one it <paramref name="landed"/> on shows full.
        /// </summary>
        public void DrumrollTick(string name, Color color, bool landed)
        {
            var j = m_Juice;
            DOTween.Kill(m_BannerText);
            m_BannerText.text = (name ?? string.Empty).ToUpperForLocale();
            SetBannerColor(color);
            float alpha = landed ? 1f : j.drumrollTextAlpha;
            m_BannerText.color = UiBuild.WithAlpha(Superficial35Palette.White, alpha * 0.4f);
            m_BannerText.DOFade(alpha, j.partOut).SetEase(Ease.OutCubic).SetTarget(m_BannerText).SetUpdate(true);
        }

        private void SetBannerColor(Color color)
        {
            m_BannerFrame.color = color;
            m_BannerEdgeLeft.color = color;
            m_BannerEdgeRight.color = color;
        }

        /// <summary>
        /// The banner bursts open into a wide bar framed in <paramref name="color"/> (or, already open from a drumroll,
        /// takes the colour where it is). As the climax, the words slam in,
        /// the screen flashes and shockwaves roll out; as an accent, the words settle. Returns its length.
        /// </summary>
        public float PlayBanner(string text, Color color, bool climax)
        {
            var j = m_Juice;
            DOTween.Kill(m_BannerText);
            m_BannerText.text = (text ?? string.Empty).ToUpperForLocale();
            SetBannerColor(color);
            m_Banner.localScale = m_BannerOpen ? Vector3.one : new Vector3(m_BannerBox.x / m_BannerSize.x, 1f, 1f);
            m_BannerOpen = true;
            m_Banner.gameObject.SetActive(true);
            m_BannerText.gameObject.SetActive(true);
            m_BannerText.color = UiBuild.WithAlpha(Superficial35Palette.White, 1f);
            var words = m_BannerText.rectTransform;
            words.localScale = Vector3.one * (climax ? j.slamScale : j.accentScale);

            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
            seq.Insert(0f, m_Banner.DOScale(Vector3.one, j.burst).SetEase(Ease.OutCubic));
            if (climax)
            {
                seq.Insert(0f, words.DOScale(1f, j.burst * 1.5f).SetEase(Ease.OutBack, 1.4f));
                seq.Insert(0f, Flash(j.flash, color));
                for (int i = 0; i < m_Waves.Count; i++)
                {
                    var wave = m_Waves[i];
                    float at = j.burst * 0.6f * (i + 1);
                    seq.InsertCallback(at, () =>
                    {
                        wave.rectTransform.sizeDelta = m_BannerSize;
                        wave.color = UiBuild.WithAlpha(color, 0.9f);
                    });
                    // Mostly vertical growth: the bar is already near full width.
                    var grow = new Vector2(j.shockwaveGrow * 0.35f, j.shockwaveGrow);
                    seq.Insert(at, wave.rectTransform.DOSizeDelta(m_BannerSize + grow, j.shockwaveDuration).SetEase(Ease.OutCubic));
                    seq.Insert(at, wave.DOFade(0f, j.shockwaveDuration).SetEase(Ease.InCubic));
                }
                return Mathf.Max(j.burst * 1.5f, j.burst * 0.6f * m_Waves.Count + j.shockwaveDuration);
            }

            seq.Insert(0f, words.DOScale(1f, j.partIn).SetEase(Ease.OutCubic));
            return Mathf.Max(j.burst, j.partIn);
        }

        public Tween HideBanner()
        {
            var j = m_Juice;
            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
            if (!m_Banner.gameObject.activeSelf)
                return seq;
            seq.Insert(0f, m_Banner.DOScaleY(0f, j.partOut).SetEase(Ease.InCubic));
            seq.Insert(0f, m_BannerText.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
            m_BannerOpen = false;
            seq.InsertCallback(j.partOut, () =>
            {
                m_Banner.gameObject.SetActive(false);
                m_BannerText.gameObject.SetActive(false);
            });
            return seq;
        }

        // ---- Shared motion -------------------------------------------------------------------------------------------

        public Tween Flash(float alpha, Color color)
        {
            m_Flash.color = UiBuild.WithAlpha(color, 0f);
            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
            seq.Append(m_Flash.DOFade(alpha * AccessibilitySettings.Flash, 0.03f));
            seq.Append(m_Flash.DOFade(0f, m_Juice.partIn).SetEase(Ease.OutCubic));
            return seq;
        }

        private Tween Letterbox(bool show)
        {
            var j = m_Juice;
            float height = ReferenceHeight * j.letterboxHeight;
            var ease = show ? Ease.OutCubic : Ease.InCubic;
            float duration = show ? j.partIn : j.partOut;
            var seq = DOTween.Sequence();
            seq.Insert(0f, m_LetterboxTop.DOAnchorPosY(show ? 0f : height, duration).SetEase(ease));
            seq.Insert(0f, m_LetterboxBottom.DOAnchorPosY(show ? 0f : -height, duration).SetEase(ease));
            return seq;
        }

        // ---- Skip prompt ---------------------------------------------------------------------------------------------

        /// <summary>
        /// The skip prompt's text, right-aligned in the bottom letterbox bar so it travels with it and never sits on
        /// the results. Starts hidden; the caller fills it (it holds input glyphs).
        /// </summary>
        internal TextMeshProUGUI BuildSkipPrompt()
        {
            var j = m_Juice;
            m_SkipPrompt = UiBuild.Text("Skip Prompt", m_LetterboxBottom, j.bodyFont, j.skipPromptSize, Superficial35Palette.Text,
                m_ScreenWidth * 0.5f, TextAlignmentOptions.MidlineRight);
            var rt = m_SkipPrompt.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-j.skipPromptMargin, 0f);
            m_SkipPromptGroup = m_SkipPrompt.gameObject.AddComponent<CanvasGroup>();
            m_SkipPromptGroup.alpha = 0f;
            return m_SkipPrompt;
        }

        internal void ShowSkipPrompt(bool shown)
        {
            if (m_SkipPromptGroup == null)
                return;
            var j = m_Juice;
            m_SkipPromptGroup.DOKill();
            m_SkipPromptGroup.DOFade(shown ? 1f : 0f, shown ? j.partIn : j.partOut)
                .SetEase(shown ? Ease.OutCubic : Ease.InCubic).SetId(TweenId).SetUpdate(true);
        }

        /// <summary>A small settle on the prompt, acknowledging a skip.</summary>
        internal void PulseSkipPrompt()
        {
            if (m_SkipPrompt == null)
                return;
            var rt = m_SkipPrompt.rectTransform;
            rt.DOKill(true);
            rt.localScale = Vector3.one * m_Juice.rowSettleScale;
            rt.DOScale(1f, m_Juice.partIn).SetEase(Ease.OutCubic).SetId(TweenId).SetUpdate(true);
        }

        /// <summary>
        /// Lands every running animation on its resting value at once, so a skip never leaves half-entered rows or
        /// cards for the next screen to clear.
        /// </summary>
        internal void CompleteAnimations() => DOTween.Complete(TweenId, true);

        private RectTransform CreateBar(string objectName, bool top)
        {
            float height = ReferenceHeight * m_Juice.letterboxHeight;
            var rt = UiBuild.Image(objectName, m_Root, Superficial35Palette.Background, 1f).rectTransform;
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.sizeDelta = new Vector2(0f, height);
            rt.anchoredPosition = new Vector2(0f, top ? height : -height);
            return rt;
        }

        private void OnDestroy()
        {
            DOTween.Kill(TweenId);
            if (m_BannerText != null)
                DOTween.Kill(m_BannerText);
        }
    }
}
