using CQC.Game.GameModes;
using CQC.Game.Localization;
using CQC.Game.Teams;
using CQC.Game.UI.GameModeHud;
using CQC.Game.UI.Palette;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using TeamColours = Game.Player.Team;

namespace CQC.Game.UI.Ctf
{
    /// <summary>
    /// "BLUE TEAM CAPTURED THE FLAG" once at the top of the whole screen when a capture is scored. A dark plate with a
    /// thin strip in the scoring team's colour; accent-tier entrance, hold, exit. Match-wide: goes in Capture the Flag's
    /// match HUD prefab (not the per-player one); built in code from <see cref="FlagCapturedPopupJuice"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class FlagCapturedPopup : GameModeHudElement
    {
        private const float ShadowDrop = 8f;
        private const float PanelAlpha = 0.6f;

        [SerializeField] private FlagCapturedPopupJuice juice;

        private RectTransform m_Root;
        private CanvasGroup m_Group;
        private RectTransform m_Plate;
        private RectTransform m_Shadow;
        private Image m_Accent;
        private TextMeshProUGUI m_Headline;
        private TextMeshProUGUI m_Line;
        private Sequence m_Show;
        private bool m_ShowingCapture;

        protected override void OnObserve(GameModeHudContext context) {
            // Match-wide only: one popup for everyone, never one per split view.
            gameObject.SetActive(!context.IsPerPlayer);
            if (context.IsPerPlayer)
                return;
            Build();
            Hide();
            if (context.Events != null) {
                context.Events.FlagCaptured += OnFlagCaptured;
                context.Events.FlagStatusChanged += OnFlagStatusChanged;
            }
        }

        protected override void OnStopObserving(GameModeHudContext context) {
            if (context.Events != null) {
                context.Events.FlagCaptured -= OnFlagCaptured;
                context.Events.FlagStatusChanged -= OnFlagStatusChanged;
            }
            m_Show?.Kill();
        }

        protected override void OnDestroy() {
            m_Show?.Kill();
            base.OnDestroy();
        }

        private void OnFlagCaptured(FlagCapturedEvent captured) => Show(captured);

        /// <summary>Shows the popup for <paramref name="captured"/>. Called by the match; also handy for previews.</summary>
        public void Show(FlagCapturedEvent captured) {
            Build();
            Color scorerColour = TeamColours.ColourOf(captured.ScoringTeam);
            string team = TextTables.Ui(TeamColours.NameKey(captured.ScoringTeam));
            string teamTag = $"<color=#{ColorUtility.ToHtmlStringRGB(scorerColour)}>{team}</color>";

            m_Headline.text = TextTables.Ui("CTF.FlagCaptured", teamTag).ToUpperForLocale();
            m_Headline.fontSize = juice.headlineSize;
            m_Line.text = string.Empty;
            m_Accent.color = scorerColour;
            Layout(false);
            m_ShowingCapture = true;
            Play(false, juice.settleFrom, juice.holdTime);
        }

        private void OnFlagStatusChanged(FlagStatusEvent status) => Show(status);

        /// <summary>
        /// Shows "BOT2 TOOK RED TEAM'S FLAG" (or dropped / returned) as a normal-tier beat in the same place. Never cuts
        /// off a capture that is still showing.
        /// </summary>
        public void Show(FlagStatusEvent status) {
            if (m_ShowingCapture)
                return;
            Build();
            string flag = Tag(TextTables.Ui(TeamColours.NameKey(status.FlagTeam)), TeamColours.ColourOf(status.FlagTeam));
            string pilot = null;
            if (status.ShipId >= 0 && Context?.Events != null && Context.Events.TryGetScoreable(status.ShipId, out var scorer))
                pilot = Tag(scorer.DisplayName, scorer.DisplayColor);

            string key = status.Status switch {
                FlagStatus.Taken => "CTF.FlagTaken",
                FlagStatus.Dropped => "CTF.FlagDropped",
                _ => pilot != null ? "CTF.FlagReturned" : "CTF.FlagReturnedHome",
            };
            if (pilot == null && status.Status != FlagStatus.Returned)
                pilot = TextTables.Ui("CTF.UnknownPilot");
            m_Headline.text = (pilot != null ? TextTables.Ui(key, pilot, flag) : TextTables.Ui(key, flag)).ToUpperForLocale();
            m_Headline.fontSize = juice.statusHeadlineSize;
            m_Line.text = string.Empty;
            m_Accent.color = TeamColours.ColourOf(status.FlagTeam);
            Layout(false);
            Play(false, juice.statusSettleFrom, juice.statusHoldTime);
        }

        private static string Tag(string text, Color colour) => $"<color=#{ColorUtility.ToHtmlStringRGB(colour)}>{text}</color>";

        private void Play(bool withLine, float settleFrom, float hold) {
            var j = juice;
            m_Show?.Kill();
            m_Root.gameObject.SetActive(true);
            m_Group.alpha = 0f;
            m_Line.alpha = 0f;
            Vector2 rest = new(0f, -j.topOffset);
            m_Root.anchoredPosition = rest - new Vector2(0f, j.enterSlide);
            m_Root.localScale = Vector3.one * settleFrom;

            m_Show = DOTween.Sequence().SetUpdate(true).SetLink(gameObject).SetId(this)
                .Join(m_Group.DOFade(1f, j.enterTime).SetEase(Ease.OutCubic))
                .Join(m_Root.DOAnchorPos(rest, j.enterTime).SetEase(Ease.OutCubic))
                .Join(m_Root.DOScale(1f, j.enterTime).SetEase(Ease.OutBack));
            if (withLine)
                m_Show.Insert(j.lineDelay, DOTween.To(() => m_Line.alpha, v => m_Line.alpha = v, 1f, j.enterTime).SetEase(Ease.OutCubic));
            m_Show.AppendInterval(hold)
                .Append(m_Group.DOFade(0f, j.exitTime).SetEase(Ease.InCubic))
                .Join(m_Root.DOAnchorPos(rest - new Vector2(0f, j.enterSlide), j.exitTime).SetEase(Ease.InCubic))
                .OnComplete(Hide);
        }

        private void Hide() {
            m_ShowingCapture = false;
            if (m_Root != null)
                m_Root.gameObject.SetActive(false);
        }

        private void Build() {
            if (m_Root != null)
                return;
            var j = juice;
            m_Root = new GameObject("Popup", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            m_Root.SetParent(transform, false);
            m_Root.anchorMin = m_Root.anchorMax = new Vector2(0.5f, 1f);
            m_Root.pivot = new Vector2(0.5f, 1f);
            m_Group = m_Root.GetComponent<CanvasGroup>();
            m_Group.blocksRaycasts = m_Group.interactable = false;

            m_Shadow = CreatePlate("Shadow", Superficial35Palette.Black, PanelAlpha).rectTransform;
            m_Plate = CreatePlate("Plate", Superficial35Palette.BackgroundElevated, PanelAlpha).rectTransform;
            m_Accent = CreatePlate("Accent", Color.white, 1f);
            m_Accent.sprite = null;
            m_Accent.type = Image.Type.Simple;
            var accent = m_Accent.rectTransform;
            accent.anchorMin = new Vector2(0f, 0f);
            accent.anchorMax = new Vector2(0f, 1f);
            accent.pivot = new Vector2(0f, 0.5f);
            accent.SetParent(m_Plate, false);
            accent.sizeDelta = new Vector2(j.accentWidth, 0f);

            m_Headline = CreateText("Headline", j.headingFont, j.headlineSize, Color.white);
            m_Line = CreateText("Line", j.bodyFont, j.lineSize, Superficial35PaletteUtility.Get(j.lineColour));
        }

        // Sizes the plate round the current (localised) text.
        private void Layout(bool withLine) {
            var j = juice;
            Vector2 head = m_Headline.GetPreferredValues(m_Headline.text);
            Vector2 line = withLine ? m_Line.GetPreferredValues(m_Line.text) : Vector2.zero;
            float width = Mathf.Max(head.x, line.x) + j.padding.x * 2f + j.accentWidth;
            float height = head.y + (withLine ? line.y + j.lineGap : 0f) + j.padding.y * 2f;
            var size = new Vector2(width, height);

            m_Root.sizeDelta = size;
            m_Plate.sizeDelta = size;
            m_Shadow.sizeDelta = size;
            m_Shadow.anchoredPosition = new Vector2(0f, -ShadowDrop);

            float textX = j.accentWidth * 0.5f;
            m_Headline.rectTransform.sizeDelta = new Vector2(width, head.y);
            m_Headline.rectTransform.anchoredPosition = new Vector2(textX, height * 0.5f - j.padding.y - head.y * 0.5f);
            m_Line.gameObject.SetActive(withLine);
            m_Line.rectTransform.sizeDelta = new Vector2(width, line.y);
            m_Line.rectTransform.anchoredPosition = new Vector2(textX, -height * 0.5f + j.padding.y + line.y * 0.5f);
        }

        private Image CreatePlate(string objectName, Color color, float alpha) {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(m_Root, false);
            var image = go.GetComponent<Image>();
            color.a = alpha;
            image.color = color;
            image.raycastTarget = false;
            image.sprite = juice.plateSprite;
            image.type = juice.plateSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 1f;
            return image;
        }

        private TextMeshProUGUI CreateText(string objectName, TMP_FontAsset font, float size, Color color) {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(m_Root, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (font != null)
                text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.CenterGeoAligned;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }
    }
}
