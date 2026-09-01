using System.Collections;

namespace CQC.Game.GameModes
{
    public interface IGameModeImplementation
    {
        public IEnumerator PrepareGameMode(); 
        public bool ShouldEndMatch();
        public void TickGameMode();
    }
}