using CQC.Game.PowerUps;
using UnityEngine;

namespace CQC.Game.AI.Ship.PowerUps
{
    /// <summary>
    /// Makes a power-up buoy a target bots can pick and fly to. Buoys are public knowledge (they glow), so pilots read
    /// them live. Added on demand by <see cref="PowerUpIntel.Objective"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class PowerUpObjective : MonoBehaviour, IPublicTrackable
    {
        public PowerUpSpawner Spawner { get; private set; }

        public bool IsTrackable => this != null && isActiveAndEnabled && Spawner != null && Spawner.Effect != null;
        public Vector2 Position => transform.position;
        public Vector2 Velocity => Vector2.zero;
        public float HeadingDegrees => 0f;
        public float AngularVelocity => 0f;

        internal void Bind(PowerUpSpawner spawner) => Spawner = spawner;
    }

    /// <summary>Lookups shared by the power-up graph nodes.</summary>
    public static class PowerUpIntel
    {
        public static PowerUpObjective Objective(PowerUpSpawner spawner)
        {
            if (!spawner.TryGetComponent(out PowerUpObjective objective)) {
                objective = spawner.gameObject.AddComponent<PowerUpObjective>();
                objective.Bind(spawner);
            }
            return objective;
        }
    }
}
