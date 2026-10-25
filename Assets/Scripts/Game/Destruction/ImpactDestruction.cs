using CQC.Game.Physics;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Destruction
{
    /// <summary>
    /// Forwards weapon hits reported by an <see cref="ImpactReceiver"/> (e.g. bullets hitting a ship)
    /// to a <see cref="DestructionObject"/>, which chips the sprite, rebuilds its collider and emits debris.
    /// </summary>
    public sealed class ImpactDestruction : MonoBehaviour
    {
        [SerializeField] private ImpactReceiver receiver;
        [SerializeField] private DestructionObject target;

        [SerializeField]
        [Tooltip("Also chip the sprite for splash damage from nearby explosions.")]
        private bool includeExplosions = true;

        [SerializeField]
        [Tooltip("Also chip the sprite when it crashes into walls or rams other ships.")]
        private bool includeCollisions = true;

        [SerializeField, Min(0f)]
        [Tooltip("Crashes slower than this (relative speed, world units per second) leave the sprite intact. " +
            "Match the ship's safe impact speed so only damaging crashes chip it.")]
        private float minCollisionSpeed = 3f;

        private void Awake()
        {
            if (receiver == null)
                receiver = GetComponentInChildren<ImpactReceiver>();
            if (target == null)
                target = GetComponentInChildren<DestructionObject>();
        }

        private void OnEnable()
        {
            if (receiver != null)
                receiver.Impacted += OnImpacted;
        }

        private void OnDisable()
        {
            if (receiver != null)
                receiver.Impacted -= OnImpacted;
        }

        private void OnImpacted(ImpactInfo info)
        {
            if (target == null)
                return;

            if (!ShouldChip(info))
                return;

            PhysicsBody body = receiver.Body;
            target.ApplyImpact(info.Point, info.Normal, body.isValid ? body.linearVelocity : Vector2.zero);
        }

        private bool ShouldChip(in ImpactInfo info)
        {
            switch (info.Source)
            {
                case ImpactSource.Bullet:
                    return true;
                case ImpactSource.Explosion:
                    return includeExplosions;
                case ImpactSource.Wall:
                case ImpactSource.Ship:
                    return includeCollisions && info.Speed >= minCollisionSpeed;
                default:
                    return false;
            }
        }
    }
}
