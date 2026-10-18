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
        Ship
    }

    /// <summary>One impact on an <see cref="ImpactReceiver"/>.</summary>
    public readonly struct ImpactInfo
    {
        public ImpactInfo(ImpactSource source, Vector2 point, Vector2 normal, Vector2 velocity)
        {
            Source = source;
            Point = point;
            Normal = normal;
            Velocity = velocity;
        }

        public ImpactSource Source { get; }

        /// <summary>World position of the impact.</summary>
        public Vector2 Point { get; }

        /// <summary>Unit direction pointing from the impacting object into the receiver.</summary>
        public Vector2 Normal { get; }

        /// <summary>Velocity of the impacting object relative to the receiver.</summary>
        public Vector2 Velocity { get; }

        public float Speed => Velocity.magnitude;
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
        public void ReportBulletHit(Vector2 point, Vector2 normalIntoReceiver, Vector2 bulletVelocity)
        {
            Vector2 receiverVelocity = body.isValid ? body.linearVelocity : Vector2.zero;
            Raise(new ImpactInfo(ImpactSource.Bullet, point, normalIntoReceiver, bulletVelocity - receiverVelocity));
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
                Raise(new ImpactInfo(SourceOf(otherTransform), point, normalIntoReceiver, velocity));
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
