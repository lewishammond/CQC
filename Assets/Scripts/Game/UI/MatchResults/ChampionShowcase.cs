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
    /// The playlist champion in all their glory: a large dark plate framed in their colour, their ship spinning down
    /// and locking at full size, their callsign slamming in, their points and wins counting up, and a chip for their
    /// place in every match of the playlist.
    /// </summary>
    internal sealed class ChampionShowcase
    {
        private const float Inset = 8f;
        private const int MaxMatches = 12;

        private readonly MatchResultsJuice m_Juice;
        private readonly object m_TweenId;
        private readonly CanvasGroup m_Group;
        private readonly RectTransform m_Plate;
        private readonly Image m_Frame;
        private readonly Image m_EdgeLeft;
        private readonly Image m_EdgeRight;
        private readonly List<Image> m_Waves = new();
        private readonly Image m_Ship;
        private readonly List<Image> m_Trail = new();
        private readonly Vector2 m_ShipHome;
        private readonly TextMeshProUGUI m_Name;
        private readonly TextMeshProUGUI m_Points;
        private readonly TextMeshProUGUI m_PointsUnit;
        private readonly TextMeshProUGUI m_Wins;
        private readonly TextMeshProUGUI m_WinsUnit;
        private readonly List<(CanvasGroup Group, Image Frame, TextMeshProUGUI Text)> m_Chips = new();
        private readonly TextMeshProUGUI m_HighlightTitle;
        private readonly TextMeshProUGUI m_HighlightDetail;
        private Color m_Color;
        private int m_ChipCount;
        private CountRoll m_PointsRoll;
        private CountRoll m_WinsRoll;

        public ChampionShowcase(RectTransform parent, MatchResultsJuice juice, object tweenId, int index)
        {
            m_Juice = juice;
            m_TweenId = tweenId;
            var size = juice.championPlateSize;
            Root = UiBuild.Rect($"Champion {index}", parent, size);
            m_Group = Root.gameObject.AddComponent<CanvasGroup>();
            m_Group.alpha = 0f;

            for (int i = 0; i < juice.shockwaves; i++)
                m_Waves.Add(UiBuild.Plate($"Shockwave {i}", Root, size, Superficial35Palette.Primary, 0f, juice.frameSprite));

            m_Plate = UiBuild.Rect("Plate", Root, size);
            var shadow = UiBuild.Plate("Shadow", m_Plate, size, Superficial35Palette.Black, UiBuild.ShadowAlpha, juice.plateSprite);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -UiBuild.ShadowDrop);
            UiBuild.Plate("Fill", m_Plate, size, Superficial35Palette.BackgroundElevated, juice.bannerFillAlpha, juice.plateSprite);
            m_Frame = UiBuild.Plate("Frame", m_Plate, size, Superficial35Palette.Primary, 1f, juice.frameSprite);
            m_EdgeLeft = Edge("Edge Left", size, -1f);
            m_EdgeRight = Edge("Edge Right", size, 1f);

            for (int i = 0; i < juice.championTrailCount; i++)
            {
                var ghost = UiBuild.Image($"Trail {i}", Root, Superficial35Palette.White, 0f);
                ghost.preserveAspect = true;
                ghost.rectTransform.sizeDelta = Vector2.one * juice.championShipSize;
                m_Trail.Add(ghost);
            }
            m_Ship = UiBuild.Image("Ship", Root, Superficial35Palette.White, 1f);
            m_Ship.preserveAspect = true;
            m_Ship.rectTransform.sizeDelta = Vector2.one * juice.championShipSize;
            m_Ship.rectTransform.anchoredPosition = new Vector2(0f, size.y * 0.5f - 40f - juice.championShipSize * 0.5f);
            m_ShipHome = m_Ship.rectTransform.anchoredPosition;

            float width = size.x - 80f;
            m_Name = UiBuild.Text("Name", Root, juice.headingFont, juice.championNameSize, Superficial35Palette.White, width,
                TextAlignmentOptions.CenterGeoAligned);
            UiBuild.AutoSize(m_Name, juice.championNameSize, 0.5f);
            m_Name.characterSpacing = juice.bannerLetterSpacing;
            float nameY = m_Ship.rectTransform.anchoredPosition.y - juice.championShipSize * 0.5f - 24f - juice.championNameSize * 0.55f;
            m_Name.rectTransform.anchoredPosition = new Vector2(0f, nameY);

            float statsY = -size.y * 0.5f + 44f + juice.championStatSize * 0.5f;
            m_Points = StatText("Points", juice.headingFont, juice.championStatSize, Superficial35Palette.White, TextAlignmentOptions.MidlineRight);
            m_PointsUnit = StatText("Points Unit", juice.bodyFont, juice.unitSize * 1.3f, Superficial35Palette.TextMuted, TextAlignmentOptions.MidlineLeft);
            m_Wins = StatText("Wins", juice.headingFont, juice.championStatSize, Superficial35Palette.White, TextAlignmentOptions.MidlineRight);
            m_WinsUnit = StatText("Wins Unit", juice.bodyFont, juice.unitSize * 1.3f, Superficial35Palette.TextMuted, TextAlignmentOptions.MidlineLeft);
            // Two stat pairs, each a number right-aligned against its unit, either side of the centre.
            float pair = size.x * 0.25f;
            m_Points.rectTransform.anchoredPosition = new Vector2(-pair - 8f, statsY);
            m_PointsUnit.rectTransform.anchoredPosition = new Vector2(-pair + 8f, statsY - juice.championStatSize * 0.08f);
            m_Wins.rectTransform.anchoredPosition = new Vector2(pair - 8f, statsY);
            m_WinsUnit.rectTransform.anchoredPosition = new Vector2(pair + 8f, statsY - juice.championStatSize * 0.08f);

            for (int i = 0; i < MaxMatches; i++)
            {
                var chip = UiBuild.Rect($"Match {i + 1}", Root, juice.championChipSize);
                var group = chip.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                UiBuild.Plate("Plate", chip, juice.championChipSize, Superficial35Palette.BackgroundElevated, 1f, juice.plateSprite);
                var frame = UiBuild.Plate("Frame", chip, juice.championChipSize, Superficial35Palette.Primary, 1f, juice.frameSprite);
                var text = UiBuild.Text("Place", chip, juice.headingFont, juice.chipTextSize, Superficial35Palette.White,
                    juice.championChipSize.x - 12f, TextAlignmentOptions.CenterGeoAligned);
                UiBuild.AutoSize(text, juice.chipTextSize);
                m_Chips.Add((group, frame, text));
            }

            float chipBottom = -size.y * 0.5f - UiBuild.ShadowDrop - 28f - juice.championChipSize.y;
            m_HighlightTitle = UiBuild.Text("Highlight Title", Root, juice.bodyFont, juice.awardTitleSize,
                Superficial35Palette.TextMuted, size.x, TextAlignmentOptions.CenterGeoAligned);
            m_HighlightTitle.rectTransform.anchoredPosition = new Vector2(0f, chipBottom - 26f - juice.awardTitleSize * 0.5f);
            m_HighlightDetail = UiBuild.Text("Highlight", Root, juice.headingFont, juice.awardDetailSize * 1.2f,
                Superficial35Palette.Primary, size.x, TextAlignmentOptions.CenterGeoAligned);
            m_HighlightDetail.rectTransform.anchoredPosition = new Vector2(0f,
                m_HighlightTitle.rectTransform.anchoredPosition.y - juice.awardTitleSize * 0.5f - 8f - juice.awardDetailSize * 0.6f);
            Root.gameObject.SetActive(false);
        }

        public RectTransform Root { get; }

        /// <summary>
        /// Which way the ship swoops in from: -1 from the left, 1 from the right, 0 straight up from the bottom (a lone
        /// champion, or the middle of several).
        /// </summary>
        public float EntrySide { get; set; }

        /// <param name="placements">The champion's place in each match; 0 for a match they missed.</param>
        /// <param name="highlightTitle">Their best moment's label (e.g. "Best match"), or null for none.</param>
        public void Bind(string name, Color color, Sprite ship, int previousPoints, int points, int wins,
            IReadOnlyList<int> placements, string highlightTitle, string highlightDetail)
        {
            var j = m_Juice;
            m_Color = color;
            m_Frame.color = color;
            m_EdgeLeft.color = m_EdgeRight.color = color;
            m_Ship.sprite = ship;
            m_Ship.enabled = ship != null;
            foreach (var ghost in m_Trail)
            {
                ghost.sprite = ship;
                ghost.enabled = ship != null;
                ghost.color = UiBuild.WithAlpha(color, 0f);
            }
            m_Name.text = name;
            m_PointsRoll = ScoreText.CountPoints(previousPoints, points, j.countUpFrames);
            m_WinsRoll = ScoreText.CountPoints(0, wins, j.countUpFrames);
            m_Points.text = m_PointsRoll.Evaluate(0f);
            m_Wins.text = m_WinsRoll.Evaluate(0f);
            m_PointsUnit.text = ScoreText.PointsUnit;
            m_WinsUnit.text = TextTables.Ui("MatchResults.Unit.Wins", wins).ToUpperForLocale();

            m_ChipCount = Mathf.Min(placements.Count, MaxMatches);
            float step = j.championChipSize.x + j.championChipGap;
            float left = -(m_ChipCount * step - j.championChipGap) * 0.5f + j.championChipSize.x * 0.5f;
            float chipY = -j.championPlateSize.y * 0.5f - UiBuild.ShadowDrop - 28f - j.championChipSize.y * 0.5f;
            for (int i = 0; i < m_Chips.Count; i++)
            {
                var (group, frame, text) = m_Chips[i];
                group.alpha = 0f;
                group.gameObject.SetActive(i < m_ChipCount);
                if (i >= m_ChipCount)
                    continue;
                int place = placements[i];
                bool won = place == 1;
                text.text = place > 0 ? ScoreText.Place(place) : TextTables.Ui("MatchResults.Value.Absent");
                // Wins carry the champion's colour; other places stay quiet.
                text.color = won ? color : Superficial35Palette.TextMuted;
                frame.color = won ? color : Superficial35Palette.SurfaceMuted;
                ((RectTransform)group.transform).anchoredPosition = new Vector2(left + i * step, chipY);
            }

            bool highlight = !string.IsNullOrEmpty(highlightTitle);
            m_HighlightTitle.gameObject.SetActive(highlight);
            m_HighlightDetail.gameObject.SetActive(highlight);
            m_HighlightTitle.text = highlight ? highlightTitle.ToUpperForLocale() : string.Empty;
            m_HighlightDetail.text = highlight ? (highlightDetail ?? string.Empty).ToUpperForLocale() : string.Empty;
            m_HighlightDetail.color = color;

            m_Group.alpha = 0f;
            Root.gameObject.SetActive(true);
        }

        /// <summary>Extra height below the plate's chips that the best-moment lines take.</summary>
        public float HighlightHeight => m_Juice.awardTitleSize + m_Juice.awardDetailSize * 1.2f + 40f;

        /// <summary>
        /// The climax: the plate bursts open from a thin line with shockwaves, the ship flies in from below the screen,
        /// the callsign slams in, then the stats count up and the match chips land one by one. Returns the time the
        /// last chip lands.
        /// </summary>
        public float Play()
        {
            var j = m_Juice;
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            m_Group.alpha = 1f;

            m_Plate.localScale = new Vector3(1f, 0.02f, 1f);
            seq.Insert(0f, m_Plate.DOScaleY(1f, j.burst).SetEase(Ease.OutCubic));
            m_Frame.color = UiBuild.WithAlpha(Superficial35Palette.White, 1f);
            seq.Insert(j.burst, m_Frame.DOColor(m_Color, j.partIn).SetEase(Ease.OutCubic));

            var size = j.championPlateSize;
            for (int i = 0; i < m_Waves.Count; i++)
            {
                var wave = m_Waves[i];
                float at = j.burst * 0.6f * (i + 1);
                seq.InsertCallback(at, () =>
                {
                    wave.rectTransform.sizeDelta = size;
                    wave.color = UiBuild.WithAlpha(m_Color, 0.9f);
                });
                seq.Insert(at, wave.rectTransform.DOSizeDelta(size + Vector2.one * j.shockwaveGrow, j.shockwaveDuration).SetEase(Ease.OutCubic));
                seq.Insert(at, wave.DOFade(0f, j.shockwaveDuration).SetEase(Ease.InCubic));
            }

            // The ship flies in from below the screen, swooping in from the side and straightening up as it climbs,
            // overshoots its spot and settles back, square, so the pixel art lands on its grid.
            var ship = m_Ship.rectTransform;
            var shipHome = m_ShipHome;
            float flyAt = j.burst * 0.5f;
            float landAt = flyAt + j.championShipFly;
            ShipAt(0f, shipHome);
            m_Ship.color = Superficial35Palette.White;
            seq.Insert(flyAt, DOTween.To(() => 0f, u => Fly(u, shipHome), 1f, j.championShipFly).SetEase(Ease.Linear));
            seq.Insert(landAt, ship.DOAnchorPos(shipHome, j.championShipSettle).SetEase(Ease.OutBack, 1.6f));

            var name = m_Name.rectTransform;
            float nameAt = landAt;
            name.localScale = Vector3.one * j.slamScale;
            m_Name.color = UiBuild.WithAlpha(Superficial35Palette.White, 0f);
            seq.Insert(nameAt, m_Name.DOFade(1f, j.partIn * 0.5f));
            seq.Insert(nameAt, name.DOScale(1f, j.burst * 1.5f).SetEase(Ease.OutBack, 1.4f));

            float statsAt = MatchIntroTiming.OnGrid(nameAt + j.partIn, j.beat);
            foreach (var text in new[] { m_Points, m_PointsUnit, m_Wins, m_WinsUnit })
            {
                text.color = UiBuild.WithAlpha(text.color, 0f);
                seq.Insert(statsAt, text.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            }
            seq.Insert(statsAt, DOTween.To(() => 0f, t =>
                {
                    m_Points.text = m_PointsRoll.Evaluate(t);
                    m_Wins.text = m_WinsRoll.Evaluate(t);
                }, 1f, j.countUp).SetEase(Ease.OutCubic));

            float chipsAt = MatchIntroTiming.OnGrid(statsAt + j.countUp * 0.5f, j.beat);
            float quarter = j.beat * 0.25f;
            for (int i = 0; i < m_ChipCount; i++)
            {
                var (group, _, _) = m_Chips[i];
                var rt = (RectTransform)group.transform;
                var home = rt.anchoredPosition;
                rt.anchoredPosition = home - new Vector2(0f, j.partSlide);
                rt.localScale = Vector3.one * j.rowSettleScale;
                float at = chipsAt + i * quarter;
                seq.Insert(at, group.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
                seq.Insert(at, rt.DOAnchorPos(home, j.partIn).SetEase(Ease.OutCubic));
                seq.Insert(at, rt.DOScale(1f, j.partIn).SetEase(Ease.OutCubic));
            }
            float end = chipsAt + Mathf.Max(0, m_ChipCount - 1) * quarter + j.partIn;

            // Their best moment gets its own beat once the chips have landed.
            if (m_HighlightTitle.gameObject.activeSelf)
            {
                float highlightAt = MatchIntroTiming.OnGrid(end, j.beat);
                foreach (var text in new[] { m_HighlightTitle, m_HighlightDetail })
                {
                    var rt = text.rectTransform;
                    var home = rt.anchoredPosition;
                    rt.anchoredPosition = home - new Vector2(0f, j.partSlide);
                    text.color = UiBuild.WithAlpha(text.color, 0f);
                    seq.Insert(highlightAt, rt.DOAnchorPos(home, j.partIn).SetEase(Ease.OutCubic));
                    seq.Insert(highlightAt, text.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
                    highlightAt += j.partStagger;
                }
                end = highlightAt + j.partIn;
            }

            // Normal tier from then on: the frame breathes on the beat while the screen holds.
            if (j.championFramePulse)
            {
                seq.InsertCallback(end, () => m_Frame.DOFade(0.45f, j.beat).SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo).SetId(m_TweenId).SetUpdate(true));
            }
            return end;
        }

        // Flight progress u (0..1, linear in time) for the ship and its trail, each trail ghost a little behind.
        private void Fly(float u, Vector2 home)
        {
            var j = m_Juice;
            ShipAt(u, home);
            float lag = j.championTrailLag / Mathf.Max(0.01f, j.championShipFly);
            for (int i = 0; i < m_Trail.Count; i++)
            {
                var ghost = m_Trail[i];
                float g = u - lag * (i + 1);
                if (g <= 0f || u >= 1f)
                {
                    ghost.color = UiBuild.WithAlpha(ghost.color, 0f);
                    continue;
                }
                Place(ghost.rectTransform, g, home);
                // Fainter further back, and the whole trail fades out as the ship arrives.
                float alpha = j.championTrailAlpha * (1f - i / (float)m_Trail.Count) * Mathf.Clamp01((1f - u) * 4f);
                ghost.color = UiBuild.WithAlpha(ghost.color, alpha);
            }
        }

        private void ShipAt(float u, Vector2 home) => Place(m_Ship.rectTransform, u, home);

        // Along a curve from below the screen, off to one side, up to just above home: it leaves heading in at an angle
        // and arrives heading straight up. The ship's art points up, so it turns to face along the curve.
        private void Place(RectTransform rt, float u, Vector2 home)
        {
            var j = m_Juice;
            float t = DOVirtual.EasedValue(0f, 1f, u, Ease.OutCubic);
            var start = home + new Vector2(EntrySide * j.championShipArc, -j.championShipFlyDistance);
            var control = home + new Vector2(0f, -j.championShipFlyDistance * 0.5f);
            var end = home + new Vector2(0f, j.championShipOvershoot);
            float a = 1f - t;
            rt.anchoredPosition = a * a * start + 2f * a * t * control + t * t * end;
            var heading = 2f * a * (control - start) + 2f * t * (end - control);
            float angle = heading.sqrMagnitude > 0.01f ? Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg - 90f : 0f;
            rt.localEulerAngles = new Vector3(0f, 0f, u >= 1f ? 0f : angle);
            rt.localScale = Vector3.one * Mathf.Lerp(j.championShipFlyScale, 1f, t);
        }

        public Tween Exit()
        {
            var j = m_Juice;
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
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
            var edge = UiBuild.Image(objectName, m_Plate, Superficial35Palette.Primary, 1f);
            edge.rectTransform.sizeDelta = new Vector2(m_Juice.strokeWeight * 2f, size.y - Inset * 2f);
            edge.rectTransform.anchoredPosition = new Vector2(side * (size.x * 0.5f - Inset - m_Juice.strokeWeight), 0f);
            return edge;
        }

        private TextMeshProUGUI StatText(string objectName, TMP_FontAsset font, float size, Color color,
            TextAlignmentOptions alignment)
        {
            var text = UiBuild.Text(objectName, Root, font, size, color, m_Juice.championPlateSize.x * 0.3f, alignment);
            text.rectTransform.pivot = new Vector2(alignment == TextAlignmentOptions.MidlineRight ? 1f : 0f, 0.5f);
            return text;
        }
    }
}
