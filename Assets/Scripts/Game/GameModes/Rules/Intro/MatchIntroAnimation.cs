using System.Threading;
using UnityEngine;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>
    /// A game mode's bespoke intro beat, e.g. revealing the objective in the arena. Plays after the mode card and
    /// before the countdown; controls stay locked throughout.
    /// </summary>
    public abstract class MatchIntroAnimation : ScriptableObject
    {
        [SerializeField, Tooltip("Skip the standard mode card; this animation presents the mode itself.")]
        private bool replacesModeCard;
        [SerializeField, Tooltip("Skip the standard countdown; this animation ends exactly when play should begin.")]
        private bool replacesCountdown;

        public bool ReplacesModeCard => replacesModeCard;
        public bool ReplacesCountdown => replacesCountdown;

        public abstract Awaitable PlayAsync(IMatchIntroStage stage, CancellationToken cancellationToken);
    }
}
