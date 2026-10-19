using Game.Player;
using UnityEngine;

namespace CQC.Game.ShipSpawner
{
    public interface IStartingSpawner : ISpawner
    {
        public void SpawnShipStarting(GameObject ship);
        public bool IsStartingSpawnerForPlayer(IPlayer player);

        /// <summary>Whether this spawner is for start slot <paramref name="slot"/> (1-based; players use their id, bots the slots after).</summary>
        public bool IsStartingSpawnerForSlot(int slot) => false;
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
            return player != null && IsStartingSpawnerForSlot(player.PlayerID);
        }

        public bool IsStartingSpawnerForSlot(int slot) => startingSpawnerForPlayerId == slot;
        
        private void OnValidate()
        {
            startingSpawnerForPlayerId = Mathf.Clamp(startingSpawnerForPlayerId, 1, 8);
        }
    }
}