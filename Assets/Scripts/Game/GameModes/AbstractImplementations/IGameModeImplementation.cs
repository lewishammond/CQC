using System.Collections;
using CQC.Game.GameModes.Modes.Rules;
using UnityEngine;

namespace CQC.Game.GameModes
{
    public interface IGameModeImplementation
    {
        public void ApplyRuleOverrides(MatchRuleOverrides overrides);
        public Awaitable PrepareGameMode();
        public MatchIntroRule IntroRule { get; }
        /// <summary>This match's scores; null before the mode is prepared. Still readable after the match ends.</summary>
        public IScoreboard Scoreboard { get; }
        public bool IsMatchStarted { get; }
        public void StartMatch();
        public bool ShouldEndMatch();
        public void TickGameMode();
        public void EndGameMode();
    }
}
