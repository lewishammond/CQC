using System.Collections;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.MatchSpawning;
using UnityEngine;

namespace CQC.Game.GameModes
{
    public interface IGameModeImplementation
    {
        public void ApplyRuleOverrides(MatchRuleOverrides overrides);
        /// <summary>How this mode puts players and bots into the arena. Usable before <see cref="PrepareGameMode"/>.</summary>
        public IMatchSpawnBehaviour SpawnBehaviour { get; }
        /// <summary>Whether, when and where dead ships come back.</summary>
        public IMatchRespawnBehaviour RespawnBehaviour { get; }
        public Awaitable PrepareGameMode();
        public MatchIntroRule IntroRule { get; }
        /// <summary>This match's scores; null before the mode is prepared. Still readable after the match ends.</summary>
        public IScoreboard Scoreboard { get; }
        public bool IsMatchStarted { get; }
        /// <summary>The first rule of type <typeparamref name="T"/> (a class or an interface such as <see cref="IMatchClock"/>).</summary>
        public bool TryGetRule<T>(out T rule) where T : class, IMatchRule;
        /// <summary>Whether this is a team mode: it has the <see cref="TeamsRequired"/> rule.</summary>
        public bool UsesTeams => TryGetRule<TeamsRequired>(out _);
        public void StartMatch();
        public bool ShouldEndMatch();
        public void TickGameMode();
        public void EndGameMode();
    }
}
