using CQC.Game.UI.GameModeHud;
using CQC.Game.UI.Palette;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.Player
{
    /// <summary>
    /// The match clock, e.g. "4:59": time left, or time played when the limit is unlimited. Goes in a mode's
    /// match-wide HUD prefab; hides itself when the mode keeps no time. Stays hidden through the intro, enters at GO,
    /// and turns the mode's colour and ticks for the last seconds.
    /// </summary>
    public class MatchTimeUI : ClockHudElement
    {
        [SerializeField] private TMP_Text timeText;
        [SerializeField, Tooltip("Optional thin accent (e.g. an edge strip), tinted the mode's colour.")]
        private Graphic accent;
        [SerializeField, Tooltip("Faded in when play starts and out when the match ends.")]
        private CanvasGroup group;

        [Header("Entrance")]
        [SerializeField, Min(0f)] private float enterSeconds = 0.28f;
        [SerializeField, Min(0f)] private float enterSlide = 18f;
        [SerializeField, Min(0f)] private float exitSeconds = 0.16f;

        [Header("Final seconds")]
        [SerializeField, Min(0f), Tooltip("Below this many seconds left, the time turns the mode's colour and ticks.")]
        private float finalSeconds = 10f;
        [SerializeField, Range(1f, 1.15f)] private float tickScale = 1.15f;
        [SerializeField, Min(0f)] private float tickSeconds = 0.25f;

        private Color m_ModeColour;
        private Vector2 m_RestPosition;

        protected override void OnObserve(GameModeHudContext context)
        {
            base.OnObserve(context);
            m_ModeColour = context.Description.ThemeColor;
            if (accent != null)
                accent.color = m_ModeColour;
            if (timeText != null)
                timeText.color = Superficial35Palette.White;

            m_RestPosition = ((RectTransform)transform).anchoredPosition;
            if (group != null)
                group.alpha = context.Runner.IsRunning ? 1f : 0f;
            context.Runner.MatchStarted += OnMatchStarted;
            context.Runner.MatchEnded += OnMatchEnded;
        }

        protected override void OnStopObserving(GameModeHudContext context)
        {
            context.Runner.MatchStarted -= OnMatchStarted;
            context.Runner.MatchEnded -= OnMatchEnded;
            base.OnStopObserving(context);
        }

        private void OnMatchStarted()
        {
            if (group == null)
                return;

            var rect = (RectTransform)transform;
            rect.DOKill();
            group.DOKill();
            rect.anchoredPosition = m_RestPosition - new Vector2(0f, enterSlide);
            rect.DOAnchorPos(m_RestPosition, enterSeconds).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
            group.DOFade(1f, enterSeconds).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
        }

        private void OnMatchEnded()
        {
            if (group == null)
                return;

            group.DOKill();
            group.DOFade(0f, exitSeconds).SetEase(Ease.InCubic).SetUpdate(true).SetLink(gameObject);
        }

        /// <summary>A second ticked in the final countdown. Argument: seconds left.</summary>
        public event System.Action<float> FinalTicked;

        protected override void OnTimeChanged(float seconds, string text)
        {
            if (timeText == null)
                return;

            timeText.text = text;
            bool isFinal = !Context.Clock.IsUnlimited && seconds <= finalSeconds;
            timeText.color = isFinal ? m_ModeColour : Superficial35Palette.White;
            if (!isFinal || seconds <= 0f)
                return;

            FinalTicked?.Invoke(seconds);

            var target = timeText.rectTransform;
            target.DOKill(true);
            target.localScale = Vector3.one * tickScale;
            target.DOScale(1f, tickSeconds).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
        }

        protected override void OnDestroy()
        {
            transform.DOKill();
            if (group != null)
                group.DOKill();
            if (timeText != null)
                timeText.rectTransform.DOKill();
            base.OnDestroy();
        }
    }
}
