using System.Collections.Generic;
using CQC.Game.Localization;
using CQC.Game.MatchResults;
using CQC.Game.UI.Palette;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.MatchResults
{
    /// <summary>
    /// The rest of the playlist after the next match: a row of small map thumbnails framed in each mode's colour, each
    /// with its match number above and its mode and map beneath, arriving one by one after the next match settles.
    /// </summary>
    internal sealed class LaterMatchStrip
    {
        private const float Inset = 4f;
        private const float LabelGap = 8f;
        private const float NameGap = 10f;

        private readonly MatchResultsJuice m_Juice;
        private readonly object m_TweenId;
        private readonly List<Thumb> m_Thumbs = new();
        private int m_Shown;

        private sealed class Thumb
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Preview;
            public Image Border;
            public TextMeshProUGUI Label;
            public TextMeshProUGUI Mode;
            public TextMeshProUGUI Map;
            public Color Color;
            public Vector2 Home;
        }

        public LaterMatchStrip(RectTransform parent, MatchResultsJuice juice, object tweenId)
        {
            m_Juice = juice;
            m_TweenId = tweenId;
            Root = UiBuild.Rect("Later Matches", parent, Vector2.zero);
            for (int i = 0; i < juice.laterMax; i++)
                m_Thumbs.Add(BuildThumb(i));
            Root.gameObject.SetActive(false);
        }

        public RectTransform Root { get; }

        /// <summary>Height from the top of the match labels to the bottom of the map names.</summary>
        public float BlockHeight => m_Juice.laterLabelSize * 1.3f + LabelGap + m_Juice.laterThumbSize.y + UiBuild.ShadowDrop +
                                    NameGap + m_Juice.laterModeNameSize * 1.3f + m_Juice.laterLabelSize * 1.3f;

        // Thumbnail centre relative to the block's top.
        private float ThumbY => -(m_Juice.laterLabelSize * 1.3f + LabelGap + m_Juice.laterThumbSize.y * 0.5f);

        /// <summary>Lays out up to <see cref="MatchResultsJuice.laterMax"/> matches, the first being match <paramref name="firstNumber"/>.</summary>
        /// <param name="top">Where the top of the block sits, in the parent's space.</param>
        public int Bind(IReadOnlyList<INextMatchPreview> matches, int firstNumber, float top)
        {
            var j = m_Juice;
            m_Shown = matches == null ? 0 : Mathf.Min(matches.Count, m_Thumbs.Count);
            Root.anchoredPosition = new Vector2(0f, top);
            float pitch = j.laterThumbSize.x + j.laterGap;
            float left = -(m_Shown - 1) * pitch * 0.5f;
            for (int i = 0; i < m_Thumbs.Count; i++)
            {
                var thumb = m_Thumbs[i];
                bool shown = i < m_Shown && matches[i] != null;
                thumb.Root.gameObject.SetActive(shown);
                if (!shown)
                    continue;
                var match = matches[i];
                thumb.Color = match.ThemeColor.a > 0f ? match.ThemeColor : Superficial35Palette.Primary;
                thumb.Label.text = TextTables.Ui("MatchResults.Later.Match", firstNumber + i).ToUpperForLocale();
                thumb.Mode.text = (match.ModeName ?? string.Empty).ToUpperForLocale();
                thumb.Map.text = (match.MapName ?? string.Empty).ToUpperForLocale();
                var sprite = match.MapPreview != null ? match.MapPreview : match.ModeIcon;
                thumb.Preview.sprite = sprite;
                thumb.Preview.enabled = sprite != null;
                thumb.Preview.rectTransform.sizeDelta = match.MapPreview != null
                    ? j.laterThumbSize - Vector2.one * Inset * 2f
                    : Vector2.one * Mathf.Min(j.laterThumbSize.x, j.laterThumbSize.y) * 0.45f;
                thumb.Border.color = thumb.Color;
                thumb.Home = new Vector2(left + i * pitch, 0f);
                thumb.Root.anchoredPosition = thumb.Home;
                thumb.Group.alpha = 0f;
            }
            Root.gameObject.SetActive(m_Shown > 0);
            return m_Shown;
        }

        /// <summary>Each thumbnail rises in on its own quarter-beat, its frame flashing to the mode's colour. Returns its length.</summary>
        public float Play()
        {
            var j = m_Juice;
            if (m_Shown == 0)
                return 0f;
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            float step = j.beat * 0.25f * j.laterStaggerQuarters;
            for (int i = 0; i < m_Shown; i++)
            {
                var thumb = m_Thumbs[i];
                if (!thumb.Root.gameObject.activeSelf)
                    continue;
                float at = i * step;
                thumb.Root.anchoredPosition = thumb.Home - new Vector2(0f, j.partSlide);
                seq.Insert(at, thumb.Root.DOAnchorPos(thumb.Home, j.partIn).SetEase(Ease.OutCubic));
                seq.Insert(at, thumb.Group.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
                thumb.Border.color = Superficial35Palette.White;
                seq.Insert(at + j.partIn * 0.6f, thumb.Border.DOColor(thumb.Color, j.partIn).SetEase(Ease.OutCubic));
            }
            return (m_Shown - 1) * step + j.partIn * 1.6f;
        }

        public void Exit(Sequence seq, float at)
        {
            var j = m_Juice;
            for (int i = 0; i < m_Shown; i++)
            {
                var thumb = m_Thumbs[i];
                if (!thumb.Root.gameObject.activeSelf)
                    continue;
                seq.Insert(at, thumb.Root.DOAnchorPos(thumb.Home - new Vector2(0f, j.partSlide), j.partOut).SetEase(Ease.InCubic));
                seq.Insert(at, thumb.Group.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
            }
            seq.InsertCallback(at + j.partOut, Hide);
        }

        public bool IsShown => Root.gameObject.activeSelf && m_Shown > 0;

        public void Hide()
        {
            m_Shown = 0;
            Root.gameObject.SetActive(false);
        }

        private Thumb BuildThumb(int index)
        {
            var j = m_Juice;
            var size = j.laterThumbSize;
            var thumb = new Thumb { Root = UiBuild.Rect($"Later {index}", Root, new Vector2(size.x, BlockHeight)) };
            thumb.Root.pivot = new Vector2(0.5f, 1f);
            thumb.Group = thumb.Root.gameObject.AddComponent<CanvasGroup>();
            thumb.Group.alpha = 0f;

            float width = size.x + j.laterGap * 0.8f;
            thumb.Label = UiBuild.Text("Label", thumb.Root, j.bodyFont, j.laterLabelSize, Superficial35Palette.TextMuted,
                width, TextAlignmentOptions.CenterGeoAligned);
            Anchor(thumb.Label.rectTransform, -j.laterLabelSize * 0.65f);

            var frame = UiBuild.Rect("Frame", thumb.Root, size);
            Anchor(frame, ThumbY);
            var shadow = UiBuild.Plate("Shadow", frame, size, Superficial35Palette.Black, UiBuild.ShadowAlpha, j.plateSprite);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -UiBuild.ShadowDrop);
            UiBuild.Plate("Fill", frame, size, Superficial35Palette.BackgroundElevated, 1f, j.plateSprite);
            thumb.Preview = UiBuild.Image("Preview", frame, Superficial35Palette.White, 1f);
            thumb.Preview.preserveAspect = true;
            thumb.Border = UiBuild.Plate("Border", frame, size, Superficial35Palette.Primary, 1f, j.frameSprite);

            float modeY = ThumbY - size.y * 0.5f - UiBuild.ShadowDrop - NameGap - j.laterModeNameSize * 0.65f;
            thumb.Mode = UiBuild.Text("Mode", thumb.Root, j.headingFont, j.laterModeNameSize, Superficial35Palette.White,
                width, TextAlignmentOptions.CenterGeoAligned);
            UiBuild.AutoSize(thumb.Mode, j.laterModeNameSize, 0.6f);
            Anchor(thumb.Mode.rectTransform, modeY);
            thumb.Map = UiBuild.Text("Map", thumb.Root, j.bodyFont, j.laterLabelSize, Superficial35Palette.Text,
                width, TextAlignmentOptions.CenterGeoAligned);
            UiBuild.AutoSize(thumb.Map, j.laterLabelSize, 0.6f);
            Anchor(thumb.Map.rectTransform, modeY - j.laterModeNameSize * 0.65f - j.laterLabelSize * 0.65f);
            return thumb;
        }

        // Children hang from the thumb's top edge.
        private static void Anchor(RectTransform rt, float y)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, y);
        }
    }
}
