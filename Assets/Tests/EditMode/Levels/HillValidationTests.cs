using System.Collections.Generic;
using System.Linq;
using CQC.Game.Levels.Editor;
using CQC.Game.Maps;
using CQC.Game.ShipSpawner;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CQC.Game.Levels.Tests
{
    /// <summary>King of the Hill level checks: AddHill numbering and <see cref="LevelEditorApi.ValidateHills"/>.</summary>
    public sealed class HillValidationTests
    {
        [SetUp]
        public void SetUp() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [TearDown]
        public void TearDown() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        private static LevelValidationReport Check(bool required)
        {
            LevelRoot root = LevelEditorApi.EnsureLevelRoot();
            var starting = new List<StartingSpawner>();
            root.GetSpawners(starting);
            var spawners = starting.Cast<ShipSpawner.ShipSpawner>().ToList();
            var report = new LevelValidationReport("Test");
            LevelEditorApi.ValidateHills(root, spawners, null, required, report);
            return report;
        }

        private static bool Has(LevelValidationReport report, LevelIssueSeverity severity, string text) =>
            report.Issues.Any(i => i.Severity == severity && i.Message.Contains(text));

        [Test]
        public void AddHill_NumbersHillsWithTheNextFreeIndex()
        {
            LevelEditorApi.EnsureArena(60f);
            LevelMarker first = LevelEditorApi.AddHill(new Vector2(0f, 0f));
            LevelMarker second = LevelEditorApi.AddHill(new Vector2(25f, 0f), 9f);
            LevelMarker third = LevelEditorApi.AddHill(new Vector2(-25f, 0f));

            Assert.AreEqual(LevelMarkerRole.ObjectiveZone, first.Role);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, new[] { first.Index, second.Index, third.Index });
            Assert.AreEqual(8f, first.Radius, "Default hill radius.");
            Assert.AreEqual(9f, second.Radius);
            Assert.AreEqual("Hill 2", second.gameObject.name);

            Object.DestroyImmediate(second.gameObject);
            Assert.AreEqual(1, LevelEditorApi.AddHill(new Vector2(0f, 25f)).Index, "A freed number is reused first.");
        }

        [Test]
        public void NoHills_IsAnErrorWhenAModeNeedsThem()
        {
            LevelEditorApi.EnsureArena(40f);

            Assert.IsTrue(Has(Check(required: true), LevelIssueSeverity.Error, "No hills"));
            Assert.IsFalse(Check(required: false).Issues.Any(), "Levels that don't need hills aren't nagged.");
        }

        [Test]
        public void HillsSharingANumber_AreAnError()
        {
            LevelEditorApi.EnsureArena(60f);
            LevelEditorApi.AddMarker(LevelMarkerRole.ObjectiveZone, new Vector2(-25f, 0f), 8f, 0);
            LevelEditorApi.AddMarker(LevelMarkerRole.ObjectiveZone, new Vector2(25f, 0f), 8f, 0);

            Assert.IsTrue(Has(Check(required: true), LevelIssueSeverity.Error, "share number 1"));
        }

        [Test]
        public void HillPokingOutOfTheArena_IsAnError()
        {
            LevelEditorApi.EnsureArena(20f);
            LevelEditorApi.AddHill(new Vector2(0f, 0f), 5f);
            LevelEditorApi.AddHill(new Vector2(15f, 0f), 8f);

            Assert.IsTrue(Has(Check(required: true), LevelIssueSeverity.Error, "isn't fully inside the arena"));
        }

        [Test]
        public void OneHill_WarnsThatRandomCantMoveIt()
        {
            LevelEditorApi.EnsureArena(40f);
            LevelEditorApi.AddHill(Vector2.zero);

            LevelValidationReport report = Check(required: true);

            Assert.IsFalse(report.HasErrors, report.ToString());
            Assert.IsTrue(Has(report, LevelIssueSeverity.Warning, "Only one hill"), report.ToString());
        }

        [Test]
        public void OverlappingHills_AreAWarning()
        {
            LevelEditorApi.EnsureArena(60f);
            LevelEditorApi.AddHill(new Vector2(0f, 0f), 8f);
            LevelEditorApi.AddHill(new Vector2(10f, 0f), 8f);

            Assert.IsTrue(Has(Check(required: true), LevelIssueSeverity.Warning, "overlaps Hill"));
        }

        [Test]
        public void HillOnASpawner_IsAWarning()
        {
            LevelEditorApi.EnsureArena(60f);
            LevelEditorApi.AddSpawner(new Vector2(2f, 0f), null, 1);
            LevelEditorApi.AddHill(Vector2.zero, 8f);
            LevelEditorApi.AddHill(new Vector2(30f, 0f), 8f);

            Assert.IsTrue(Has(Check(required: true), LevelIssueSeverity.Warning, "ships would spawn on the hill"));
        }

        [Test]
        public void WellPlacedHills_HaveNoHillIssues()
        {
            LevelEditorApi.EnsureArena(60f);
            LevelEditorApi.AddSpawner(new Vector2(0f, 45f), null, 1);
            LevelEditorApi.AddHill(new Vector2(0f, 0f), 10f);
            LevelEditorApi.AddHill(new Vector2(30f, 0f), 8f);
            LevelEditorApi.AddHill(new Vector2(-30f, 0f), 8f);

            LevelValidationReport report = Check(required: true);

            Assert.IsFalse(report.Issues.Any(), report.ToString());
        }

        [Test]
        public void Validate_RunsTheHillChecks()
        {
            LevelEditorApi.EnsureArena(40f);
            LevelEditorApi.AddHill(Vector2.zero);

            Assert.IsTrue(LevelEditorApi.Validate().Issues.Any(i => i.Message.Contains("Only one hill")));
        }
    }
}
