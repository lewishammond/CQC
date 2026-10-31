using System.Collections;
using CQC.Game.Physics;
using CQC.Game.Ship;
using NUnit.Framework;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.TestTools;

namespace CQC.Game.PowerUps.Tests
{
    public sealed class PowerUpSpawnerTests
    {
        private const float EffectSeconds = 0.4f;
        private const float RespawnSeconds = 0.8f;

        private GameObject m_Spawner;
        private GameObject m_ShipA;
        private GameObject m_ShipB;
        private StatBuffEffect m_Effect;
        private ShipMovementProfile m_Profile;

        [SetUp]
        public void SetUp()
        {
            m_Profile = ScriptableObject.CreateInstance<ShipMovementProfile>();
            m_Effect = ScriptableObject.CreateInstance<StatBuffEffect>();
            m_Effect.SetForTests(EffectSeconds, RepickupPolicy.Refresh);
            m_Effect.SetModifiersForTests(new StatBuffEffect.Modifier(ShipStat.TopSpeed, 0f, 1.5f));
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(m_Spawner);
            Object.Destroy(m_ShipA);
            Object.Destroy(m_ShipB);
            Object.Destroy(m_Effect);
            Object.Destroy(m_Profile);
        }

        private PowerUpSpawner CreateSpawner()
        {
            m_Spawner = new GameObject("Spawner");
            var spawner = m_Spawner.AddComponent<PowerUpSpawner>();
            spawner.Effect = m_Effect;
            spawner.RespawnSeconds = RespawnSeconds;
            return spawner;
        }

        // A ship with a body to touch the spawner with, the buff hooks, and real movement for its top speed.
        private GameObject CreateShip(string shipName, Vector2 position)
        {
            var ship = new GameObject(shipName);
            ship.SetActive(false);
            ship.transform.position = position;
            var pose = ship.AddComponent<PhysicsPose>();
            var area = ship.AddComponent<PhysicsAreaCircle>();
            ship.AddComponent<ShipStatModifiers>();
            ship.AddComponent<ShipPowerUps>();
            ship.AddComponent<ShipMovement>().SetMovementProfile(m_Profile);
            ship.SetActive(true);

            PhysicsBodyDefinition body = PhysicsDefaults2D.DynamicBodyDefinition;
            body.gravityScale = 0f;
            pose.definition = body;
            pose.ApplyDefinition();
            area.definition = PhysicsDefaults2D.ShapeDefinition;
            area.ApplyDefinition();
            area.geometry = CircleGeometry.Create(0.5f);
            area.ApplyGeometry();
            Move(ship, position);
            return ship;
        }

        private static void Move(GameObject ship, Vector2 position) => ship.GetComponent<ShipMovement>().Teleport(position, 0f);

        private static IEnumerator Steps(int count)
        {
            for (int i = 0; i < count; i++)
                yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator FirstShipGetsTheEffect_SecondGetsNothingWhileRecharging_ThenReadyAgain()
        {
            var spawner = CreateSpawner();
            m_ShipA = CreateShip("Ship A", new Vector2(40f, 0f));
            m_ShipB = CreateShip("Ship B", new Vector2(-40f, 0f));
            var a = m_ShipA.GetComponent<ShipPowerUps>();
            var b = m_ShipB.GetComponent<ShipPowerUps>();
            IShipKinematics kinematicsA = m_ShipA.GetComponent<ShipMovement>();
            float baseTopSpeed = kinematicsA.TopSpeed;
            Assert.That(baseTopSpeed, Is.GreaterThan(0f));
            yield return Steps(2);
            Assert.That(spawner.State, Is.EqualTo(PowerUpSpawnerState.Ready));

            // Ship A flies in and collects it.
            Move(m_ShipA, Vector2.zero);
            yield return Steps(2);
            Assert.That(a.IsActive(m_Effect), Is.True, "the first ship in range gets the effect");
            Assert.That(spawner.State, Is.EqualTo(PowerUpSpawnerState.Recharging));
            Assert.That(kinematicsA.TopSpeed, Is.EqualTo(baseTopSpeed * 1.5f).Within(1e-3f), "top speed rises");

            // Ship B arrives while it recharges and gets nothing.
            Move(m_ShipA, new Vector2(40f, 0f));
            Move(m_ShipB, Vector2.zero);
            yield return Steps(2);
            Assert.That(b.IsActive(m_Effect), Is.False, "nothing to collect while recharging");

            // The effect wears off before the spawner is back.
            yield return new WaitForSeconds(EffectSeconds + 0.1f);
            Assert.That(a.IsActive(m_Effect), Is.False);
            Assert.That(kinematicsA.TopSpeed, Is.EqualTo(baseTopSpeed).Within(1e-3f), "top speed returns to normal");

            yield return new WaitUntil(() => spawner.State == PowerUpSpawnerState.Ready);
            Assert.That(spawner.Recharge01, Is.EqualTo(1f));

            // Ship B flies out and back in, and collects it this time.
            Move(m_ShipB, new Vector2(-40f, 0f));
            yield return Steps(2);
            Move(m_ShipB, Vector2.zero);
            yield return Steps(2);
            Assert.That(b.IsActive(m_Effect), Is.True);
        }

        [UnityTest]
        public IEnumerator Spawner_IsReadyAgainAfterRespawnSeconds()
        {
            var spawner = CreateSpawner();
            m_ShipA = CreateShip("Ship A", Vector2.zero);

            yield return new WaitUntil(() => spawner.State == PowerUpSpawnerState.Recharging);
            float collectedAt = Time.time;
            yield return new WaitUntil(() => spawner.State == PowerUpSpawnerState.Ready);

            Assert.That(Time.time - collectedAt, Is.EqualTo(RespawnSeconds).Within(0.1f));
        }
    }
}
