using System;
using CQC.Game.Utils;
using Game.Player;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.ShipSpawner
{
    public class ShipSpawner : MonoBehaviour, IStartingSpawner
    {
        [SerializeField] private bool isStartingSpawner;
        [SerializeField, Range(1, 8)] private int startingSpawnerForPlayerId = 1;

        //NOTE SHIPS ARE DISABLED RATHER THAN DESTROYED SO TELEPORT IT HERE
        //STARTING SPAWN DOES NOT ACTIVATE THE SHIP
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

        private void TeleportShipHere(GameObject ship)
        {
            Quaternion rotation = Quaternion.FromToRotation(
                Vector3.up,
                transform.right);

            ship.transform.SetPositionAndRotation(
                transform.position,
                rotation);
        }

        private void OnDrawGizmosSelected()
        {
            Handles.color = Color.red;
            Handles.DrawWireDisc(transform.position, Vector3.forward, 0.1f);

            Gizmos.color = Color.red;
            GizmosExtensions.DrawArrow2D(
                transform.position,
                transform.position + transform.right * 0.3f, 0.05f);
        }
    }

    public interface IStartingSpawner
    {
        public void SpawnShipStarting(GameObject ship);
        public bool IsStartingSpawnerForPlayer(IPlayer player);
    }
}
