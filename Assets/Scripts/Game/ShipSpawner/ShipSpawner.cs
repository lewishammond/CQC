using System;
using CQC.Game.Utils;
using Game.Player;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.ShipSpawner
{
    public interface ISpawner
    {
        public bool CanSpawnNow();
    }
    
    public class ShipSpawner : MonoBehaviour, ISpawner
    {
        private const float k_Radius = 0.1f;
        [SerializeField] private LayerMask occupiedLayers = Physics.AllLayers;
        private Collider[] sphereResults = new Collider[1];

        protected void TeleportShipHere(GameObject ship)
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
            Handles.DrawWireDisc(transform.position, Vector3.forward, k_Radius);

            Gizmos.color = Color.red;
            GizmosExtensions.DrawArrow2D(
                transform.position,
                transform.position + transform.right * 0.3f, 0.05f);
        }

        public bool CanSpawnNow()
        {
            return !IsOccupied();
        }

        private bool IsOccupied()
        {
            int collisions = Physics.OverlapSphereNonAlloc(transform.position, k_Radius, sphereResults, (int)occupiedLayers);
            return collisions > 0;
        }
    }


}
