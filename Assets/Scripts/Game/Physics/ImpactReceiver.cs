using System;
using System.Collections.Generic;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.Events;

namespace CQC.Game.Physics
{
    /// <summary>Marks objects that report their own hits to an <see cref="ImpactReceiver"/>.</summary>
    public interface IProjectile
    {
    }

    public enum ImpactSource
    {
        Bullet,
        Wall,
        /// <summary>Another body that has its own <see cref="ImpactReceiver"/>, e.g. a ship ramming this one.</summary>
        Ship,
        /// <summary>Splash damage from a nearby impact, e.g. an explosive shot.</summary>
        Explosion,
        /// <summary>The arena's self-destruct after a ship stayed outside its bounds too long.</summary>
        OutOfBounds
    }

    /// <summary>What a shot lands on, so hit effects and sounds can differ.</summary>
    public enum ImpactSurface
    {
        /// <summary>Rocks, walls, props: anything without a hull or shield.</summary>
        Solid,
        Hull,
        Shield
    }

    /// <summary>Tells an <see cref="ImpactReceiver"/> what a hit on it would land on right now, e.g. a ship's shield or hull.</summary>
    public interface IImpactSurface
    {
        ImpactSurface Surface { get; }
    }

    /// <summary>One impact on an <see cref="ImpactReceiver"/>.</summary>
    public readonly struct ImpactInfo
    {
        public ImpactInfo(ImpactSource source, Vector2 point, Vector2 normal, Vector2 velocity, float damage = 0f,
            GameObject instigator = null, float otherMass = 0f, float receiverMass = 0f)
        {
            OtherMass = otherMass;
            ReceiverMass = receiverMass;
            Source = source;
            Point = point;
            Normal = normal;
            Velocity = velocity;
            Damage = damage;
            Instigator = instigator;
        }

        public ImpactSource Source { get; }

        /// <summary>World position of the impact.</summary>
        public Vector2 Point { get; }

        /// <summary>Unit direction pointing from the impacting object into the receiver.</summary>
        public Vector2 Normal { get; }

        /// <summary>Velocity of the impacting object relative to the receiver.</summary>
        public Vector2 Velocity { get; }

        public float Speed => Velocity.magnitude;

        /// <summary>Damage the impact carries, for weapon hits; 0 for walls and rams (their damage comes from speed).</summary>
        public float Damage { get; }

        /// <summary>Who caused the impact, e.g. the ship that fired the bullet; null when unknown or for walls.</summary>
        public GameObject Instigator { get; }

        /// <summary>Mass of the body that hit the receiver; 0 when it is static/kinematic (immovable) or unknown.</summary>
        public float OtherMass { get; }

        /// <summary>Mass of the receiver's own body; 0 when unknown.</summary>
        public float ReceiverMass { get; }
    }

    [Serializable]
    public class ImpactUnityEvent : UnityEvent<ImpactInfo>
    {
    }

    /// <summary>
    /// Reports bullet hits (pushed by <c>Bullet</c>) and collisions with any non-projectile body (walls, other ships) (read from the Physics Core contact begin events)
    /// on the body of <see cref="pose"/>, with the relative impact velocity.
    /// </summary>
    public class ImpactReceiver : MonoBehaviour
    {
        [SerializeField] private PhysicsPose pose;

        [SerializeField, Min(0f)]
        [Tooltip("Wall collisions with a relative speed below this are ignored.")]
        private float minWallSpeed;

        [SerializeField] private ImpactUnityEvent onImpact = new();

        private PhysicsBody body;
        private Vector2 preStepVelocity;
        private readonly List<PhysicsBody> reportedThisStep = new();

        public event Action<ImpactInfo> Impacted;

        public ImpactUnityEvent OnImpact => onImpact;

        /// <summary>Set by whatever owns this receiver's health (a ship) so hits can tell hull from shield; null = solid.</summary>
        public IImpactSurface SurfaceProvider { get; set; }

        /// <summary>What a hit landing now would strike.</summary>
        public ImpactSurface Surface => SurfaceProvider != null ? SurfaceProvider.Surface : ImpactSurface.Solid;

        /// <summary>The body hits are reported for; invalid until the pose has created it.</summary>
        public PhysicsBody Body => TryResolveBody() ? body : default;

