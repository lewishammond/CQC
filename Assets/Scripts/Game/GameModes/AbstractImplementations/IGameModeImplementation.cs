using System.Collections;
using CQC.Game.GameModes.Modes.Rules;
using UnityEngine;

namespace CQC.Game.GameModes
{
    public interface IGameModeImplementation
    {
        public void ApplyRuleOverrides(MatchRuleOverrides overrides);
        public Awaitable PrepareGameMode();
        public bool ShouldEndMatch();
        public void TickGameMode();
        public void EndGameMode();
    }
}
