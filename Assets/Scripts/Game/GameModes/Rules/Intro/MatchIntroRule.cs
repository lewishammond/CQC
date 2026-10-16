using System;
using UnityEngine;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>
    /// How a game mode opens: which intro steps play, whether there is a countdown and how long it is, and an optional
    /// bespoke animation. Designer-set; players can't change it.
    /// </summary>
    [Serializable]
    public sealed class MatchIntroRule : IMatchRule
    {
        [SerializeField, Tooltip("Spin a callsign tag onto every ship.")]
        private bool showShipTags = true;
        [SerializeField, Tooltip("Show the full-screen card with the mode's name and objective.")]
        private bool showModeCard = true;
        [SerializeField, Tooltip("Count down before control is handed over. Off starts the match straight after the card.")]
        private bool hasCountdown = true;
        [SerializeField, Min(1), Tooltip("Countdown length in whole seconds.")]
        private int countdownSeconds = 3;
        [SerializeField, Tooltip("Optional mode-specific animation played after the card; it can replace the card and/or countdown.")]
        private MatchIntroAnimation specialAnimation;

        public bool ShowShipTags => showShipTags;
        public bool ShowModeCard => showModeCard && (specialAnimation == null || !specialAnimation.ReplacesModeCard);
        public bool HasCountdown => hasCountdown && (specialAnimation == null || !specialAnimation.ReplacesCountdown);
        public int CountdownSeconds => Mathf.Max(1, countdownSeconds);
        public MatchIntroAnimation SpecialAnimation => specialAnimation;

        /// <summary>Number of countdown beats before GO; zero when the countdown is off.</summary>
        public int CountdownBeats => HasCountdown ? CountdownSeconds : 0;

        public MatchIntroRule()
        {
        }

        public MatchIntroRule(bool showShipTags, bool showModeCard, bool hasCountdown, int countdownSeconds,
            MatchIntroAnimation specialAnimation = null)
        {
            this.showShipTags = showShipTags;
            this.showModeCard = showModeCard;
            this.hasCountdown = hasCountdown;
            this.countdownSeconds = countdownSeconds;
            this.specialAnimation = specialAnimation;
        }

        public void Bind(MatchRuleContext ctx)
        {
        }

        public void Unbind(MatchRuleContext ctx)
        {
        }
    }
}
