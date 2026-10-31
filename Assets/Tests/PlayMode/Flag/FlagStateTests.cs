#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using CQC.Game.Physics;
using CQC.Game.Ship;
using NUnit.Framework;
using Unity.U2D.Physics;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace CQC.Game.Props.CTF.Tests
{
    public sealed class FlagStateTests
    {
        private const string FlagPrefabPath = "Assets/Prefabs/Props/Flag/Flag.prefab";
        private const float ReturnSeconds = 0.4f;
        private static readonly Vector2 BasePosition = Vector2.zero;
        private static readonly Vector2 FarAway = new(60f, 0f);

        private GameObject m_Flag;
        private GameObject m_ShipA;
        private GameObject m_ShipB;
        private ShipMovementProfile m_Profile;
        private FlagState m_State;
        private PhysicsArea m_FlagArea;

        [SetUp]
        public void SetUp() {
            m_Profile = ScriptableObject.CreateInstance<ShipMovementProfile>();
        }

        [TearDown]
        public void TearDown() {
            UnityEngine.Object.Destroy(m_Flag);
            UnityEngine.Object.Destroy(m_ShipA);
            UnityEngine.Object.Destroy(m_ShipB);
            UnityEngine.Object.Destroy(m_Profile);
        }

        private void CreateFlag() {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FlagPrefabPath);
            Assert.IsNotNull(prefab, $"No flag prefab at {FlagPrefabPath}.");
            m_Flag = UnityEngine.Object.Instantiate(prefab, BasePosition, Quaternion.identity);
            m_State = m_Flag.GetComponent<FlagState>();
            m_FlagArea = m_Flag.GetComponent<PhysicsArea>();
            typeof(FlagState).GetField("returnTime", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(m_State, ReturnSeconds);
        }

        private GameObject CreateShip(string shipName, Vector2 position) {
            var ship = new GameObject(shipName);
            ship.SetActive(false);
            ship.transform.position = position;
            var pose = ship.AddComponent<PhysicsPose>();
            var area = ship.AddComponent<PhysicsAreaCircle>();
            ship.AddComponent<ShipLifecycle>();
            ship.AddComponent<ShipMovement>().SetMovementProfile(m_Profile);
            ship.SetActive(true);

            PhysicsBodyDefinition body = PhysicsDefaults2D.DynamicBodyDefinition;
            body.gravityScale = 0f;
            pose.definition = body;
            pose.ApplyDefinition();
            PhysicsShapeDefinition shape = PhysicsDefaults2D.ShapeDefinition;
            shape.triggerEvents = true; // As on the ship prefab: triggers only report shapes that have this on too.
            shape.contactEvents = true;
            area.definition = shape;
            area.ApplyDefinition();
            area.geometry = CircleGeometry.Create(0.5f);
            area.ApplyGeometry();
            ship.GetComponent<ShipMovement>().Teleport(position, 0f);
            return ship;
        }

        private static void Move(GameObject ship, Vector2 position) => ship.GetComponent<ShipMovement>().Teleport(position, 0f);

        // ShipLifecycle only dies through its health, so raise the death event the way it does.
        private static void KillShip(GameObject ship) {
            var lifecycle = ship.GetComponent<ShipLifecycle>();
            var died = (Action<ShipLifecycle, ShipDamage>)typeof(ShipLifecycle)
                .GetField("Died", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(lifecycle);
            died?.Invoke(lifecycle, default);
        }

        private bool FlagIsTrigger => m_FlagArea.activeDefinition.isTrigger;

        private static IEnumerator Steps(int count) {
            for (int i = 0; i < count; i++)
                yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator FlagStartsAtBase_AsATrigger_WithNoTimer() {
            CreateFlag();
            yield return Steps(3);

            Assert.AreEqual(FlagPhase.AtBase, m_State.Phase);
            Assert.IsTrue(FlagIsTrigger);
            Assert.IsNull(m_State.Carrier);

            // No timer at base: it stays put for much longer than the return time.
            yield return new WaitForSeconds(ReturnSeconds * 2f);
            Assert.AreEqual(FlagPhase.AtBase, m_State.Phase);
        }

        [UnityTest]
        public IEnumerator ShipTouchingTheBaseTrigger_PicksUpTheFlag_AndItBecomesSolid() {
            CreateFlag();
            m_ShipA = CreateShip("Ship A", FarAway);
            yield return Steps(3);

            Move(m_ShipA, BasePosition);
            yield return Steps(5);

            Assert.AreEqual(FlagPhase.Carried, m_State.Phase);
            Assert.AreSame(m_ShipA.GetComponent<ShipMovement>(), m_State.Carrier);
            Assert.IsFalse(FlagIsTrigger);
        }

        [UnityTest]
        public IEnumerator CarrierDying_DropsTheFlagAsATrigger() {
            CreateFlag();
            m_ShipA = CreateShip("Ship A", FarAway);
            yield return Steps(3);
            m_State.Pickup(m_ShipA.GetComponent<ShipMovement>());
            Assert.AreEqual(FlagPhase.Carried, m_State.Phase);

            KillShip(m_ShipA);
            yield return Steps(2);

            Assert.AreEqual(FlagPhase.Dropped, m_State.Phase);
            Assert.IsNull(m_State.Carrier);
            Assert.IsTrue(FlagIsTrigger);
        }

        [UnityTest]
        public IEnumerator DroppedFlag_ReturnsToBase_AfterTheReturnTime() {
            CreateFlag();
            m_ShipA = CreateShip("Ship A", FarAway);
            yield return Steps(3);
            m_State.Pickup(m_ShipA.GetComponent<ShipMovement>());
            yield return Steps(2);
            m_State.Drop();
            Assert.AreEqual(FlagPhase.Dropped, m_State.Phase);

            yield return new WaitForSeconds(ReturnSeconds * 0.5f);
            Assert.AreEqual(FlagPhase.Dropped, m_State.Phase, "The flag returned before its timer ran out.");

            yield return new WaitForSeconds(ReturnSeconds);
            Assert.AreEqual(FlagPhase.AtBase, m_State.Phase);
            Assert.IsTrue(FlagIsTrigger);
        }

        [UnityTest]
        public IEnumerator DroppedFlag_CanBePickedUpByAShipTouchingIt() {
            CreateFlag();
            m_ShipA = CreateShip("Ship A", FarAway);
            m_ShipB = CreateShip("Ship B", FarAway + Vector2.up * 20f);
            yield return Steps(3);
            m_State.Pickup(m_ShipA.GetComponent<ShipMovement>());
            yield return Steps(2);
            m_State.Drop();
            yield return Steps(2);

            // The dropped flag stays where it was let go; a second ship flies into it.
            Move(m_ShipB, m_Flag.transform.position);
            yield return Steps(5);

            Assert.AreEqual(FlagPhase.Carried, m_State.Phase);
            Assert.AreSame(m_ShipB.GetComponent<ShipMovement>(), m_State.Carrier);
        }

        [UnityTest]
        public IEnumerator ShipHittingTheCarriedFlag_TakesItFromTheCarrier() {
            CreateFlag();
            m_ShipA = CreateShip("Ship A", FarAway);
            m_ShipB = CreateShip("Ship B", FarAway + Vector2.up * 20f);
            yield return Steps(3);
            m_State.Pickup(m_ShipA.GetComponent<ShipMovement>());
            yield return Steps(30);
            Assert.AreEqual(FlagPhase.Carried, m_State.Phase);

            Move(m_ShipB, m_Flag.transform.position);
            yield return Steps(5);

            Assert.AreEqual(FlagPhase.Carried, m_State.Phase);
            Assert.AreSame(m_ShipB.GetComponent<ShipMovement>(), m_State.Carrier);
        }

        [UnityTest]
        public IEnumerator CarrierTouchingItsOwnFlag_DoesNotRetakeIt() {
            CreateFlag();
            m_ShipA = CreateShip("Ship A", FarAway);
            yield return Steps(3);
            ShipMovement carrier = m_ShipA.GetComponent<ShipMovement>();
            m_State.Pickup(carrier);
            yield return Steps(30);
            FlagPhase before = m_State.Phase;

            Move(m_ShipA, m_Flag.transform.position);
            yield return Steps(5);

            Assert.AreEqual(before, m_State.Phase);
            Assert.AreSame(carrier, m_State.Carrier);
        }
    }
}
#endif
