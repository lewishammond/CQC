using System.Collections;
using UnityEngine;

namespace CQC.Game.GameModes
{
    public interface IGameModeImplementation
    {
        public Awaitable PrepareGameMode(); 
        public bool ShouldEndMatch();
        public void TickGameMode();
        public void EndGameMode();
    }
}