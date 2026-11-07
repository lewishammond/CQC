#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CQC.Game.Arena;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Levels;
using CQC.Game.Physics;
using CQC.Game.Ship;
using CQC.Game.Teams;
using Game.Player;
using NUnit.Framework;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.TestTools;

namespace CQC.Game.Props.Hill.Tests
{
    /// <summary>
    /// One hill with no rotation configured (so it is live straight away) inside a 40-unit arena, and bare ships that
    /// teleport in and out. Covers who holds it, contests, and which ships don't count.
    /// </summary>
    public sealed class HillZoneTests
    {
        private const float HillRadius = 6f;
        private static readonly Vector2 Outside = new(20f, 0f);
        private static readonly Vector2 OutOfBounds = new(0f, 60f);

        private readonly List<GameObject> m_Objects = new();
        private readonly List<HillStatus> m_Statuses = new();
        private ShipMovementProfile m_Profile;
        private HillZone m_Hill;

        [SetUp]
        public void SetUp()
        {
            HillRotation.ClearConfiguration();
            m_Profile = ScriptableObject.CreateInstance<ShipMovementProfile>();

            var level = new GameObject("Level");
            m_Objects.Add(level);
            level.AddComponent<LevelRoot>();
            var arena = new GameObject("Arena");
            arena.transform.SetParent(level.transform);
            arena.AddComponent<ArenaBounds>().Radius = 40f;

            var hill = new GameObject("Hill 1");
            hill.SetActive(false);
            hill.transform.SetParent(level.transform);
            m_Hill = hill.AddComponent<HillZone>();
            m_Hill.Setup(0, HillRadius);
            m_Hill.StatusChanged += (_, status) => m_Statuses.Add(status);
            hill.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject created in m_Objects)
                Object.DestroyImmediate(created);
            m_Objects.Clear();
            m_Statuses.Clear();
            Object.Destroy(m_Profile);
            HillRotation.ClearConfiguration();
        }

        private MatchContext CreateMatch()
        {
            var match = new GameObject(nameof(MatchContext));
            m_Objects.Add(match);
            return match.AddComponent<MatchContext>();
        }

        private GameObject CreateShip(int shipId, Vector2 position, TeamId team = TeamId.None)
        {
            var ship = new GameObject($"Ship {shipId}");
            m_Objects.Add(ship);
            ship.SetActive(false);
            ship.transform.position = position;
            var pose = ship.AddComponent<PhysicsPose>();
            var area = ship.AddComponent<PhysicsAreaCircle>();
            ship.AddComponent<ShipLifecycle>();
            ship.AddComponent<ShipMovement>().SetMovementProfile(m_Profile);
            ShipOwner.Assign(ship, shipId);
            if (team != TeamId.None)
                ShipTeam.Assign(ship, team);
            ship.SetActive(true);

            PhysicsBodyDefinition body = PhysicsDefaults2D.DynamicBodyDefinition;
            body.gravityScale = 0f;
            pose.definition = body;
            pose.ApplyDefinition();
            PhysicsShapeDefinition shape = PhysicsDefaults2D.ShapeDefinition;
            area.definition = shape;
            area.ApplyDefinition();
            area.geometry = CircleGeometry.Create(0.5f);
            area.ApplyGeometry();
            Move(ship, position);
            return ship;
        }

        private static void Move(GameObject ship, Vector2 position) => ship.GetComponent<ShipMovement>().Teleport(position, 0f);

        // ShipLifecycle only dies through its health; flip the flag it sets.
        private static void MarkDead(GameObject ship) =>
            typeof(ShipLifecycle).GetProperty(nameof(ShipLifecycle.IsAlive), BindingFlags.Public | BindingFlags.Instance)!
                .SetValue(ship.GetComponent<ShipLifecycle>(), false);

