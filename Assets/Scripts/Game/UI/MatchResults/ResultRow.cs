using System.Collections.Generic;
using CQC.Game.UI.MatchIntro;
using CQC.Game.UI.Palette;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.MatchResults
{
    /// <summary>
    /// One results line on a dark plate: a thin edge strip and the place in the pilot's (or team's) colour, the pilot's
    /// ship, the callsign, the score counting up through a clipped slot, and a slim score bar along the bottom. Only
    /// highlighted rows (winners) show a frame. Standings rows also show a +points chip on the right and, once rows
    /// have moved, a chevron with the places gained or lost on the left.
    /// </summary>
    internal sealed class ResultRow
    {
        private const float Inset = 8f;
        private const float NameGap = 28f;
        private const float EdgePad = 28f;
        private const float UnitGap = 14f;
        private const float ShipGap = 18f;
        private const float OutsideGap = 20f;
        private const float PipLead = 18f;
        private const float BotIconGap = 14f;
        private const int MaxPips = 12;

        private readonly MatchResultsJuice m_Juice;
        private readonly object m_TweenId;
        private readonly CanvasGroup m_Group;
        private readonly RectTransform m_Body;
        private readonly Image m_Shadow;
        private readonly Image m_Plate;
        private readonly Image m_BarTrack;
        private readonly Image m_Bar;
        private readonly Image m_Frame;
        private readonly Image m_Accent;
        private readonly RectTransform m_Badge;
        private readonly RectTransform m_PlaceSlot;
        private readonly TextMeshProUGUI m_Place;
        private readonly Image m_Ship;
        private readonly TextMeshProUGUI m_Name;
        private readonly TextMeshProUGUI m_Members;
        private readonly RectTransform m_ValueSlot;
        private readonly TextMeshProUGUI m_Value;
        private readonly TextMeshProUGUI m_Unit;
        private readonly CanvasGroup m_Chip;
        private readonly Image m_ChipFrame;
        private readonly TextMeshProUGUI m_ChipText;
        private readonly CanvasGroup m_Change;
        private readonly RectTransform m_Chevron;
        private readonly Image m_ChevronLeft;
        private readonly Image m_ChevronRight;
        private readonly TextMeshProUGUI m_ChangeText;
        private readonly List<Image> m_Pips = new();
        private readonly CanvasGroup m_Tag;
        private readonly Image m_TagFrame;
        private readonly TextMeshProUGUI m_TagText;
        private readonly Image m_BotIcon;
        private float m_NameEnd;
        private int m_PipCount;
        private float m_PipsEnd;
        private float m_FrameAlpha;

        private Vector2 m_Size;
        private float m_BarMax;
        private float m_NameLeft;
        private float m_NameLeftNoShip;
        private float m_Home;
        private TextRoll m_NameRoll;
        private CountRoll m_ValueRoll;
        private float m_BarFrom;
        private float m_BarTo;
        private Color m_Color;

        public ResultRow(RectTransform parent, MatchResultsJuice juice, object tweenId, int index)
        {
            m_Juice = juice;
            m_TweenId = tweenId;
            Root = UiBuild.Rect($"Row {index}", parent, Vector2.one);
            m_Group = Root.gameObject.AddComponent<CanvasGroup>();
            m_Group.alpha = 0f;
            m_Group.blocksRaycasts = false;
            m_Group.interactable = false;

            // The body scales for settles and slams; the root only ever moves, so the two never fight.
            m_Body = UiBuild.Rect("Body", Root, Vector2.one);
            m_Shadow = UiBuild.Plate("Shadow", m_Body, Vector2.one, Superficial35Palette.Black, UiBuild.ShadowAlpha, juice.plateSprite);
            m_Shadow.rectTransform.anchoredPosition = new Vector2(0f, -UiBuild.ShadowDrop);
            m_Plate = UiBuild.Plate("Plate", m_Body, Vector2.one, Superficial35Palette.BackgroundElevated, juice.panelFillAlpha, juice.plateSprite);
            m_BarTrack = UiBuild.Image("Score Track", m_Body, Superficial35Palette.SurfaceMuted, juice.barTrackAlpha);
            m_BarTrack.rectTransform.pivot = new Vector2(0f, 0.5f);
            m_Bar = UiBuild.Image("Score Bar", m_Body, Superficial35Palette.Primary, 1f);
            m_Bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            m_Frame = UiBuild.Plate("Frame", m_Body, Vector2.one, Superficial35Palette.Primary, 0f, juice.frameSprite);
            m_Accent = UiBuild.Image("Edge", m_Body, Superficial35Palette.Primary, 1f);

            m_Badge = UiBuild.Rect("Place", m_Body, Vector2.one);
            // Places roll through a clipped slot like the countdown digits.
            m_PlaceSlot = new GameObject("Place Slot", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            m_PlaceSlot.SetParent(m_Badge, false);
            m_Place = UiBuild.Text("Place", m_PlaceSlot, juice.headingFont, juice.placeSize, Superficial35Palette.Primary, 1f,
                TextAlignmentOptions.CenterGeoAligned);
            UiBuild.AutoSize(m_Place, juice.placeSize);

            m_Ship = UiBuild.Image("Ship", m_Body, Superficial35Palette.White, 1f);
            m_Ship.preserveAspect = true;

            m_Name = UiBuild.Text("Name", m_Body, juice.headingFont, juice.nameSize, Superficial35Palette.White, 1f,
                TextAlignmentOptions.MidlineLeft);
            m_Name.rectTransform.pivot = new Vector2(0f, 0.5f);
            UiBuild.AutoSize(m_Name, juice.nameSize, 0.6f);
            m_Members = UiBuild.Text("Members", m_Body, juice.bodyFont, juice.memberSize, Superficial35Palette.Text, 1f,
                TextAlignmentOptions.MidlineLeft);
            m_Members.rectTransform.pivot = new Vector2(0f, 0.5f);
            m_Members.richText = true;

            m_ValueSlot = new GameObject("Value Slot", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            m_ValueSlot.SetParent(m_Body, false);
            m_ValueSlot.pivot = new Vector2(1f, 0.5f);
            m_Value = UiBuild.Text("Value", m_ValueSlot, juice.headingFont, juice.valueSize, Superficial35Palette.White, 1f,
                TextAlignmentOptions.MidlineRight);
            UiBuild.AutoSize(m_Value, juice.valueSize, 0.55f);
            m_Unit = UiBuild.Text("Unit", m_Body, juice.bodyFont, juice.unitSize, Superficial35Palette.TextMuted, 1f,
                TextAlignmentOptions.MidlineRight);
            m_Unit.rectTransform.pivot = new Vector2(1f, 0.5f);

            var chip = UiBuild.Rect("Points Chip", Root, juice.chipSize);
            m_Chip = chip.gameObject.AddComponent<CanvasGroup>();
            m_Chip.alpha = 0f;
            var chipShadow = UiBuild.Plate("Shadow", chip, juice.chipSize, Superficial35Palette.Black, UiBuild.ShadowAlpha, juice.plateSprite);
            chipShadow.rectTransform.anchoredPosition = new Vector2(0f, -UiBuild.ShadowDrop);
            UiBuild.Plate("Plate", chip, juice.chipSize, Superficial35Palette.BackgroundElevated, 1f, juice.plateSprite);
            m_ChipFrame = UiBuild.Plate("Frame", chip, juice.chipSize, Superficial35Palette.Primary, 1f, juice.frameSprite);
            m_ChipText = UiBuild.Text("Points", chip, juice.headingFont, juice.chipTextSize, Superficial35Palette.White,
                juice.chipSize.x - 16f, TextAlignmentOptions.CenterGeoAligned);
            UiBuild.AutoSize(m_ChipText, juice.chipTextSize);

            // Places gained or lost: a chevron drawn from two strokes (no font glyph needed) and the count beside it.
            var change = UiBuild.Rect("Place Change", Root, new Vector2(juice.changeSize * 3f, juice.changeSize * 1.4f));
            m_Change = change.gameObject.AddComponent<CanvasGroup>();
            m_Change.alpha = 0f;
            m_Chevron = UiBuild.Rect("Chevron", change, Vector2.one * juice.changeSize);
            float arm = juice.changeSize * 0.62f;
            float stroke = Mathf.Max(3f, juice.changeSize * 0.2f);
            m_ChevronLeft = UiBuild.Image("Stroke Left", m_Chevron, Superficial35Palette.White, 1f);
            m_ChevronRight = UiBuild.Image("Stroke Right", m_Chevron, Superficial35Palette.White, 1f);
            foreach (var (strokeImage, side) in new[] { (m_ChevronLeft, -1f), (m_ChevronRight, 1f) })
            {
                var rt = strokeImage.rectTransform;
                rt.sizeDelta = new Vector2(arm, stroke);
                rt.anchoredPosition = new Vector2(side * arm * 0.33f, 0f);
                rt.localEulerAngles = new Vector3(0f, 0f, -side * 45f);
            }
            m_ChangeText = UiBuild.Text("Places", change, juice.headingFont, juice.changeSize, Superficial35Palette.White,
                juice.changeSize * 1.6f, TextAlignmentOptions.MidlineLeft);
            m_ChangeText.rectTransform.pivot = new Vector2(0f, 0.5f);

            for (int i = 0; i < MaxPips; i++)
            {
                var pip = UiBuild.Image("Win Pip", m_Body, Superficial35Palette.SurfaceMuted, 0f);
                pip.rectTransform.sizeDelta = Vector2.one * juice.pipSize;
                pip.gameObject.SetActive(false);
                m_Pips.Add(pip);
            }

            var tag = UiBuild.Rect("Leader Tag", m_Body, Vector2.one);
            tag.pivot = new Vector2(0f, 0.5f);
            m_Tag = tag.gameObject.AddComponent<CanvasGroup>();
            m_Tag.alpha = 0f;
            // The tag grows rightwards from the end of the pips; its frame and text fill it.
            m_TagFrame = UiBuild.Plate("Frame", tag, Vector2.one, Superficial35Palette.Primary, 1f, juice.frameSprite);
            UiBuild.Stretch(m_TagFrame.rectTransform);
            m_TagText = UiBuild.Text("Text", tag, juice.headingFont, juice.tagTextSize, Superficial35Palette.Primary, 1f,
                TextAlignmentOptions.CenterGeoAligned);
            UiBuild.Stretch(m_TagText.rectTransform);

            // Marks an AI pilot: a little muted robot right after the callsign, there from the row's entrance.
            m_BotIcon = UiBuild.Image("Bot Icon", m_Body, Superficial35Palette.TextMuted, 1f);
            m_BotIcon.sprite = juice.botIcon;
            m_BotIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
            if (juice.botIcon != null)
                m_BotIcon.rectTransform.sizeDelta = juice.botIcon.rect.size * juice.botIconScale;
            m_BotIcon.gameObject.SetActive(false);
            Root.gameObject.SetActive(false);
        }

        public RectTransform Root { get; }
        public Vector2 Size => m_Size;
        public float Home => m_Home;

        /// <summary>Sizes the row and its parts. <paramref name="unitWidth"/> is the widest unit label on screen.</summary>
        public void Layout(Vector2 size, float unitWidth)
        {
            var j = m_Juice;
            m_Size = size;
            float half = size.x * 0.5f;
            Root.sizeDelta = m_Body.sizeDelta = size;
            m_Shadow.rectTransform.sizeDelta = m_Plate.rectTransform.sizeDelta = m_Frame.rectTransform.sizeDelta = size;

            float accent = j.strokeWeight;
            m_Accent.rectTransform.sizeDelta = new Vector2(accent, size.y - Inset * 2f);
            m_Accent.rectTransform.anchoredPosition = new Vector2(-half + Inset + accent * 0.5f, 0f);
            var badgeSize = new Vector2(j.placeSize * 2.6f, size.y - Inset * 2f);
            m_Badge.sizeDelta = badgeSize;
            m_Badge.anchoredPosition = new Vector2(-half + Inset + accent + badgeSize.x * 0.5f, 0f);
            m_PlaceSlot.sizeDelta = badgeSize;
            m_Place.rectTransform.sizeDelta = badgeSize - new Vector2(12f, 0f);

            float shipLeft = -half + Inset + accent + badgeSize.x + NameGap * 0.5f;
            float ship = j.showShips ? size.y * j.shipSize : 0f;
            m_Ship.rectTransform.sizeDelta = Vector2.one * ship;
            m_Ship.rectTransform.anchoredPosition = new Vector2(shipLeft + ship * 0.5f, 0f);
            m_NameLeftNoShip = shipLeft;
            m_NameLeft = j.showShips ? shipLeft + ship + ShipGap : shipLeft;

            float unitRight = half - EdgePad;
            // A slim bar along the bottom edge, under the ship, callsign and score.
            float barY = -size.y * 0.5f + Inset + j.barHeight * 0.5f + 4f;
            m_BarMax = unitRight - shipLeft;
            m_BarTrack.rectTransform.anchoredPosition = m_Bar.rectTransform.anchoredPosition = new Vector2(shipLeft, barY);
            m_BarTrack.rectTransform.sizeDelta = new Vector2(m_BarMax, j.barHeight);
            m_Bar.rectTransform.sizeDelta = new Vector2(0f, j.barHeight);

            float valueRight = unitRight - unitWidth - UnitGap;
            float valueWidth = Mathf.Min(size.x * 0.3f, 380f);
            float nameWidth = Mathf.Max(80f, valueRight - valueWidth - NameGap - m_NameLeft);
            m_Name.rectTransform.sizeDelta = new Vector2(nameWidth, size.y * 0.6f);
            m_Members.rectTransform.sizeDelta = new Vector2(nameWidth, j.memberSize * 1.3f);

            m_ValueSlot.sizeDelta = new Vector2(valueWidth, size.y - Inset * 2f);
            m_ValueSlot.anchoredPosition = new Vector2(valueRight, 0f);
            m_Value.rectTransform.sizeDelta = new Vector2(valueWidth, size.y - Inset * 2f);
            m_Value.rectTransform.anchoredPosition = Vector2.zero;
            m_Value.rectTransform.pivot = new Vector2(1f, 0.5f);
            m_Value.rectTransform.anchorMin = m_Value.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            m_Unit.rectTransform.sizeDelta = new Vector2(unitWidth, j.unitSize * 1.3f);
            m_Unit.rectTransform.anchoredPosition = new Vector2(unitRight, -j.valueSize * 0.12f);

            ((RectTransform)m_Chip.transform).anchoredPosition = new Vector2(half + OutsideGap + j.chipSize.x * 0.5f, 0f);
            var changeRect = (RectTransform)m_Change.transform;
            changeRect.anchoredPosition = new Vector2(-half - OutsideGap - changeRect.sizeDelta.x * 0.5f, 0f);
            m_Chevron.anchoredPosition = new Vector2(-changeRect.sizeDelta.x * 0.5f + j.changeSize * 0.6f, 0f);
            m_ChangeText.rectTransform.anchoredPosition = new Vector2(m_Chevron.anchoredPosition.x + j.changeSize * 0.75f, 0f);
        }

        /// <summary>Fills the row in its resting state, hidden, ready for <see cref="Enter"/>.</summary>
        /// <param name="members">Rich-text team callsigns, or null for a pilot's row.</param>
        /// <param name="ship">The pilot's ship, or null to leave the callsign where the ship would be.</param>
        /// <param name="isBot">Tags the callsign as an AI pilot's.</param>
        public void Bind(string place, string name, string members, Color color, Sprite ship, string unit,
            CountRoll value, float barFrom, float barTo, bool isBot)
        {
            m_NameRoll = new TextRoll(name);
            m_ValueRoll = value;
            m_BarFrom = barFrom;
            m_BarTo = barTo;

            m_Place.text = place;
            m_Name.text = name;
            bool hasShip = m_Juice.showShips && ship != null;
            m_Ship.sprite = ship;
            m_Ship.enabled = hasShip;
            m_Ship.rectTransform.localScale = Vector3.one;
            float nameLeft = hasShip ? m_NameLeft : m_NameLeftNoShip;
            bool team = !string.IsNullOrEmpty(members);
            m_Members.gameObject.SetActive(team);
            m_Members.text = team ? members : string.Empty;
            m_Name.rectTransform.anchoredPosition = new Vector2(nameLeft, team ? m_Size.y * 0.18f : 0f);
            m_Members.rectTransform.anchoredPosition = new Vector2(nameLeft, -m_Size.y * 0.12f);
            m_NameEnd = nameLeft + Mathf.Min(m_Name.GetPreferredValues(name).x, m_Name.rectTransform.sizeDelta.x);
            bool showBot = isBot && m_BotIcon.sprite != null;
            m_BotIcon.gameObject.SetActive(showBot);
            if (showBot)
            {
                var icon = m_BotIcon.rectTransform;
                icon.anchoredPosition = new Vector2(m_NameEnd + BotIconGap, m_Name.rectTransform.anchoredPosition.y);
                m_NameEnd += BotIconGap + icon.sizeDelta.x;
            }
            m_Unit.text = unit;
            m_Value.text = value.Evaluate(0f);
            SetBar(barFrom);

            m_Color = color;
            m_Accent.color = color;
            m_Place.color = color;
            m_FrameAlpha = 0f;
            m_Frame.color = UiBuild.WithAlpha(color, 0f);
            m_ChipFrame.color = color;
            m_ChipText.color = color;
            m_Bar.color = color;
            m_Body.localScale = Vector3.one;
            m_Badge.localScale = Vector3.one;
            m_Chip.alpha = 0f;
            m_Change.alpha = 0f;
            m_Tag.alpha = 0f;
            m_PipCount = 0;
            foreach (var pip in m_Pips)
                pip.gameObject.SetActive(false);
            m_Group.alpha = 0f;
            Root.gameObject.SetActive(true);
        }

        /// <summary>
        /// One pip per match after the callsign, filled in the pilot's colour for a win. The latest match's pip stays
        /// hidden until <see cref="RevealLastPip"/>.
        /// </summary>
        public void SetPips(IReadOnlyList<int> placements)
        {
            var j = m_Juice;
            m_PipCount = j.showWinPips && placements != null ? Mathf.Min(placements.Count, MaxPips) : 0;
            float x = m_NameEnd + PipLead;
            float y = m_Name.rectTransform.anchoredPosition.y;
            for (int i = 0; i < m_Pips.Count; i++)
            {
                var pip = m_Pips[i];
                bool shown = i < m_PipCount;
                pip.gameObject.SetActive(shown);
                if (!shown)
                    continue;
                bool won = placements[i] == 1;
                pip.color = UiBuild.WithAlpha(won ? m_Color : Superficial35Palette.SurfaceMuted, i == m_PipCount - 1 ? 0f : 1f);
                pip.rectTransform.localScale = Vector3.one;
                pip.rectTransform.anchoredPosition = new Vector2(x + i * (j.pipSize + j.pipGap) + j.pipSize * 0.5f, y);
            }
            m_PipsEnd = m_PipCount > 0 ? x + m_PipCount * (j.pipSize + j.pipGap) : x - PipLead * 0.5f;
        }

        /// <summary>The latest match's pip lands: large, then settling into its slot.</summary>
        public Tween RevealLastPip()
        {
            if (m_PipCount == 0)
                return DOTween.Sequence();
            var j = m_Juice;
            var pip = m_Pips[m_PipCount - 1];
            pip.rectTransform.localScale = Vector3.one * 1.8f;
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            seq.Insert(0f, pip.DOFade(1f, j.partIn * 0.5f));
            seq.Insert(0f, pip.rectTransform.DOScale(1f, j.partIn).SetEase(Ease.OutCubic));
            return seq;
        }

        /// <summary>A small tag in the pilot's colour after the callsign and pips, e.g. MATCH POINT.</summary>
        public Tween ShowTag(string text)
        {
            var j = m_Juice;
            m_TagText.text = text;
            m_TagText.color = m_Color;
            m_TagFrame.color = m_Color;
            var size = new Vector2(m_TagText.GetPreferredValues(text).x + 28f, j.tagTextSize * 1.7f);
            var rt = (RectTransform)m_Tag.transform;
            rt.sizeDelta = size;
            rt.anchoredPosition = new Vector2(m_PipsEnd + 14f, m_Name.rectTransform.anchoredPosition.y);
            rt.localScale = Vector3.one * j.rowSettleScale;
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            seq.Insert(0f, m_Tag.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(0f, rt.DOScale(1f, j.partIn).SetEase(Ease.OutCubic));
            return seq;
        }

        /// <summary>Frames the row in its colour, for winners and leaders.</summary>
        public Tween Highlight()
        {
            m_FrameAlpha = 1f;
            m_Frame.color = UiBuild.WithAlpha(Superficial35Palette.White, 1f);
            return m_Frame.DOColor(m_Color, m_Juice.partIn).SetEase(Ease.OutCubic).SetId(m_TweenId).SetUpdate(true);
        }

        public void SetHome(float y)
        {
            m_Home = y;
            Root.anchoredPosition = new Vector2(0f, y);
        }

        /// <summary>Menu entrance: fade in while sliding up into place, the callsign rolling in.</summary>
        public Sequence Enter()
        {
            var j = m_Juice;
            Root.anchoredPosition = new Vector2(0f, m_Home - j.partSlide);
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            seq.Insert(0f, Root.DOAnchorPosY(m_Home, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(0f, m_Group.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            m_Name.text = m_NameRoll.Evaluate(0f);
            seq.Insert(0f, DOTween.To(() => 0f, t => m_Name.text = m_NameRoll.Evaluate(t), 1f, j.nameRoll).SetEase(Ease.Linear));
            if (m_Ship.enabled)
            {
                var ship = m_Ship.rectTransform;
                ship.localScale = Vector3.one * j.rowSettleScale;
                seq.Insert(j.partStagger, ship.DOScale(1f, j.partIn).SetEase(Ease.OutCubic));
            }
            return seq;
        }

        /// <summary>The score counts up while its bar grows.</summary>
        public Tween Count()
        {
            var j = m_Juice;
            return DOTween.To(() => 0f, t =>
                {
                    m_Value.text = m_ValueRoll.Evaluate(t);
                    SetBar(Mathf.Lerp(m_BarFrom, m_BarTo, t));
                }, 1f, j.countUp)
                .SetEase(Ease.OutCubic).SetId(m_TweenId).SetUpdate(true);
        }

        /// <summary>Normal tier: the place badge lands slightly large and settles.</summary>
        public Tween SettleBadge(float scale)
        {
            m_Badge.localScale = Vector3.one * scale;
            return m_Badge.DOScale(1f, m_Juice.partIn).SetEase(Ease.OutCubic).SetId(m_TweenId).SetUpdate(true);
        }

        /// <summary>The whole row slams in from <paramref name="scale"/> and locks with an overshoot.</summary>
        public Tween Slam(float scale)
        {
            m_Body.localScale = Vector3.one * scale;
            return m_Body.DOScale(1f, m_Juice.burst * 1.5f).SetEase(Ease.OutBack, 1.4f).SetId(m_TweenId).SetUpdate(true);
        }

        /// <summary>
        /// Slides to a new place. Rows that climb lift above the rest, swing out as they overtake and flash their
        /// frame; rows that drop sink back and dim while they fall.
        /// </summary>
        /// <param name="placesClimbed">Positive when moving up the table, negative when moving down.</param>
        public Tween MoveTo(float y, int placesClimbed)
        {
            var j = m_Juice;
            m_Home = y;
            float half = j.reorder * 0.5f;
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            seq.Insert(0f, Root.DOAnchorPosY(y, j.reorder).SetEase(Ease.InOutCubic));

            if (placesClimbed > 0)
            {
                Root.SetAsLastSibling();
                seq.Insert(0f, Root.DOAnchorPosX(j.climbSwing, half).SetEase(Ease.OutCubic));
                seq.Insert(half, Root.DOAnchorPosX(0f, half).SetEase(Ease.InOutCubic));
                seq.Insert(0f, m_Body.DOScale(j.climbLift, half).SetEase(Ease.OutCubic));
                seq.Insert(half, m_Body.DOScale(1f, half).SetEase(Ease.InOutCubic));
                if (j.climbFlash)
                {
                    m_Frame.color = Superficial35Palette.White;
                    seq.Insert(half, m_Frame.DOColor(UiBuild.WithAlpha(m_Color, m_FrameAlpha), half).SetEase(Ease.OutCubic));
                }
            }
            else if (placesClimbed < 0)
            {
                Root.SetAsFirstSibling();
                float sink = -j.climbSwing * j.dropSwing;
                seq.Insert(0f, Root.DOAnchorPosX(sink, half).SetEase(Ease.OutCubic));
                seq.Insert(half, Root.DOAnchorPosX(0f, half).SetEase(Ease.InOutCubic));
                seq.Insert(0f, m_Group.DOFade(j.dropFade, half).SetEase(Ease.OutCubic));
                seq.Insert(half, m_Group.DOFade(1f, half).SetEase(Ease.InOutCubic));
            }
            return seq;
        }

        /// <summary>
        /// The places gained (chevron up, in the pilot's colour) or lost (chevron down, muted) slide in beside the row,
        /// in the direction the row moved.
        /// </summary>
        public Tween ShowPlaceChange(int placesClimbed, string count)
        {
            var j = m_Juice;
            if (placesClimbed == 0)
                return DOTween.Sequence();

            bool up = placesClimbed > 0;
            var color = up ? m_Color : Superficial35Palette.TextMuted;
            m_ChevronLeft.color = m_ChevronRight.color = color;
            m_ChangeText.color = color;
            m_ChangeText.text = count;
            m_Chevron.localEulerAngles = new Vector3(0f, 0f, up ? 0f : 180f);

            var rt = (RectTransform)m_Change.transform;
            float from = up ? -j.partSlide : j.partSlide;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, from);
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            seq.Insert(0f, rt.DOAnchorPosY(0f, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(0f, m_Change.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            return seq;
        }

        /// <summary>The place badge rolls to <paramref name="place"/>: the old one leaves upwards as the new one rises.</summary>
        public Tween RollPlace(string place)
        {
            if (m_Place.text == place)
                return DOTween.Sequence();

            float height = m_PlaceSlot.rect.height;
            var rt = m_Place.rectTransform;
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            seq.Append(rt.DOAnchorPosY(height, m_Juice.partOut).SetEase(Ease.InCubic));
            seq.AppendCallback(() =>
            {
                m_Place.text = place;
                rt.anchoredPosition = new Vector2(0f, -height);
                m_Badge.localScale = Vector3.one * m_Juice.rowSettleScale;
            });
            seq.Append(rt.DOAnchorPosY(0f, m_Juice.partIn).SetEase(Ease.OutCubic));
            seq.Join(m_Badge.DOScale(1f, m_Juice.partIn).SetEase(Ease.OutCubic));
            return seq;
        }

        /// <summary>The +points chip pops in beside the row.</summary>
        public Tween ShowChip(string text)
        {
            var j = m_Juice;
            m_ChipText.text = text;
            var rt = (RectTransform)m_Chip.transform;
            var home = rt.anchoredPosition;
            rt.anchoredPosition = home + new Vector2(-j.partSlide * 2f, 0f);
            rt.localScale = Vector3.one * j.rowSettleScale;
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            seq.Insert(0f, m_Chip.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(0f, rt.DOAnchorPos(home, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(0f, rt.DOScale(1f, j.partIn).SetEase(Ease.OutCubic));
            return seq;
        }

        public Tween Exit()
        {
            var j = m_Juice;
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            seq.Insert(0f, Root.DOAnchorPosY(m_Home - j.partSlide, j.partOut).SetEase(Ease.InCubic));
            seq.Insert(0f, m_Group.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
            seq.OnComplete(Hide);
            return seq;
        }

        public void Hide()
        {
            m_Group.alpha = 0f;
            Root.gameObject.SetActive(false);
        }

        private void SetBar(float fill)
        {
            var rt = m_Bar.rectTransform;
            rt.sizeDelta = new Vector2(m_BarMax * Mathf.Clamp01(fill), rt.sizeDelta.y);
        }
    }
}
