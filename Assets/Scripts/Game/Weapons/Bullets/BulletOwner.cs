using System.Collections.Generic;
using CQC.Game.Physics;
using Unity.Scripting.LifecycleManagement;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Weapons
{
    /// <summary>The ship that fired a bullet, and the negative contact group that its bullets share while they leave it.</summary>
    public readonly struct BulletOwner
    {
        public readonly PhysicsBody Body;
        public readonly int CollisionGroup;

        /// <summary>The ship credited with the bullet's hits; null when unknown.</summary>
        public readonly GameObject Instigator;

        public BulletOwner(PhysicsBody body, int collisionGroup, GameObject instigator = null)
        {
            Body = body;
            CollisionGroup = collisionGroup;
            Instigator = instigator;
        }
    }

    [AutoStaticsCleanup]
    internal static partial class BulletCollisionGroups
    {
        private static readonly Dictionary<Transform, int> s_Groups = new();

        internal static int Assign(Transform ownerRoot)
        {
            if (s_Groups.TryGetValue(ownerRoot, out int group))
                return group;

            group = PhysicsContactGroups.CreateNoContactGroup();
            s_Groups.Add(ownerRoot, group);

            foreach (PhysicsArea area in ownerRoot.GetComponentsInChildren<PhysicsArea>(true))
                PhysicsContactGroups.SetGroup(area, group);

            return group;
        }
    }
}
