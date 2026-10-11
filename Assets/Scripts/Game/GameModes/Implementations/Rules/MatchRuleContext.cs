using System;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>Everything a rule may use while bound to a match.</summary>
    public sealed class MatchRuleContext
    {
        public MatchContext Match { get; }

        /// <summary>The scoreboard chosen by the running game mode.</summary>
        public IScoreboard Scoreboard { get; }

        public MatchRuleContext(MatchContext match, IScoreboard scoreboard)
        {
            Match = match ?? throw new ArgumentNullException(nameof(match));
            Scoreboard = scoreboard ?? throw new ArgumentNullException(nameof(scoreboard));
        }

        /// <summary>
        /// Gets the game mode's scoreboard as <typeparamref name="T"/>. Throws if the mode uses a different
        /// scoreboard type, so a rule placed on an incompatible mode fails loudly at bind time.
        /// </summary>
        public T GetScoreboard<T>() where T : class, IScoreboard
        {
            if (Scoreboard is T typed)
                return typed;

            throw new InvalidOperationException(
                $"Rule needs a {typeof(T).Name}, but this game mode uses a {Scoreboard.GetType().Name}.");
        }

        public bool TryGetScoreboard<T>(out T scoreboard) where T : class, IScoreboard
        {
            scoreboard = Scoreboard as T;
            return scoreboard != null;
        }
    }
}
