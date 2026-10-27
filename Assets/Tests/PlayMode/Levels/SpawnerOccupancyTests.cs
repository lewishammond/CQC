using System.Collections;
using CQC.Game.Physics;
using CQC.Game.ShipSpawner;
using NUnit.Framework;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.TestTools;

namespace CQC.Game.Levels.Tests
{
    public sealed class SpawnerOccupancyTests
    {
        private GameObject m_Blocker;
        private GameObject m_Spawner;

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(m_Blocker);
            Object.Destroy(m_Spawner);
        }

        [UnityTest]
        public IEnumerator SpawnerWithABodyOnIt_CannotSpawn_AndCanOnceClear()
        {
            m_Blocker = new GameObject("Blocker");
            var pose = m_Blocker.AddComponent<PhysicsPose>();
            pose.definition = PhysicsDefaults2D.DynamicBodyDefinition;
            pose.ApplyDefinition();
            var area = m_Blocker.AddComponent<PhysicsAreaCircle>();
            area.definition = PhysicsDefaults2D.ShapeDefinition;
            area.ApplyDefinition();
            area.geometry = CircleGeometry.Create(0.5f);
            area.ApplyGeometry();

            m_Spawner = new GameObject("Spawner");
            var spawner = m_Spawner.AddComponent<StartingSpawner>();
            yield return new WaitForFixedUpdate();

            Assert.IsFalse(spawner.CanSpawnNow(), "A body sits on the spawner.");

            m_Spawner.transform.position = new Vector3(20f, 0f, 0f);
            Assert.IsTrue(spawner.CanSpawnNow(), "Nothing is near the moved spawner.");
        }
    }
}