        private static IEnumerator Steps(int count)
        {
            for (int i = 0; i < count; i++)
                yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator UnconfiguredHill_IsLiveAndNeutral_WhenEmpty()
        {
            yield return Steps(3);

            Assert.AreEqual(HillZoneState.Neutral, m_Hill.State);
            Assert.IsTrue(m_Hill.IsLive);
            Assert.AreEqual(-1, m_Hill.HolderShipId);
            Assert.AreEqual(-1f, m_Hill.LifeLeft01);
        }

        [UnityTest]
        public IEnumerator SoleOccupant_HoldsTheHill_AndScores()
        {
            MatchContext match = CreateMatch();
            var pilot = new FakeScorer("ACE");
            match.RegisterScoreable(1, pilot);
            var scores = new FloatScoreboard();
            var context = new MatchRuleContext(match, scores);
            var rule = new ScoreOnHold();
            rule.Bind(context);
            GameObject ship = CreateShip(1, Outside);
            yield return Steps(3);

            Move(ship, Vector2.zero);
            yield return new WaitForSeconds(1.5f);

            Assert.AreEqual(HillZoneState.Held, m_Hill.State);
            Assert.AreEqual(1, m_Hill.HolderShipId);
            Assert.IsTrue(m_Hill.IsHeldBy(ship.GetComponent<ShipMovement>()));
            Assert.Contains(HillStatus.Captured, m_Statuses);
            Assert.That(scores.Get(pilot), Is.GreaterThanOrEqualTo(1f), "About a second and a half held.");
            Assert.That(scores.Get(pilot) % 1f, Is.Zero, "Whole points only.");
            rule.Unbind(context);
        }

        [UnityTest]
        public IEnumerator RivalEntering_ContestsTheHill_AndLeavingGivesItBack()
        {
            GameObject a = CreateShip(1, Vector2.zero);
            GameObject b = CreateShip(2, Outside);
            yield return Steps(5);
            Assert.AreEqual(HillZoneState.Held, m_Hill.State);

            Move(b, new Vector2(2f, 0f));
            yield return Steps(5);
            Assert.AreEqual(HillZoneState.Contested, m_Hill.State);
            Assert.AreEqual(-1, m_Hill.HolderShipId, "Nobody holds a contested hill...");
            Assert.AreEqual(1, m_Hill.LastHolderShipId, "...but the previous holder is remembered.");
            Assert.AreEqual(1, m_Hill.CountRivalsInside(a.GetComponent<ShipMovement>()));
            Assert.Contains(HillStatus.Contested, m_Statuses);

            Move(b, Outside);
            yield return Steps(5);
            Assert.AreEqual(HillZoneState.Held, m_Hill.State);
            Assert.AreEqual(1, m_Hill.HolderShipId);
        }

        [UnityTest]
        public IEnumerator Teammates_ShareTheHill_WithoutContesting()
        {
            CreateShip(1, Vector2.zero, TeamId.A);
            CreateShip(2, new Vector2(2f, 0f), TeamId.A);
            yield return Steps(5);

            Assert.AreEqual(HillZoneState.Held, m_Hill.State);
            Assert.AreEqual(2, m_Hill.Occupants.Count);
            CollectionAssert.DoesNotContain(m_Statuses, HillStatus.Contested);
        }

        [UnityTest]
        public IEnumerator DeadShips_DontCount()
        {
            GameObject a = CreateShip(1, Vector2.zero);
            GameObject b = CreateShip(2, new Vector2(2f, 0f));
            yield return Steps(5);
            Assert.AreEqual(HillZoneState.Contested, m_Hill.State);

            MarkDead(b);
            yield return Steps(5);

            Assert.AreEqual(HillZoneState.Held, m_Hill.State);
            Assert.IsFalse(m_Hill.IsInside(b.GetComponent<ShipMovement>()));
            Assert.IsTrue(m_Hill.IsInside(a.GetComponent<ShipMovement>()));
        }

        [UnityTest]
        public IEnumerator OutOfBoundsShips_DontCount()
        {
            // A hill straddling the arena edge: a ship inside the hill but outside the arena is ignored.
            m_Hill.transform.position = new Vector3(0f, 38f, 0f);
            GameObject ship = CreateShip(1, new Vector2(0f, 42f));
            yield return Steps(5);

            Assert.IsTrue(m_Hill.Contains(new Vector2(0f, 42f)));
            Assert.IsFalse(m_Hill.IsInside(ship.GetComponent<ShipMovement>()));
            Assert.AreEqual(HillZoneState.Neutral, m_Hill.State);

            Move(ship, OutOfBounds);
            yield return Steps(3);
            Assert.AreEqual(HillZoneState.Neutral, m_Hill.State);
        }

        [UnityTest]
        public IEnumerator EmptyingTheHill_MakesItNeutral()
        {
            GameObject ship = CreateShip(1, Vector2.zero);
            yield return Steps(5);

            Move(ship, Outside);
            yield return Steps(5);

            Assert.AreEqual(HillZoneState.Neutral, m_Hill.State);
            Assert.AreEqual(-1, m_Hill.HolderShipId);
            Assert.Contains(HillStatus.Neutral, m_Statuses);
        }

        private sealed class FakeScorer : IScoreable
        {
            public FakeScorer(string name) => DisplayName = name;
            public string DisplayName { get; }
            public Color DisplayColor => Color.white;
        }
    }
}
#endif
