using Unity.Cinemachine;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Gives any ship death, respawn and shield effects without per-prefab setup: adds whatever lifecycle and effect components it lacks,
    /// and finds the parts they need (hull sprite, camera shake source). Components already on a prefab, and anything
    /// assigned on them, are kept, so one ship can still override the shared look.
    /// </summary>
    public static class ShipLifecycleRig
    {
        /// <summary>Adds the missing components. Call while the ship is inactive so they all wake together.</summary>
        public static void Install(GameObject ship)
        {
            if (!ship.TryGetComponent(out ShipLifecycle _))
                ship.AddComponent<ShipLifecycle>();
            if (!ship.TryGetComponent(out ShipDeathFx _))
                ship.AddComponent<ShipDeathFx>();
            if (!ship.TryGetComponent(out ShipRespawnFx _))
                ship.AddComponent<ShipRespawnFx>();
            if (!ship.TryGetComponent(out ShipShieldFx _))
                ship.AddComponent<ShipShieldFx>();
            if (!ship.TryGetComponent(out ShipHitFx _))
                ship.AddComponent<ShipHitFx>();
        }

        /// <summary>
        /// The hull sprite: the one on the ship's visual root, or else the biggest one under it (engine flames and
        /// effects are smaller than the hull).
        /// </summary>
        internal static SpriteRenderer FindHull(ShipLifecycle lifecycle)
        {
            Transform root = lifecycle.Activation != null ? lifecycle.Activation.VisualsRoot : lifecycle.transform;
            if (root.TryGetComponent(out SpriteRenderer own) && own.sprite != null)
                return own;

            SpriteRenderer biggest = null;
            float biggestArea = 0f;
            foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer.sprite == null)
                    continue;
                Vector2 size = renderer.sprite.bounds.size;
                float area = size.x * size.y;
                if (area > biggestArea)
                {
                    biggest = renderer;
                    biggestArea = area;
                }
            }

            return biggest;
        }

        /// <summary>The ship's camera shake source, added and set up from <paramref name="settings"/> when it has none.</summary>
        internal static CinemachineImpulseSource GetOrAddImpulse(GameObject ship, ShipLifecycleFxSettings settings)
        {
            if (ship.TryGetComponent(out CinemachineImpulseSource impulse))
                return impulse;
            if (settings == null)
                return null;

            impulse = ship.AddComponent<CinemachineImpulseSource>();
            var definition = impulse.ImpulseDefinition;
            definition.ImpulseChannel = settings.impulseChannel;
            definition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Explosion;
            definition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Dissipating;
            definition.ImpulseDuration = settings.impulseDuration;
            definition.DissipationDistance = settings.impulseDissipationDistance;
            impulse.DefaultVelocity = Vector3.up;
            return impulse;
        }
    }
}
