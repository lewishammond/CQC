using CQC.Game.Physics;
using Unity.Collections;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.ShipSpawner
{
    public interface ISpawner
    {
        public bool CanSpawnNow();
    }

    public partial class ShipSpawner : MonoBehaviour, ISpawner
    {
        [Tooltip("Anything solid inside this radius blocks spawning here. Half a ship by default.")]
        [SerializeField, Min(0.01f)] private float occupiedRadius = 0.65f;

        /// <summary>Where a ship placed here starts.</summary>
        public Vector2 Position => transform.position;

        /// <summary>The heading, in degrees, a ship placed here faces: its nose along this spawner's right.</summary>
        public float HeadingDegrees => Vector2.SignedAngle(Vector2.up, transform.right);

        /// <summary>Radius checked by <see cref="CanSpawnNow"/>.</summary>
        public float OccupiedRadius => occupiedRadius;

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
            PhysicsWorld world = PhysicsStepper2D.World;
            var geometry = new CircleGeometry { center = Position, radius = occupiedRadius };
            var filter = new PhysicsQuery.QueryFilter(PhysicsMask.All, PhysicsMask.All, PhysicsWorld.IgnoreFilter.IgnoreTriggerShapes);
            using (var results = world.OverlapGeometry(geometry, filter, Allocator.Temp))
                return results.Length > 0;
        }
    }
}
