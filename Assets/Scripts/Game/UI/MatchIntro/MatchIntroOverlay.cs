using System.Collections.Generic;
using CQC.Game.Localization;
using CQC.Game.Menu.Transitions;
using CQC.Game.UI.Palette;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.MatchIntro
{
    /// <summary>
    /// The full-screen intro layer: the menus' scene wipe revealing the arena, a menu-style mode card, the plated
    /// countdown and GO. Built in code so the intro needs no prefab; every look comes from <see cref="MatchIntroJuice"/>.
    /// </summary>
    public sealed class MatchIntroOverlay : MonoBehaviour
    {
        private const int SortingOrder = 500;
        private const float ReferenceWidth = 1920f;
        private const float ReferenceHeight = 1080f;
        private const float IconSize = 132f;
        private const float IconGap = 36f;
        private const float RuleLength = 56f;
        private const float RuleGap = 28f;
        private const float ShadowDrop = 8f;
        private const float ShadowAlpha = 0.6f;

        private readonly List<Graphic> m_CardParts = new();
        private readonly Dictionary<Graphic, Vector2> m_Homes = new();
        private readonly Dictionary<Graphic, float> m_Alphas = new();
        private MatchIntroJuice m_Juice;
        private RectTransform m_Root;
        private Image m_Dim;
        private RectTransform m_LetterboxTop;
        private RectTransform m_LetterboxBottom;
        private RectTransform m_Content;
        private SceneWipeGraphic m_WipeCurtain;
        private SceneWipeGraphic m_WipeEdge;

        private RectTransform m_Card;
        private Image m_CardIcon;
        private TextMeshProUGUI m_Title;
        private TextMeshProUGUI m_Objective;
        private Image m_RuleLeft;
        private Image m_RuleRight;
        private BracketFrame m_CardBrackets;

        private RectTransform m_Countdown;
        private Image m_CountdownShadow;
        private Image m_CountdownPlate;
        private Image m_CountdownFrame;
        private RectTransform m_Slot;
        private TextMeshProUGUI m_Digit;
        private TextMeshProUGUI m_IncomingDigit;
        private BracketFrame m_CountdownBrackets;
        private Image m_Flash;
        private Image m_CardPlate;
        private Image m_CardFrame;
        private Color m_Theme = Superficial35Palette.Primary;
        private readonly List<Image> m_GoWaves = new();
        private RectTransform m_GoBar;
        private Image m_GoPlate;
        private Image m_GoFrame;
        private TextMeshProUGUI m_GoText;
        private Vector2 m_GoSize;

        public RectTransform Root => m_Root;
        public object TweenId => this;

        public void Build(MatchIntroJuice juice)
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

            m_Dim = CreateImage("Dim", m_Root, Superficial35Palette.Background, 0f);
            Stretch(m_Dim.rectTransform);
            m_LetterboxTop = CreateBar("Letterbox Top", top: true);
            m_LetterboxBottom = CreateBar("Letterbox Bottom", top: false);

            // Card and countdown share one movable layer so they can step out of the way of the ships.
            m_Content = CreateRect("Content", m_Root, Vector2.zero);
            BuildCard();
            BuildCountdown();
            BuildGo();

            m_WipeCurtain = CreateWipe("Reveal Curtain", SceneWipeGraphic.Layer.Curtain, juice.revealCurtainMaterial);
            m_WipeEdge = CreateWipe("Reveal Edge", SceneWipeGraphic.Layer.Edge, null);

            m_Flash = CreateImage("Flash", m_Root, Superficial35Palette.Primary, 0f);
            Stretch(m_Flash.rectTransform);
        }

        /// <summary>
        /// Places the card and countdown at whichever of a few vertical slots is furthest from every ship, so a
        /// single player's centred ship (or any ship) isn't hidden behind them. Positions are in screen pixels.
        /// </summary>
        public void AvoidScreenPoints(IReadOnlyList<Vector2> screenPoints)
        {
            float best = 0f;
            float bestDistance = float.MinValue;
            foreach (float slot in new[] { 0f, -0.3f, 0.3f })
            {
                // Distances in reference pixels from the slot's centre (the overlay scales with screen height).
                float scale = ReferenceHeight / Mathf.Max(1f, Screen.height);
                float nearest = float.MaxValue;
                foreach (var point in screenPoints)
                {
                    var offset = new Vector2((point.x - Screen.width * 0.5f) * scale,
                        (point.y - Screen.height * 0.5f) * scale - slot * ReferenceHeight);
                    nearest = Mathf.Min(nearest, offset.magnitude);
                }
                // Prefer the centre unless a ship is actually in the way.
                if (nearest > bestDistance + 120f || screenPoints.Count == 0)
                {
                    best = slot;
                    bestDistance = nearest;
                }
            }
            m_Content.anchoredPosition = new Vector2(0f, best * ReferenceHeight);
        }

        // ---- Reveal -------------------------------------------------------------------------------------------------

        /// <summary>The menus' scene wipe sweeping off the already-live arena.</summary>
        public void Reveal()
        {
            DOTween.To(() => 0f, SetWipe, 1f, m_Juice.revealWipe).SetEase(Ease.Linear).SetId(TweenId).SetUpdate(true);
        }

        private void SetWipe(float progress)
        {
            m_WipeCurtain.SetState(false, progress);
            m_WipeEdge.SetState(false, progress);
        }

        // ---- Mode card ----------------------------------------------------------------------------------------------

        private void BuildCard()
        {
            var j = m_Juice;
            // The bar spans a fixed share of the screen whatever its aspect (the canvas scales with height).
            float width = ReferenceHeight * Screen.width / Mathf.Max(1f, Screen.height) * j.cardWidth;
            var size = new Vector2(width, j.cardHeight);
            m_Card = CreateRect("Mode Card", m_Content, size);

            var shadow = CreatePlate("Shadow", m_Card, size, Superficial35Palette.Black, j.plateSprite);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -ShadowDrop);
            var plate = CreatePlate("Plate", m_Card, size, Superficial35Palette.BackgroundElevated, j.plateSprite);
            var frame = CreatePlate("Frame", m_Card, size, Superficial35Palette.Primary, j.frameSprite);
            m_CardPlate = plate;
            m_CardFrame = frame;

            m_CardIcon = CreateImage("Icon", m_Card, Superficial35Palette.White, 1f);
            m_CardIcon.preserveAspect = true;
            m_CardIcon.rectTransform.sizeDelta = Vector2.one * IconSize;
            m_Title = CreateText("Title", m_Card, j.headingFont, j.titleSize, Superficial35Palette.White, width);
            m_Title.rectTransform.pivot = new Vector2(0f, 0.5f);

            // The objective is its own subtitle line under the bar, set between two short Primary rules.
            float objectiveY = -j.cardHeight * 0.5f - ShadowDrop - j.objectiveGap - j.objectiveSize * 0.5f;
            m_Objective = CreateText("Objective", m_Content, j.bodyFont, j.objectiveSize, Superficial35Palette.Text, width);
            m_Objective.alignment = TextAlignmentOptions.CenterGeoAligned;
            m_Objective.rectTransform.anchoredPosition = new Vector2(0f, objectiveY);
            m_RuleLeft = CreateImage("Rule Left", m_Content, Superficial35Palette.Primary, 1f);
            m_RuleRight = CreateImage("Rule Right", m_Content, Superficial35Palette.Primary, 1f);
            foreach (var rule in new[] { m_RuleLeft, m_RuleRight })
                rule.rectTransform.sizeDelta = new Vector2(RuleLength, j.strokeWeight * 0.5f);

            m_CardParts.AddRange(new Graphic[] { shadow, plate, frame, m_CardIcon, m_Title });
            RegisterPart(shadow, ShadowAlpha);
            for (int i = 1; i < m_CardParts.Count; i++)
                RegisterPart(m_CardParts[i], 1f);
            RegisterPart(m_Objective, 1f);
            RegisterPart(m_RuleLeft, 1f);
            RegisterPart(m_RuleRight, 1f);
            m_CardBrackets = new BracketFrame(m_Content, "Card Brackets", size, j, TweenId);
        }

        /// <summary>
        /// Plays the mode card: the bar fades and slides in menu-style, the icon and title letters roll in centred,
        /// brackets lock around it, and a beat later the objective arrives on its own line. Returns its length;
        /// <paramref name="onLock"/> fires as the brackets lock.
        /// </summary>
        public float PlayModeCard(string modeName, string objective, Sprite icon, System.Action onLock)
        {
            var j = m_Juice;
            string titleText = (modeName ?? string.Empty).ToUpperForLocale();
            var title = new TextRoll(titleText);
            LayOutTitle(titleText, icon);
            LayOutObjective((objective ?? string.Empty).ToUpperForLocale());
            m_Title.text = string.Empty;

            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
            seq.Insert(0f, m_Dim.DOFade(j.dimAlpha, j.partIn));
            seq.Insert(0f, Letterbox(true));
            for (int i = 0; i < m_CardParts.Count; i++)
                seq.Insert(i < 3 ? 0f : (i - 2) * j.partStagger, PartIn(m_CardParts[i]));
            if (j.spinModeIcon && icon != null)
            {
                var iconRect = m_CardIcon.rectTransform;
                // One full clockwise turn that settles square, so the pixel art ends on its grid.
                iconRect.localEulerAngles = Vector3.zero;
                iconRect.localScale = Vector3.one * 1.5f;
                seq.Insert(j.partStagger, iconRect.DOLocalRotate(new Vector3(0f, 0f, -360f), j.partIn * 1.6f, RotateMode.FastBeyond360)
                    .SetEase(Ease.OutCubic));
                seq.Insert(j.partStagger, iconRect.DOScale(1f, j.partIn * 1.6f).SetEase(Ease.OutCubic));
            }
            else
            {
                m_CardIcon.rectTransform.localEulerAngles = Vector3.zero;
                m_CardIcon.rectTransform.localScale = Vector3.one;
            }
            seq.Insert(j.partStagger, DOTween.To(() => 0f, t => m_Title.text = title.Evaluate(t), 1f, j.titleRoll)
                .SetEase(Ease.Linear));

            float lockAt = j.partIn * 0.5f;
            seq.InsertCallback(lockAt, () => onLock?.Invoke());
            seq.Insert(lockAt, m_CardBrackets.Lock(m_Theme));

            // The objective is its own beat: it waits for the title to settle, then fades up with its rules.
            float objectiveAt = MatchIntroTiming.OnGrid(lockAt + j.titleRoll, j.beat) + j.objectiveDelayBeats * j.beat;
            seq.Insert(objectiveAt, PartIn(m_Objective));
            foreach (var rule in new[] { m_RuleLeft, m_RuleRight })
            {
                var rect = rule.rectTransform;
                rect.sizeDelta = new Vector2(0f, rect.sizeDelta.y);
                seq.Insert(objectiveAt + j.partStagger, PartIn(rule));
                seq.Insert(objectiveAt + j.partStagger, rect.DOSizeDelta(new Vector2(RuleLength, rect.sizeDelta.y), j.partIn * 1.4f)
                    .SetEase(Ease.OutCubic));
            }

            float outAt = MatchIntroTiming.OnGrid(objectiveAt + j.partIn + j.cardHoldBeats * j.beat, j.beat);
            seq.Insert(outAt, PartOut(m_Objective));
            seq.Insert(outAt, PartOut(m_RuleLeft));
            seq.Insert(outAt, PartOut(m_RuleRight));
            for (int i = m_CardParts.Count - 1; i >= 0; i--)
                seq.Insert(outAt + (m_CardParts.Count - 1 - i) * j.partStagger * 0.5f, PartOut(m_CardParts[i]));
            seq.Insert(outAt, m_CardBrackets.Release());
            return outAt + j.partOut + m_CardParts.Count * j.partStagger * 0.5f;
        }

        // Icon and title sit together as one group, centred in the bar.
        private void LayOutTitle(string titleText, Sprite icon)
        {
            m_CardIcon.sprite = icon;
            m_CardIcon.enabled = icon != null;
            float iconWidth = icon != null ? IconSize + IconGap : 0f;
            float titleWidth = m_Title.GetPreferredValues(titleText).x;
            float left = -(iconWidth + titleWidth) * 0.5f;
            SetHome(m_CardIcon, new Vector2(left + IconSize * 0.5f, 0f));
            SetHome(m_Title, new Vector2(left + iconWidth, 0f));
        }

        private void LayOutObjective(string objective)
        {
            m_Objective.text = objective;
            // Each rule is anchored at its inner end, next to the text, so it can grow outwards.
            float inner = m_Objective.GetPreferredValues(objective).x * 0.5f + RuleGap;
            float y = m_Homes[m_Objective].y;
            m_RuleLeft.rectTransform.pivot = new Vector2(1f, 0.5f);
            m_RuleRight.rectTransform.pivot = new Vector2(0f, 0.5f);
            SetHome(m_RuleLeft, new Vector2(-inner, y));
            SetHome(m_RuleRight, new Vector2(inner, y));
        }

        // ---- Countdown ----------------------------------------------------------------------------------------------

        private void BuildCountdown()
        {
            var j = m_Juice;
            m_Countdown = CreateRect("Countdown", m_Content, j.countdownPlateSize);
            m_CountdownShadow = CreatePlate("Shadow", m_Countdown, j.countdownPlateSize, Superficial35Palette.Black, j.plateSprite);
            m_CountdownShadow.rectTransform.anchoredPosition = new Vector2(0f, -ShadowDrop);
            m_CountdownPlate = CreatePlate("Plate", m_Countdown, j.countdownPlateSize, Superficial35Palette.BackgroundElevated, j.plateSprite);
            m_CountdownFrame = CreatePlate("Frame", m_Countdown, j.countdownPlateSize, Superficial35Palette.Primary, j.frameSprite);

            // Digits roll through a clipped slot like the join menu's letter drum.
            m_Slot = new GameObject("Slot", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            m_Slot.SetParent(m_Countdown, false);
            m_Slot.sizeDelta = j.countdownPlateSize;
            float width = j.countdownPlateSize.x - 48f;
            m_Digit = CreateText("Digit", m_Slot, j.headingFont, j.countdownSize, Superficial35Palette.White, width);
            m_IncomingDigit = CreateText("Incoming Digit", m_Slot, j.headingFont, j.countdownSize, Superficial35Palette.White, width);
            foreach (var digit in new[] { m_Digit, m_IncomingDigit })
            {
                digit.alignment = TextAlignmentOptions.CenterGeoAligned;
                // Longer words (GO!) shrink to fit the plate rather than spilling over it.
                digit.enableAutoSizing = true;
                digit.fontSizeMin = j.countdownSize * 0.3f;
                digit.fontSizeMax = j.countdownSize;
            }
            m_Digit.text = m_IncomingDigit.text = string.Empty;

            m_CountdownBrackets = new BracketFrame(m_Content, "Countdown Brackets", j.countdownPlateSize, j, TweenId);
            RegisterPart(m_CountdownShadow, ShadowAlpha);
            RegisterPart(m_CountdownPlate, 1f);
            RegisterPart(m_CountdownFrame, 1f);
        }

        /// <summary>Brings the countdown plate in and locks its brackets, ready for the first beat.</summary>
        public void ShowCountdown()
        {
            var j = m_Juice;
            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
            seq.Insert(0f, m_Dim.DOFade(j.dimAlpha * 0.6f, j.partIn));
            seq.Insert(0f, Letterbox(true));
            seq.Insert(0f, PartIn(m_CountdownShadow));
            seq.Insert(0f, PartIn(m_CountdownPlate));
            seq.Insert(0f, PartIn(m_CountdownFrame));
            seq.Insert(0f, m_CountdownBrackets.Lock(m_Theme));
        }

        /// <summary>One count: the digit rolls into the slot and the brackets pulse in the mode's colour.</summary>
        public void PlayBeat(int count)
        {
            bool last = count == 1;
            RollIn(count.ToString(), Superficial35Palette.White,
                last ? m_Juice.finalCountSettleScale : m_Juice.digitSettleScale);
            m_CountdownBrackets.Pulse(m_Theme, last ? m_Juice.finalCountKick : 1f);
        }

        /// <summary>
        /// Colours the panels for the running mode: see-through dark fills, frames and brackets in the mode's theme
        /// colour.
        /// </summary>
        public void SetTheme(Color theme)
        {
            m_Theme = theme;
            var dim = m_Juice.tintDim ? DeepShade(theme, m_Juice.dimTintDepth) : Superficial35Palette.Background;
            m_Dim.color = WithAlpha(dim, m_Dim.color.a);
            foreach (var plate in new[] { m_CardPlate, m_CountdownPlate })
                m_Alphas[plate] = m_Juice.panelFillAlpha;
            foreach (var themed in new Graphic[] { m_CardFrame, m_CountdownFrame, m_RuleLeft, m_RuleRight })
                themed.color = WithAlpha(theme, themed.color.a);
            m_GoPlate.color = WithAlpha(theme, m_GoPlate.color.a);
            m_GoFrame.color = WithAlpha(Highlight(theme), m_GoFrame.color.a);
            foreach (var wave in m_GoWaves)
                wave.color = WithAlpha(theme, 0f);
        }

        /// <summary>
        /// GO, the climax: the countdown box bursts open into a full-width bar in the mode's colour, GO slams in, the
        /// bar throws out rectangular shockwaves, the brackets fling to the corners and the arena clears. After a beat
        /// the bar collapses away. Returns its length.
        /// </summary>
        public float PlayGo(string go)
        {
            var j = m_Juice;
            DOTween.Kill(m_Slot, true);
            m_Digit.text = m_IncomingDigit.text = string.Empty;
            m_GoText.text = go;

            // The box hands over to the bar instantly; the bar starts at the box's size and bursts open.
            foreach (var part in new Graphic[] { m_CountdownShadow, m_CountdownPlate, m_CountdownFrame })
                part.color = WithAlpha(part.color, 0f);
            var start = new Vector3(j.countdownPlateSize.x / m_GoSize.x, j.countdownPlateSize.y / m_GoSize.y, 1f);
            m_GoBar.localScale = start;
            m_GoBar.gameObject.SetActive(true);
            m_GoText.gameObject.SetActive(true);
            m_GoPlate.color = WithAlpha(m_GoPlate.color, 1f);
            m_GoFrame.color = WithAlpha(m_GoFrame.color, 1f);
            m_GoText.color = WithAlpha(Superficial35Palette.White, 1f);
            m_GoText.rectTransform.localScale = Vector3.one * j.goSlamScale;

            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
            seq.Insert(0f, m_GoBar.DOScale(Vector3.one, j.goBurst).SetEase(Ease.OutCubic));
            seq.Insert(0f, m_GoText.rectTransform.DOScale(1f, j.goBurst * 1.5f).SetEase(Ease.OutBack, 1.4f));
            seq.Insert(0f, Flash(j.goFlash, m_Theme));
            seq.Insert(0f, m_CountdownBrackets.Release(j.goBracketFling));
            seq.Insert(0f, m_Dim.DOFade(0f, j.partIn));
            seq.Insert(0f, Letterbox(false));
            for (int i = 0; i < m_GoWaves.Count; i++)
            {
                var wave = m_GoWaves[i];
                float at = j.goBurst * 0.6f + i * j.goBurst * 0.6f;
                seq.InsertCallback(at, () =>
                {
                    wave.rectTransform.sizeDelta = m_GoSize;
                    wave.color = WithAlpha(m_Theme, 0.9f);
                });
                // Mostly vertical growth: the bar is already near full width.
                var grow = new Vector2(j.goShockwaveGrow * 0.35f, j.goShockwaveGrow);
                seq.Insert(at, wave.rectTransform.DOSizeDelta(m_GoSize + grow, j.goShockwaveDuration)
                    .SetEase(Ease.OutCubic));
                seq.Insert(at, wave.DOFade(0f, j.goShockwaveDuration).SetEase(Ease.InCubic));
            }

            float outAt = MatchIntroTiming.OnGrid(j.goBurst + j.goHoldBeats * j.beat, j.beat);
            seq.Insert(outAt, m_GoBar.DOScaleY(0f, j.partOut).SetEase(Ease.InCubic));
            seq.Insert(outAt, m_GoText.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
            seq.InsertCallback(outAt + j.partOut, () =>
            {
                m_GoBar.gameObject.SetActive(false);
                m_GoText.gameObject.SetActive(false);
            });
            return outAt + j.partOut;
        }

        private void BuildGo()
        {
            var j = m_Juice;
            float width = ReferenceHeight * Screen.width / Mathf.Max(1f, Screen.height) * j.goBarWidth;
            m_GoSize = new Vector2(width, j.goBarHeight);

            for (int i = 0; i < j.goShockwaves; i++)
            {
                var wave = CreatePlate($"GO Shockwave {i}", m_Content, m_GoSize, Superficial35Palette.Primary, j.frameSprite);
                wave.color = WithAlpha(wave.color, 0f);
                m_GoWaves.Add(wave);
            }

            m_GoBar = CreateRect("GO Bar", m_Content, m_GoSize);
            var shadow = CreatePlate("Shadow", m_GoBar, m_GoSize, Superficial35Palette.Black, j.plateSprite);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -ShadowDrop);
            shadow.color = WithAlpha(shadow.color, ShadowAlpha);
            m_GoPlate = CreatePlate("Plate", m_GoBar, m_GoSize, Superficial35Palette.Primary, j.plateSprite);
            m_GoFrame = CreatePlate("Frame", m_GoBar, m_GoSize, Superficial35Palette.PrimaryHighlight, j.frameSprite);
            // A sibling of the bar, not a child, so the burst's stretch never squashes the word.
            m_GoText = CreateText("GO", m_Content, j.headingFont, j.goTextSize, Superficial35Palette.White, m_GoSize.x);
            m_GoText.alignment = TextAlignmentOptions.CenterGeoAligned;
            m_GoText.characterSpacing = 8f;
            m_GoBar.gameObject.SetActive(false);
            m_GoText.gameObject.SetActive(false);
        }

        /// <summary>The darkest palette swatch sharing the theme's hue, for tinting the dim (black for greys).</summary>
        public static Color DeepShade(Color theme, float depth)
        {
            Color.RGBToHSV(theme, out float themeHue, out float themeSat, out _);
            if (themeSat < 0.1f)
                return Superficial35Palette.Background;

            float maxLuminance = Mathf.Lerp(0.6f, 0.1f, depth);
            Color best = Superficial35Palette.Background;
            float bestScore = float.MaxValue;
            foreach (var swatch in Superficial35PaletteUtility.All)
            {
                Color.RGBToHSV(swatch, out float hue, out float sat, out _);
                float luminance = 0.2126f * swatch.r + 0.7152f * swatch.g + 0.0722f * swatch.b;
                if (sat < 0.1f || luminance > maxLuminance)
                    continue;
                float hueDistance = Mathf.Abs(Mathf.DeltaAngle(hue * 360f, themeHue * 360f));
                if (hueDistance < bestScore)
                {
                    bestScore = hueDistance;
                    best = swatch;
                }
            }
            return bestScore <= 30f ? best : Superficial35Palette.Background;
        }

        // The theme's nearest lighter palette swatch, for the GO bar's rim.
        private static Color Highlight(Color theme)
            => Superficial35PaletteUtility.Nearest(Color.Lerp(theme, Superficial35Palette.White, 0.45f));

        // The incoming text rises from below while the current one leaves through the top.
        private void RollIn(string text, Color color) => RollIn(text, color, m_Juice.digitSettleScale);

        private void RollIn(string text, Color color, float settleScale)
        {
            var j = m_Juice;
            DOTween.Kill(m_Slot, true);
            (m_Digit, m_IncomingDigit) = (m_IncomingDigit, m_Digit);
            m_Digit.text = text;
            m_Digit.color = color;

            float height = m_Slot.rect.height;
            var incoming = m_Digit.rectTransform;
            var outgoing = m_IncomingDigit.rectTransform;
            incoming.anchoredPosition = new Vector2(0f, -height);
            incoming.localScale = Vector3.one * settleScale;
            outgoing.localScale = Vector3.one;
            incoming.DOScale(1f, j.digitRoll + 0.12f).SetEase(Ease.OutCubic).SetTarget(m_Slot).SetUpdate(true);
            DOTween.To(() => 0f, t =>
                {
                    incoming.anchoredPosition = new Vector2(0f, Mathf.Lerp(-height, 0f, t));
                    outgoing.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, height, t));
                }, 1f, j.digitRoll)
                .SetEase(Ease.OutCubic).SetTarget(m_Slot).SetUpdate(true);
        }

        // ---- Shared motion ------------------------------------------------------------------------------------------

        private void RegisterPart(Graphic part, float alpha)
        {
            m_Homes[part] = part.rectTransform.anchoredPosition;
            m_Alphas[part] = alpha;
            part.color = WithAlpha(part.color, 0f);
        }

        private void SetHome(Graphic part, Vector2 home)
        {
            m_Homes[part] = home;
            part.rectTransform.anchoredPosition = home;
        }

        // Menu entrance: fade in while sliding up into place.
        private Tween PartIn(Graphic part)
        {
            var j = m_Juice;
            var home = m_Homes[part];
            var rt = part.rectTransform;
            rt.anchoredPosition = home + new Vector2(0f, -j.partSlide);
            var seq = DOTween.Sequence();
            seq.Insert(0f, rt.DOAnchorPos(home, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(0f, part.DOFade(m_Alphas[part], j.partIn).SetEase(Ease.OutCubic));
            return seq;
        }

        private Tween PartOut(Graphic part)
        {
            var j = m_Juice;
            var seq = DOTween.Sequence();
            seq.Insert(0f, part.rectTransform.DOAnchorPos(m_Homes[part] + new Vector2(0f, -j.partSlide), j.partOut)
                .SetEase(Ease.InCubic));
            seq.Insert(0f, part.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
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

        private Tween Flash(float alpha, Color color)
        {
            m_Flash.color = WithAlpha(color, 0f);
            var seq = DOTween.Sequence();
            seq.Append(m_Flash.DOFade(alpha, 0.03f));
            seq.Append(m_Flash.DOFade(0f, m_Juice.partIn).SetEase(Ease.OutCubic));
            return seq;
        }

        private void OnDestroy()
        {
            DOTween.Kill(TweenId);
            if (m_Slot != null)
                DOTween.Kill(m_Slot);
        }

        // ---- Construction -------------------------------------------------------------------------------------------

        private SceneWipeGraphic CreateWipe(string objectName, SceneWipeGraphic.Layer layer, Material material)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(SceneWipeGraphic));
            go.transform.SetParent(m_Root, false);
            var wipe = go.GetComponent<SceneWipeGraphic>();
            wipe.DrawLayer = layer;
            wipe.raycastTarget = false;
            if (material != null)
                wipe.material = material;
            Stretch(wipe.rectTransform);
            wipe.SetState(true, 1f);
            return wipe;
        }

        private RectTransform CreateBar(string objectName, bool top)
        {
            float height = ReferenceHeight * m_Juice.letterboxHeight;
            var rt = CreateImage(objectName, m_Root, Superficial35Palette.Background, 1f).rectTransform;
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.sizeDelta = new Vector2(0f, height);
            rt.anchoredPosition = new Vector2(0f, top ? height : -height);
            return rt;
        }

        private static RectTransform CreateRect(string objectName, Transform parent, Vector2 size)
        {
            var rt = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            return rt;
        }

        private static Image CreatePlate(string objectName, Transform parent, Vector2 size, Color color, Sprite sprite)
        {
            var image = CreateImage(objectName, parent, color, 1f);
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            // Native pixel size, so outlines match the menus' 4px frames.
            image.pixelsPerUnitMultiplier = 1f;
            image.rectTransform.sizeDelta = size;
            return image;
        }

        private static Image CreateImage(string objectName, Transform parent, Color color, float alpha)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = WithAlpha(color, alpha);
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI CreateText(string objectName, Transform parent, TMP_FontAsset font, float size,
            Color color, float width)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (font != null)
                text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            text.rectTransform.sizeDelta = new Vector2(width, size * 1.3f);
            return text;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
