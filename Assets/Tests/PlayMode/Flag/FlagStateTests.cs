#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using System.Collections.Generic;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Physics;
using CQC.Game.Ship;
using CQC.Game.Teams;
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
        private const string FlagBasePrefabPath = "Assets/Prefabs/Props/Flag/FlagBase.prefab";
        private const float BaseRadius = 4f;
        private const float Cooldown = 0.5f;
        private static readonly Vector2 BaseAPosition = new(-30f, 0f);
        private static readonly Vector2 BaseBPosition = new(30f, 0f);
        private const float ReturnSeconds = 0.4f;
        private static readonly Vector2 BasePosition = Vector2.zero;
        private static readonly Vector2 FarAway = new(60f, 0f);

        private GameObject m_Flag;
        private GameObject m_ShipA;
        private GameObject m_ShipB;
        private ShipMovementProfile m_Profile;
        private FlagState m_State;
        private PhysicsArea m_FlagArea;
        private FlagBase m_BaseA;
        private FlagBase m_BaseB;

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
            // Bases register themselves statically, so remove them now rather than at the end of the frame.
            if (m_BaseA != null)
                UnityEngine.Object.DestroyImmediate(m_BaseA.gameObject);
            if (m_BaseB != null)
                UnityEngine.Object.DestroyImmediate(m_BaseB.gameObject);
            FlagBase.ClearConfiguration();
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

        // ---------------------------------------------------------------- Flag bases and captures

        private static FlagBase CreateBase(TeamId team, Vector2 position) {
            var prefab = AssetDatabase.LoadAssetAtPath<FlagBase>(FlagBasePrefabPath);
            Assert.IsNotNull(prefab, $"No flag base prefab at {FlagBasePrefabPath}.");
            FlagBase flagBase = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
            flagBase.Setup(team, BaseRadius);
            return flagBase;
        }

        private GameObject CreateTeamShip(string shipName, TeamId team, Vector2 position) {
            GameObject ship = CreateShip(shipName, position);
            ShipTeam.Assign(ship, team);
            return ship;
        }

        // Two bases with the given timings, as a game mode sets them, with play already started.
        private IEnumerator CreateBasesInPlay(float firstSpawnDelay = 0f, float cooldown = Cooldown) {
            FlagBase.Configure(firstSpawnDelay, cooldown);
            FlagBase.BeginInitialSpawn();
            m_BaseA = CreateBase(TeamId.A, BaseAPosition);
            m_BaseB = CreateBase(TeamId.B, BaseBPosition);
            yield return Steps(3);
            yield return new WaitForSeconds(firstSpawnDelay);
            yield return Steps(3);
        }

        private static ShipMovement MovementOf(GameObject ship) => ship.GetComponent<ShipMovement>();

        [UnityTest]
        public IEnumerator Bases_SpawnTheirTeamsFlags_AtHome() {
            yield return CreateBasesInPlay();

            Assert.IsNotNull(m_BaseA.Flag);
            Assert.IsNotNull(m_BaseB.Flag);
            Assert.AreEqual(TeamId.A, m_BaseA.Flag.DefendingTeam);
            Assert.AreEqual(TeamId.B, m_BaseB.Flag.DefendingTeam);
            Assert.IsTrue(m_BaseA.Flag.IsHome);
            Assert.IsTrue(m_BaseB.Flag.IsHome);
            Assert.AreEqual(BaseAPosition, m_BaseA.Flag.BasePosition);
        }

        [UnityTest]
        public IEnumerator CarrierEnteringItsOwnBase_WithItsFlagHome_Captures_ThenTheFlagRespawnsAfterTheCooldown() {
            yield return CreateBasesInPlay();
            m_ShipA = CreateTeamShip("Ship A", TeamId.A, new Vector2(0f, 20f));
            yield return Steps(3);
            FlagState enemyFlag = m_BaseB.Flag;
            ShipMovement capturedBy = null;
            enemyFlag.Captured += (_, by) => capturedBy = by;
            enemyFlag.Pickup(MovementOf(m_ShipA));
            yield return Steps(2);

            Move(m_ShipA, BaseAPosition);
            yield return Steps(3);

            Assert.AreSame(MovementOf(m_ShipA), capturedBy);
            Assert.AreEqual(FlagPhase.Respawning, enemyFlag.Phase);
            Assert.IsNull(enemyFlag.Carrier);
            Assert.IsFalse(enemyFlag.GetComponent<FlagTrigger>().IsCollidable, "A respawning flag has no collider.");
            Assert.IsTrue(m_BaseB.IsCountingDown);

            yield return new WaitForSeconds(Cooldown * 0.5f);
            Assert.AreEqual(FlagPhase.Respawning, enemyFlag.Phase, "The flag respawned before its cooldown ran out.");

            yield return new WaitForSeconds(Cooldown);
            Assert.AreEqual(FlagPhase.AtBase, enemyFlag.Phase);
            Assert.IsTrue(enemyFlag.GetComponent<FlagTrigger>().IsCollidable);
            Assert.That(Vector2.Distance(BaseBPosition, enemyFlag.transform.position), Is.LessThan(0.01f));
        }

        [UnityTest]
        public IEnumerator CarrierInItsBase_WithItsOwnFlagAway_DoesNotCapture_UntilItsFlagReturns() {
            yield return CreateBasesInPlay();
            m_ShipA = CreateTeamShip("Ship A", TeamId.A, new Vector2(0f, 20f));
            m_ShipB = CreateTeamShip("Ship B", TeamId.B, new Vector2(0f, -20f));
            yield return Steps(3);
            FlagState ownFlag = m_BaseA.Flag;
            FlagState enemyFlag = m_BaseB.Flag;
            int captures = 0;
            enemyFlag.Captured += (_, _) => captures++;
            ownFlag.Pickup(MovementOf(m_ShipB));
            enemyFlag.Pickup(MovementOf(m_ShipA));
            yield return Steps(2);

            Move(m_ShipA, BaseAPosition);
            yield return Steps(10);
            Assert.AreEqual(0, captures, "Scored while the team's own flag was away.");
            Assert.AreEqual(FlagPhase.Carried, enemyFlag.Phase);

            // The tow spring can drag the teleported ship about, so put it back in the base before its flag returns.
            Move(m_ShipA, BaseAPosition);
            yield return Steps(1);
            Assert.AreEqual(0, captures, "Scored while the team's own flag was away.");

            // The waiting carrier scores the moment its own flag is home again.
            ownFlag.ReturnToBase();
            Assert.AreEqual(1, captures);
            Assert.AreEqual(FlagPhase.Respawning, enemyFlag.Phase);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CarrierOfTheOtherTeam_DoesNotScoreInThisBase() {
            yield return CreateBasesInPlay();
            m_ShipB = CreateTeamShip("Ship B", TeamId.B, new Vector2(0f, -20f));
            yield return Steps(3);
            FlagState flagA = m_BaseA.Flag;
            flagA.Pickup(MovementOf(m_ShipB));
            yield return Steps(2);

            // Ship B brings team A's flag back to team A's base: nobody scores, the flag is still carried.
            Move(m_ShipB, BaseAPosition);
            yield return Steps(5);

            Assert.AreEqual(FlagPhase.Carried, flagA.Phase);
        }

        [UnityTest]
        public IEnumerator RespawningFlag_CannotBeTouched() {
            yield return CreateBasesInPlay(cooldown: 2f);
            m_ShipA = CreateTeamShip("Ship A", TeamId.A, new Vector2(0f, 20f));
            yield return Steps(3);
            FlagState enemyFlag = m_BaseB.Flag;
            enemyFlag.Pickup(MovementOf(m_ShipA));
            yield return Steps(2);
            Move(m_ShipA, BaseAPosition);
            yield return Steps(3);
            Assert.AreEqual(FlagPhase.Respawning, enemyFlag.Phase);

            // The scorer races to the enemy base while the flag is still hidden there.
            Move(m_ShipA, BaseBPosition);
            yield return Steps(5);
            enemyFlag.Pickup(MovementOf(m_ShipA));
            yield return Steps(2);

            Assert.AreEqual(FlagPhase.Respawning, enemyFlag.Phase);
            Assert.IsNull(enemyFlag.Carrier);
        }

        [UnityTest]
        public IEnumerator WithAModeBound_FlagsStayHidden_UntilTheFirstSpawnDelayAfterPlayStarts() {
            const float firstDelay = 0.5f;
            FlagBase.Configure(firstDelay, Cooldown);
            m_BaseA = CreateBase(TeamId.A, BaseAPosition);
            m_BaseB = CreateBase(TeamId.B, BaseBPosition);
            yield return Steps(3);

            // Before play begins the bases wait, however long the intro takes.
            yield return new WaitForSeconds(firstDelay * 2f);
            Assert.AreEqual(FlagPhase.Respawning, m_BaseA.Flag.Phase);
            Assert.AreEqual(FlagPhase.Respawning, m_BaseB.Flag.Phase);
            Assert.IsFalse(m_BaseA.IsCountingDown);

            FlagBase.BeginInitialSpawn();
            yield return new WaitForSeconds(firstDelay * 0.5f);
            Assert.AreEqual(FlagPhase.Respawning, m_BaseA.Flag.Phase, "The flag spawned before the first spawn delay.");

            yield return new WaitForSeconds(firstDelay);
            Assert.AreEqual(FlagPhase.AtBase, m_BaseA.Flag.Phase);
            Assert.AreEqual(FlagPhase.AtBase, m_BaseB.Flag.Phase);
        }

        [UnityTest]
        public IEnumerator WithoutAMode_BasesUseTheirSerializedTimings_AndSpawnOnStart() {
            m_BaseA = CreateBase(TeamId.A, BaseAPosition);
            typeof(FlagBase).GetField("defaultFirstSpawnDelay", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(m_BaseA, 0.3f);
            yield return Steps(3);
            Assert.AreEqual(FlagPhase.Respawning, m_BaseA.Flag.Phase);

            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(FlagPhase.AtBase, m_BaseA.Flag.Phase);
        }

        [Test]
        public void FlagSpawnTimingRule_SettingsChangeBothTimers() {
            var rule = new FlagSpawnTimingRule();
            var settings = new List<RuleSetting>();
            rule.GetSettings(settings);
            settings.Find(s => s.Id == FlagSpawnTimingRule.FirstSpawnSettingId).Value = 10f;
            settings.Find(s => s.Id == FlagSpawnTimingRule.RespawnSettingId).Value = 3f;

            rule.Bind(null);
            var flagBase = new GameObject("Base").AddComponent<FlagBase>();
            try {
                Assert.IsTrue(FlagBase.IsConfigured);
                Assert.AreEqual(10f, flagBase.FirstSpawnDelay);
                Assert.AreEqual(3f, flagBase.RespawnCooldown);
            }
            finally {
                rule.Unbind(null);
                UnityEngine.Object.DestroyImmediate(flagBase.gameObject);
            }
            Assert.IsFalse(FlagBase.IsConfigured);
        }

        [UnityTest]
        public IEnumerator DefenderTouchingItsDroppedFlag_ReturnsItToBase() {
            yield return CreateBasesInPlay();
            m_ShipA = CreateTeamShip("Ship A", TeamId.A, new Vector2(0f, 20f));
            m_ShipB = CreateTeamShip("Ship B", TeamId.B, new Vector2(0f, -20f));
            yield return Steps(3);
            FlagState flagA = m_BaseA.Flag;
            flagA.Pickup(MovementOf(m_ShipB));
            yield return Steps(5);
            flagA.Drop();
            yield return Steps(2);
            Assert.AreEqual(FlagPhase.Dropped, flagA.Phase);

            Move(m_ShipA, flagA.transform.position);
            yield return Steps(5);

            Assert.AreEqual(FlagPhase.AtBase, flagA.Phase);
            Assert.That(Vector2.Distance(BaseAPosition, flagA.transform.position), Is.LessThan(0.01f));
        }
    }
}
#endif
