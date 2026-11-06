using System.Collections.Generic;
using CQC.Game.UI.GameModeHud;
using CQC.Game.UI.Palette;
using DG.Tweening;
using Game.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.Ctf
{
    /// <summary>
    /// The two team scores side by side at the top centre of the whole screen: a dark plate per team with a slim
    /// team-colour strip along its bottom and the captures in white. A team's number settles in when it scores.
    /// Match-wide: goes in Capture the Flag's match HUD prefab; built in code from <see cref="CtfScoreHudJuice"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class CtfScoreHud : ScoreHudElement
    {
        private const float ShadowDrop = 8f;
        private const float PanelAlpha = 0.6f;

        [SerializeField] private CtfScoreHudJuice juice;

        private readonly List<Slot> m_Slots = new();
        private RectTransform m_Root;
        private Sequence m_Enter;

        private sealed class Slot
        {
            public IScoreable Team;
            public RectTransform Rect;
            public CanvasGroup Group;
            public TextMeshProUGUI Score;
            public float Shown = float.NaN;
        }

        protected override void OnScoresReset(GameModeHudContext context) {
            // Match-wide only: one readout for everyone, never one per split view.
            gameObject.SetActive(!context.IsPerPlayer);
            if (context.IsPerPlayer || context.Events == null)
                return;

            Build(context.Events.Teams);
            foreach (var slot in m_Slots)
                SetScore(slot, GetScore(slot.Team), settle: false);
            PlayEnter();
        }

        protected override void OnScoreChanged(IScoreable scorer, float total) {
            foreach (var slot in m_Slots) {
                if (Equals(slot.Team, scorer))
                    SetScore(slot, total, settle: true);
            }
        }

        protected override void OnDestroy() {
            m_Enter?.Kill();
            DOTween.Kill(this);
            base.OnDestroy();
        }

        private void SetScore(Slot slot, float total, bool settle) {
            if (total.Equals(slot.Shown))
                return;
            slot.Shown = total;
            slot.Score.text = FormatScore(total);
            if (!settle)
                return;
            var score = slot.Score.rectTransform;
            score.DOKill();
            score.localScale = Vector3.one * juice.scoreSettleFrom;
            score.DOScale(1f, juice.scoreSettleTime).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject).SetId(this);
        }

        private void PlayEnter() {
            m_Enter?.Kill();
            m_Enter = DOTween.Sequence().SetUpdate(true).SetLink(gameObject).SetId(this);
            for (int i = 0; i < m_Slots.Count; i++) {
                var slot = m_Slots[i];
                Vector2 rest = slot.Rect.anchoredPosition;
                slot.Group.alpha = 0f;
                slot.Rect.anchoredPosition = rest - new Vector2(0f, juice.enterSlide);
                float at = i * juice.stagger;
                m_Enter.Insert(at, slot.Group.DOFade(1f, juice.enterTime).SetEase(Ease.OutCubic));
                m_Enter.Insert(at, slot.Rect.DOAnchorPos(rest, juice.enterTime).SetEase(Ease.OutCubic));
            }
        }

        private void Build(IReadOnlyList<ITeam> teams) {
            if (m_Root != null)
                return;
            var j = juice;
            m_Root = new GameObject("Scores", typeof(RectTransform)).GetComponent<RectTransform>();
            m_Root.SetParent(transform, false);
            m_Root.anchorMin = m_Root.anchorMax = new Vector2(0.5f, 1f);
            m_Root.pivot = new Vector2(0.5f, 1f);
            m_Root.anchoredPosition = new Vector2(0f, -j.topOffset);

            int count = teams.Count;
            float total = count * j.plateSize.x + Mathf.Max(0, count - 1) * j.plateGap;
            for (int i = 0; i < count; i++) {
                float x = -total * 0.5f + j.plateSize.x * 0.5f + i * (j.plateSize.x + j.plateGap);
                m_Slots.Add(BuildSlot(teams[i], x));
            }
        }

        private Slot BuildSlot(ITeam team, float x) {
            var j = juice;
            var rect = new GameObject(team.DisplayName, typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            rect.SetParent(m_Root, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = j.plateSize;
            rect.anchoredPosition = new Vector2(x, 0f);
            var group = rect.GetComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;

            var shadow = CreateImage("Shadow", rect, Superficial35Palette.Black, PanelAlpha, j.plateSprite);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -ShadowDrop);
            CreateImage("Plate", rect, Superficial35Palette.BackgroundElevated, PanelAlpha, j.plateSprite);

            var accent = CreateImage("Accent", rect, team.DisplayColor, 1f, null).rectTransform;
            accent.anchorMin = new Vector2(0f, 0f);
            accent.anchorMax = new Vector2(1f, 0f);
            accent.pivot = new Vector2(0.5f, 0f);
            accent.sizeDelta = new Vector2(0f, j.accentHeight);

            var text = new GameObject("Score", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(rect, false);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(0f, j.accentHeight);
            if (j.scoreFont != null)
                text.font = j.scoreFont;
            text.fontSize = j.scoreSize;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.CenterGeoAligned;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;

            return new Slot { Team = team, Rect = rect, Group = group, Score = text };
        }

        private static Image CreateImage(string objectName, RectTransform parent, Color color, float alpha, Sprite sprite) {
            var image = new GameObject(objectName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            Stretch(image.rectTransform);
            color.a = alpha;
            image.color = color;
            image.raycastTarget = false;
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 1f;
            return image;
        }

        private static void Stretch(RectTransform rect) {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