        private void Awake()
        {
            if (pose == null)
                pose = GetComponentInParent<PhysicsPose>();
        }

        private void OnEnable()
        {
            TryResolveBody();
            PhysicsStepper2D.BeforeSimulate += CacheVelocity;
            PhysicsStepper2D.AfterSimulate += ReadWallContacts;
        }

        private void OnDisable()
        {
            PhysicsStepper2D.BeforeSimulate -= CacheVelocity;
            PhysicsStepper2D.AfterSimulate -= ReadWallContacts;
            body = default;
        }

        /// <summary>Called by a bullet when it hits this receiver.</summary>
        public void ReportBulletHit(Vector2 point, Vector2 normalIntoReceiver, Vector2 bulletVelocity, float damage = 0f,
            GameObject instigator = null)
        {
            Vector2 receiverVelocity = body.isValid ? body.linearVelocity : Vector2.zero;
            Raise(new ImpactInfo(ImpactSource.Bullet, point, normalIntoReceiver, bulletVelocity - receiverVelocity, damage, instigator));
        }

        /// <summary>Called by splash damage that reaches this receiver; <paramref name="directionFromCentre"/> points away from the blast.</summary>
        public void ReportAreaHit(Vector2 point, Vector2 directionFromCentre, float damage, GameObject instigator)
        {
            Raise(new ImpactInfo(ImpactSource.Explosion, point, directionFromCentre, Vector2.zero, damage, instigator));
        }

        // The pose may create its body after this component enables, so resolve it lazily.
        private bool TryResolveBody()
        {
            if (!body.isValid)
                body = pose != null ? pose.body : default;

            return body.isValid;
        }

        // Contact begin events carry no speed and the solver has already changed velocities by then, so keep the pre-step one.
        private void CacheVelocity()
        {
            preStepVelocity = TryResolveBody() ? body.linearVelocity : Vector2.zero;
        }

        private void ReadWallContacts()
        {
            if (!TryResolveBody())
                return;

            reportedThisStep.Clear();
            foreach (PhysicsEvents.ContactBeginEvent begin in PhysicsStepper2D.World.contactBeginEvents)
            {
                if (!begin.shapeA.isValid || !begin.shapeB.isValid)
                    continue;

                PhysicsBody bodyA = begin.shapeA.body;
                PhysicsBody bodyB = begin.shapeB.body;
                bool isA = bodyA == body;
                if (!isA && bodyB != body)
                    continue;

                PhysicsBody other = isA ? bodyB : bodyA;

                // Begin events are per shape pair; report each touching body once per step.
                if (IsReported(other))
                    continue;

                // Projectiles report themselves through ReportBulletHit.
                Transform otherTransform = other.transformObject;
                if (otherTransform != null && otherTransform.GetComponentInParent<IProjectile>() != null)
                    continue;

                if (!PhysicsContacts2D.TryGetFirstPoint(begin, out Vector2 point, out Vector2 normalAToB))
                    continue;

                // The manifold normal points from shape A to shape B.
                Vector2 normalIntoReceiver = isA ? normalAToB : -normalAToB;
                Vector2 velocity = other.linearVelocity - preStepVelocity;
                if (velocity.magnitude < minWallSpeed)
                    continue;

                reportedThisStep.Add(other);
                float otherMass = other.type == PhysicsBody.BodyType.Dynamic ? other.mass : 0f;
                Raise(new ImpactInfo(SourceOf(otherTransform), point, normalIntoReceiver, velocity, 0f, null, otherMass, body.mass));
            }
        }

        // A receiver sits on or under its body's pose, so look both ways from the other body's transform.
        private static ImpactSource SourceOf(Transform other)
        {
            if (other == null)
                return ImpactSource.Wall;
            return other.GetComponentInParent<ImpactReceiver>() != null || other.GetComponentInChildren<ImpactReceiver>() != null
                ? ImpactSource.Ship
                : ImpactSource.Wall;
        }

        private bool IsReported(PhysicsBody other)
        {
            foreach (PhysicsBody reported in reportedThisStep)
            {
                if (reported == other)
                    return true;
            }

            return false;
        }

        private void Raise(in ImpactInfo info)
        {
            Impacted?.Invoke(info);
            onImpact.Invoke(info);
        }
    }
}
