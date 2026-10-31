using CQC.Game.Physics;
using CQC.Game.Teams;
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

        [Tooltip("Team modes: only this team starts and respawns here (its base). None = any team may use it. " +
                 "Ignored in free-for-all modes.")]
        [SerializeField] private TeamId team = TeamId.None;

        /// <summary>The team whose base this is; <see cref="TeamId.None"/> for a spawner every team shares.</summary>
        public TeamId Team => team;

        /// <summary>Whether a ship on <paramref name="shipTeam"/> may use this spawner in a team mode.</summary>
        public bool AllowsTeam(TeamId shipTeam) => team == TeamId.None || team == shipTeam;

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
