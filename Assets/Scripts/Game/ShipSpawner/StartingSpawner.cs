using Game.Player;
using UnityEngine;

namespace CQC.Game.ShipSpawner
{
    public interface IStartingSpawner : ISpawner
    {
        public void SpawnShipStarting(GameObject ship);
        public bool IsStartingSpawnerForPlayer(IPlayer player);
    }
    
    public class StartingSpawner : ShipSpawner, IStartingSpawner
    {
        [SerializeField, Range(1, 8)] private int startingSpawnerForPlayerId = 1;
        
        public void SpawnShipStarting(GameObject ship)
        {
            TeleportShipHere(ship);
        }

        public bool IsStartingSpawnerForPlayer(IPlayer player)
        {
            return player != null && startingSpawnerForPlayerId == player.PlayerID;
        }
        
        private void OnValidate()
        {
            startingSpawnerForPlayerId = Mathf.Clamp(startingSpawnerForPlayerId, 1, 8);
        }
    }
}