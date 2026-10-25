using System;
using Game.Player;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.ShipSpawner
{
    public interface ISpawner
    {
        public bool CanSpawnNow();
    }
    
    public partial class ShipSpawner : MonoBehaviour, ISpawner
    {
        private const float k_Radius = 0.1f;
        [SerializeField] private LayerMask occupiedLayers = Physics.AllLayers;
        private readonly Collider[] m_SphereResults = new Collider[1];

        /// <summary>Where a ship placed here starts.</summary>
        public Vector2 Position => transform.position;

        /// <summary>The heading, in degrees, a ship placed here faces: its nose along this spawner's right.</summary>
        public float HeadingDegrees => Vector2.SignedAngle(Vector2.up, transform.right);

        protected void TeleportShipHere(GameObject ship)
        {
            Quaternion rotation = Quaternion.FromToRotation(
                Vector3.up,
                transform.right);

            ship.transform.SetPositionAndRotation(
                transform.position,
                rotation);
        }

        public bool CanSpawnNow()
        {
            return !IsOccupied();
        }

        private bool IsOccupied()
        {
            int collisions = Physics.OverlapSphereNonAlloc(transform.position, k_Radius, m_SphereResults, (int)occupiedLayers);
            return collisions > 0;
        }
    }
}
