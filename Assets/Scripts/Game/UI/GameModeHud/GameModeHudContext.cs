using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Match;
using Game.Player;

namespace CQC.Game.UI.GameModeHud
{
    /// <summary>
    /// What a <see cref="GameModeHudElement"/> may observe. Nothing is pushed to the HUD: elements subscribe to these
    /// sources themselves and read what they need.
    /// </summary>
    public sealed class GameModeHudContext
    {
        /// <summary>Match flow: <see cref="MatchRunner.MatchStarted"/>, <see cref="MatchRunner.MatchEnded"/>.</summary>
        public MatchRunner Runner { get; }
        /// <summary>Gameplay events such as <see cref="MatchContext.ShipKilled"/>; null outside a level.</summary>
        public MatchContext Events { get; }
        public IGameModeDescription Description { get; }
        public IGameModeImplementation GameMode { get; }
        /// <summary>Scores of any type, via <see cref="IScoreboard.ValueChanged"/> and <see cref="IScoreboard.GetValue"/>.</summary>
        public IScoreboard Scoreboard => GameMode.Scoreboard;
        public IReadOnlyCollection<IPlayer> Players => Runner.Players;
        /// <summary>The player whose split view this HUD sits in; null on the match-wide HUD.</summary>
        public IPlayer Viewer { get; }
        public bool IsPerPlayer => Viewer != null;
        /// <summary>The mode's clock, or null when it keeps no time.</summary>
        public IMatchClock Clock { get; }

        public GameModeHudContext(MatchRunner runner, MatchContext events, IPlayer viewer)
        {
            Runner = runner;
            Events = events;
            Description = runner.Description;
            GameMode = runner.GameMode;
            Viewer = viewer;
            Clock = GameMode.TryGetRule(out IMatchClock clock) ? clock : null;
        }

        /// <summary>The mode's first rule of type <typeparamref name="T"/>, for mode-specific HUD elements.</summary>
        public bool TryGetRule<T>(out T rule) where T : class, IMatchRule => GameMode.TryGetRule(out rule);
    }
}
