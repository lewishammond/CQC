using System.Collections.Generic;
using CQC.Game.Physics;
using Unity.Collections;
using Unity.Scripting.LifecycleManagement;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Weapons
{
    /// <summary>Deals <see cref="AreaDamageData"/> splash damage to every <see cref="ImpactReceiver"/> around an impact point.</summary>
    [AutoStaticsCleanup]
    public static partial class AreaDamage
    {
        private static readonly List<ImpactReceiver> s_Hit = new();

        /// <param name="centre">Where the splash happens.</param>
        /// <param name="instigator">Who caused it, reported with each hit.</param>
        /// <param name="ownerBody">The shooter's body, skipped unless <see cref="AreaDamageData.damagesOwner"/>.</param>
        /// <param name="directHit">The body the shot struck, which already took the direct hit (and never blocks line of sight).</param>
        public static void Apply(AreaDamageData data, Vector2 centre, GameObject instigator, PhysicsBody ownerBody, PhysicsBody directHit)
        {
            if (data == null || !data.IsEnabled)
                return;

            PhysicsWorld world = PhysicsStepper2D.World;
            var geometry = new CircleGeometry { center = centre, radius = data.radius };
            s_Hit.Clear();

            using (var results = world.OverlapGeometry(geometry, PhysicsQuery.QueryFilter.defaultFilter, Allocator.Temp))
            {
                for (int i = 0; i < results.Length; i++)
                {
                    PhysicsBody body = results[i].shape.body;
                    if (!body.isValid || body == directHit)
                        continue;
                    if (!data.damagesOwner && body == ownerBody)
                        continue;

                    ImpactReceiver receiver = ReceiverOf(body.transformObject);
                    if (receiver != null && !s_Hit.Contains(receiver))
                        s_Hit.Add(receiver);
                }
            }

            foreach (ImpactReceiver receiver in s_Hit)
            {
                PhysicsBody body = receiver.Body;
                Vector2 position = body.isValid ? body.position : (Vector2)receiver.transform.position;
                if (data.requireLineOfSight && PhysicsUtils.TryRaycastBetween(world, centre, position, body, directHit,
                        PhysicsQuery.QueryFilter.defaultFilter, out _))
                    continue;

                float distance = Vector2.Distance(centre, position);
                float damage = data.DamageAt(Mathf.Min(distance, data.radius));
                if (damage <= 0f)
                    continue;

                Vector2 away = distance > 1e-4f ? (position - centre) / distance : Vector2.zero;
                receiver.ReportAreaHit(position, away, damage, instigator);
            }

            s_Hit.Clear();
        }

        // A receiver sits on or under its body's pose, so look both ways from the body's transform.
        private static ImpactReceiver ReceiverOf(Transform transform)
        {
            if (transform == null)
                return null;
            ImpactReceiver receiver = transform.GetComponentInParent<ImpactReceiver>();
            return receiver != null ? receiver : transform.GetComponentInChildren<ImpactReceiver>();
        }
    }
}
