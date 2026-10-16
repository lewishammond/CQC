using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>One ship taking part in the intro: a player now, a bot later.</summary>
    public readonly struct MatchIntroParticipant
    {
        public readonly Transform Ship;
        /// <summary>Short slot label, e.g. "P1".</summary>
        public readonly string Label;
        /// <summary>Three-letter callsign.</summary>
        public readonly string Callsign;
        public readonly Color Color;

        public MatchIntroParticipant(Transform ship, string label, string callsign, Color color)
        {
            Ship = ship;
            Label = label;
            Callsign = callsign;
            Color = color;
        }
    }

    /// <summary>What a <see cref="MatchIntroAnimation"/> may use while it plays.</summary>
    public interface IMatchIntroStage
    {
        IReadOnlyList<MatchIntroParticipant> Participants { get; }
        /// <summary>Full-screen overlay to add UI under; it spans every split-screen view.</summary>
        RectTransform OverlayRoot { get; }
        string ModeName { get; }
        string Objective { get; }
        Color ThemeColor { get; }
    }
}
