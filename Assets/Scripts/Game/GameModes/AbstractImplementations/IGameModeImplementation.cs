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
        public bool IsMatchStarted { get; }
        public void StartMatch();
        public bool ShouldEndMatch();
        public void TickGameMode();
        public void EndGameMode();
    }
}
