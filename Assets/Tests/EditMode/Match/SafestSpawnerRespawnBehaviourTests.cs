using System.Collections.Generic;
using CQC.Game.MatchSpawning;
using CQC.Game.Ship;
using NUnit.Framework;
using UnityEngine;
using Spawner = CQC.Game.ShipSpawner.ShipSpawner;

namespace CQC.Game.Match.Tests
{
    public sealed class SafestSpawnerRespawnBehaviourTests
    {
        private readonly List<GameObject> m_Objects = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in m_Objects)
                Object.DestroyImmediate(go);
            m_Objects.Clear();
        }

        private Spawner AddSpawner(Vector2 position)
        {
            var go = new GameObject("Spawner");
            m_Objects.Add(go);
            go.transform.position = position;
            return go.AddComponent<Spawner>();
        }

        // Noses point along transform.up.
        private ShipMovement AddShip(Vector2 position, float headingDegrees = 0f)
        {
            var go = new GameObject("Ship");
            m_Objects.Add(go);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, headingDegrees));
            return go.AddComponent<ShipMovement>();
        }

        private static RespawnRequest Request(IReadOnlyList<ShipMovement> ships, IReadOnlyList<Spawner> spawners,
            GameObject victim = null) => new(1, null, victim, ShipOwner.NoOwner, ships, spawners);

        [Test]
        public void Plan_RespawnsAfterTheGivenDelay()
        {
            var behaviour = new SafestSpawnerRespawnBehaviour(() => 4f);

            RespawnPlan plan = behaviour.Plan(Request(null, null));

            Assert.That(plan.WillRespawn, Is.True);
            Assert.That(plan.DelaySeconds, Is.EqualTo(4f));
        }

        [Test]
        public void Plan_ZeroDelayIsInstant()
        {
            RespawnPlan plan = new SafestSpawnerRespawnBehaviour(() => 0f).Plan(Request(null, null));

            Assert.That(plan.WillRespawn, Is.True);
            Assert.That(plan.DelaySeconds, Is.Zero);
        }

        [Test]
        public void NoRespawn_NeverRespawns()
        {
            Assert.That(new NoRespawnBehaviour().Plan(Request(null, null)).WillRespawn, Is.False);
        }

        [Test]
        public void TrySelectPoint_AvoidsTheSpawnerNearestAnEnemy()
        {
            var near = AddSpawner(new Vector2(0f, 0f));
            var far = AddSpawner(new Vector2(40f, 0f));
            var enemy = AddShip(new Vector2(3f, 0f), 180f);

            bool found = new SafestSpawnerRespawnBehaviour(() => 3f)
                .TrySelectPoint(Request(new[] { enemy }, new[] { near, far }), out RespawnPoint point);

            Assert.That(found, Is.True);
            Assert.That(point.Position, Is.EqualTo(far.Position));
        }

        [Test]
        public void TrySelectPoint_AvoidsTheSpawnerAnEnemyIsAimingAt()
        {
            var above = AddSpawner(new Vector2(0f, 10f));
            var below = AddSpawner(new Vector2(0f, -10f));
            var enemy = AddShip(Vector2.zero, 0f); // Nose up, at the spawner above.

            new SafestSpawnerRespawnBehaviour(() => 3f)
                .TrySelectPoint(Request(new[] { enemy }, new[] { above, below }), out RespawnPoint point);

            Assert.That(point.Position, Is.EqualTo(below.Position));
        }

        [Test]
        public void TrySelectPoint_SkipsASpawnerWithAShipOnIt()
        {
            var crowded = AddSpawner(new Vector2(0f, 0f));
            var open = AddSpawner(new Vector2(6f, 0f));
            var parked = AddShip(new Vector2(0.5f, 0f), 180f); // Faces away from the open spawner.
            var threat = AddShip(new Vector2(14f, 0f), 90f); // Nearer the open spawner and aiming at it.

            new SafestSpawnerRespawnBehaviour(() => 3f)
                .TrySelectPoint(Request(new[] { parked, threat }, new[] { crowded, open }), out RespawnPoint point);

            Assert.That(point.Position, Is.EqualTo(open.Position));
        }

        [Test]
        public void TrySelectPoint_SkipsASpawnerAnotherShipIsAboutToRespawnAt()
        {
            var reserved = AddSpawner(new Vector2(0f, 0f));
            var open = AddSpawner(new Vector2(6f, 0f));
            var threat = AddShip(new Vector2(14f, 0f), 90f); // Makes the open spawner the more dangerous one.

            var request = new RespawnRequest(1, null, null, ShipOwner.NoOwner, new[] { threat },
                new[] { reserved, open }, new[] { reserved.Position });
            new SafestSpawnerRespawnBehaviour(() => 3f).TrySelectPoint(request, out RespawnPoint point);

            Assert.That(point.Position, Is.EqualTo(open.Position));
        }

        [Test]
        public void TrySelectPoint_IgnoresTheDeadShipItself()
        {
            var a = AddSpawner(new Vector2(0f, 0f));
            var b = AddSpawner(new Vector2(40f, 0f));
            var victim = AddShip(new Vector2(0.5f, 0f));
            var enemy = AddShip(new Vector2(20f, 0f), 270f); // Midway, aiming at b; only the wreck makes a look worse.

            new SafestSpawnerRespawnBehaviour(() => 3f)
                .TrySelectPoint(Request(new[] { victim, enemy }, new[] { a, b }, victim.gameObject), out RespawnPoint point);

            Assert.That(point.Position, Is.EqualTo(a.Position));
        }

        [Test]
        public void TrySelectPoint_FalseWithoutSpawners()
        {
            bool found = new SafestSpawnerRespawnBehaviour(() => 3f)
                .TrySelectPoint(Request(null, new Spawner[0]), out _);

            Assert.That(found, Is.False);
        }
    }
}
