using System.Collections.Generic;
using System.Linq;
using CQC.Game.Levels.Editor;
using CQC.Game.Maps;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CQC.Game.Levels.Tests
{
    public sealed class LevelValidationTests
    {
        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        /// <summary>Props own Physics Core bodies; unload them so later tests don't collide with leftover rocks.</summary>
        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static IEnumerable<MapVariant> MapVariants() => LevelEditorApi.GetMapVariants();

        [TestCaseSource(nameof(MapVariants))]
        public void EveryMapLevel_HasNoValidationErrors(MapVariant variant)
        {
            LevelValidationReport report = LevelEditorApi.ValidateMap(variant);

            Assert.IsFalse(report.HasErrors, report.ToString());
        }

        [Test]
        public void SceneWithoutLevelRoot_ReportsMissingRoot()
        {
            LevelValidationReport report = LevelEditorApi.Validate();

            Assert.IsTrue(report.HasErrors);
            StringAssert.Contains("Level Root", report.ToString());
        }

        [Test]
        public void EmptyLevel_ReportsMissingArenaAndSpawners()
        {
            LevelEditorApi.EnsureLevelRoot();

            LevelValidationReport report = LevelEditorApi.Validate();

            Assert.IsTrue(report.Issues.Any(i => i.Severity == LevelIssueSeverity.Error && i.Message.Contains("arena")), report.ToString());
            Assert.IsTrue(report.Issues.Any(i => i.Severity == LevelIssueSeverity.Error && i.Message.Contains("spawners")), report.ToString());
        }

        [Test]
        public void SpawnerOutsideArena_IsAnError()
        {
            LevelEditorApi.EnsureArena(10f);
            LevelEditorApi.AddSpawner(new Vector2(-2f, 0f));
            LevelEditorApi.AddSpawner(new Vector2(30f, 0f));

            LevelValidationReport report = LevelEditorApi.Validate();

            Assert.IsTrue(report.Issues.Any(i => i.Message.Contains("outside the arena")), report.ToString());
        }

        [Test]
        public void RingLayout_GivesFairSpawnersInsideArena()
        {
            LevelEditorApi.EnsureArena(40f);

            var spawners = LevelEditorApi.LayOutSpawnersOnRing(4, 0.5f);

            Assert.AreEqual(4, spawners.Count);
            CollectionAssert.AreEquivalent(new[] { 1, 2, 3, 4 }, spawners.Select(s => s.StartingId));
            foreach (var spawner in spawners)
            {
                Assert.AreEqual(20f, spawner.Position.magnitude, 0.01f);
                Assert.Greater(Vector2.Dot(spawner.transform.right, -spawner.Position.normalized), 0.99f, "Spawners face the centre.");
            }

            Assert.IsFalse(LevelEditorApi.Validate().Issues.Any(i => i.Severity == LevelIssueSeverity.Error && i.Message.Contains("spawner")));
        }

        [Test]
        public void ObjectiveZoneMarker_IsFoundByRole()
        {
            LevelRoot root = LevelEditorApi.EnsureLevelRoot();
            LevelEditorApi.AddMarker(LevelMarkerRole.Checkpoint, new Vector2(5f, 0f), 2f, 1);
            LevelMarker zone = LevelEditorApi.AddMarker(LevelMarkerRole.ObjectiveZone, new Vector2(3f, 4f), 6f);

            Assert.AreSame(zone, root.FindMarker(LevelMarkerRole.ObjectiveZone));
            Assert.IsTrue(zone.Contains(new Vector2(3f, 9.9f)));
            Assert.IsFalse(zone.Contains(new Vector2(3f, 10.1f)));
        }

        [Test]
        public void PlayerCountGate_KeepsObjectsOnlyForEnoughShips()
        {
            LevelRoot root = LevelEditorApi.EnsureLevelRoot();
            var gated = new GameObject("Extra spawners");
            gated.transform.SetParent(root.transform);
            gated.AddComponent<PlayerCountGate>().MinimumPlayers = 5;

            root.SetupForCombatants(4);
            Assert.IsFalse(gated.activeSelf);

            root.SetupForCombatants(6);
            Assert.IsTrue(gated.activeSelf);
        }
    }
}
