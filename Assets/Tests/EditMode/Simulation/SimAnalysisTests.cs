using System.Collections.Generic;
using CQC.Game.Simulation.Analysis;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Simulation.Tests
{
    public sealed class SimAnalysisTests
    {
        private const float Radius = 100f;

        private static SimRun NewRun(float duration = 120f, string objective = "")
        {
            var run = new SimRun { ArenaRadius = Radius };
            run.Info.Duration = duration;
            run.Info.EndReason = SimEndReason.ScoreLimit;
            run.Info.Objective = objective;
            run.Info.FlagBases = objective == "Flags" ? 2 : 0;
            run.Pilots.Add(new SimPilot { Id = 1, Name = "A", Slot = 0, Ship = "S1" });
            run.Pilots.Add(new SimPilot { Id = 2, Name = "B", Slot = 1, Ship = "S2" });
            return run;
        }

        private static void Fly(SimRun run, int pilot, float duration, System.Func<float, Vector2> path)
        {
            for (float t = 0f; t <= duration; t += 0.25f)
            {
                var p = path(t);
                run.Samples.Add(new SimSample { T = t, Pilot = pilot, X = p.x, Y = p.y, Alive = true });
            }
        }

        private static bool Has(SimRunMetrics metrics, string code, int pilot = -1)
        {
            foreach (var flag in metrics.Flags)
            {
                if (flag.Code == code && (pilot < 0 || flag.Pilot == pilot))
                    return true;
            }
            return false;
        }

        [Test]
        public void ShipFlyingTightLoopsWithoutFightingIsFlaggedCircling()
        {
            var run = NewRun();
            Fly(run, 1, 60f, t => new Vector2(Mathf.Cos(t * 2f), Mathf.Sin(t * 2f)) * 5f);
            Fly(run, 2, 60f, t => new Vector2(t * 3f - 90f, 0f));

            var metrics = SimRunAnalyzer.Analyze(run, new SimThresholdValues());

            Assert.IsTrue(Has(metrics, SimFlagCodes.Circling, 1));
            Assert.IsFalse(Has(metrics, SimFlagCodes.Circling, 2));
        }

        [Test]
        public void ShipThatNeverMovesIsFlaggedStuckNotCircling()
        {
            var run = NewRun();
            Fly(run, 1, 30f, _ => new Vector2(10f, 10f));

            var metrics = SimRunAnalyzer.Analyze(run, new SimThresholdValues());

            Assert.IsTrue(Has(metrics, SimFlagCodes.Stuck, 1));
            Assert.IsFalse(Has(metrics, SimFlagCodes.Circling, 1));
        }

        [Test]
        public void StraightFlightRaisesNoMovementFlags()
        {
            var run = NewRun();
            Fly(run, 1, 60f, t => new Vector2(t * 3f - 90f, t - 30f));

            var metrics = SimRunAnalyzer.Analyze(run, new SimThresholdValues());

            Assert.IsFalse(Has(metrics, SimFlagCodes.Stuck));
            Assert.IsFalse(Has(metrics, SimFlagCodes.Circling));
        }

        [Test]
        public void CtfWithoutPickupsIsFlagNeverTakenAndWithoutCapturesIsObjectiveNeverScored()
        {
            var none = SimRunAnalyzer.Analyze(NewRun(objective: "Flags"), new SimThresholdValues());
            Assert.IsTrue(Has(none, SimFlagCodes.FlagNeverTaken));

            var run = NewRun(objective: "Flags");
            run.Events.Add(SimEvent.Of(10f, SimEventType.FlagPickedUp, 1));
            var picked = SimRunAnalyzer.Analyze(run, new SimThresholdValues());
            Assert.IsTrue(Has(picked, SimFlagCodes.ObjectiveNeverScored));
            Assert.IsFalse(Has(picked, SimFlagCodes.FlagNeverTaken));

            run.Events.Add(SimEvent.Of(30f, SimEventType.FlagCaptured, 1));
            var scored = SimRunAnalyzer.Analyze(run, new SimThresholdValues());
            Assert.IsFalse(Has(scored, SimFlagCodes.ObjectiveNeverScored));
        }

        [Test]
        public void CtfLevelWithoutFlagBasesIsFlaggedNoFlagBases()
        {
            var run = NewRun(objective: "Flags");
            run.Info.FlagBases = 0;

            var metrics = SimRunAnalyzer.Analyze(run, new SimThresholdValues());

            Assert.IsTrue(Has(metrics, SimFlagCodes.NoFlagBases));
            Assert.IsFalse(Has(metrics, SimFlagCodes.FlagNeverTaken));
        }

        [Test]
        public void ShootBrainPulsingIsNotThrashingByDefault()
        {
            var run = NewRun();
            for (int i = 0; i < 20; i++)
            {
                var e = SimEvent.Of(5f + i * 0.1f, SimEventType.ActionChanged, 1);
                e.Text = i % 2 == 0 ? "ShootBrain:Fire" : "ShootBrain:Hold";
                run.Events.Add(e);
            }

            var metrics = SimRunAnalyzer.Analyze(run, new SimThresholdValues());

            Assert.IsFalse(Has(metrics, SimFlagCodes.Thrashing, 1));
        }

        [Test]
        public void DecisionFlipFloppingIsFlaggedThrashing()
        {
            var run = NewRun();
            for (int i = 0; i < 20; i++)
            {
                var e = SimEvent.Of(5f + i * 0.1f, SimEventType.ActionChanged, 1);
                e.Text = i % 2 == 0 ? "MovementBrain:Chase" : "MovementBrain:Evade";
                run.Events.Add(e);
            }

            var metrics = SimRunAnalyzer.Analyze(run, new SimThresholdValues());

            Assert.IsTrue(Has(metrics, SimFlagCodes.Thrashing, 1));
        }

        [Test]
        public void LeadChangesAndComebackAreCountedFromScoreEvents()
        {
            var run = NewRun();
            void Score(float t, string who, float value)
            {
                var e = SimEvent.Of(t, SimEventType.Score);
                e.Text = who;
                e.Value = value;
                run.Events.Add(e);
            }
            Score(1f, "A", 1f);
            Score(2f, "B", 1f);
            Score(3f, "B", 2f);
            Score(4f, "A", 2f);
            Score(5f, "A", 3f);
            run.Winner = "A";
            run.FinalScores.Add(new SimScore { Name = "A", Score = 3f });
            run.FinalScores.Add(new SimScore { Name = "B", Score = 2f });

            SimRunAnalyzer.ScoreRace(run, out int changes, out bool trailed);

            Assert.AreEqual(2, changes); // A → B → A
            Assert.IsTrue(trailed);
            Assert.AreEqual(1f / 3f, SimRunAnalyzer.FinalMargin(run), 1e-4f);
        }

        [Test]
        public void CoveredTimeMergesOverlappingWindows()
        {
            var times = new List<float> { 0f, 1f, 10f };
            Assert.AreEqual(5f + 4f, SimRunAnalyzer.CoveredTime(times, 4f, 100f), 1e-4f);
        }

        [Test]
        public void WilsonIntervalContainsTheRateAndNarrowsWithMoreGames()
        {
            SimBatchAnalyzer.Wilson(5, 10, out float low10, out float high10);
            SimBatchAnalyzer.Wilson(50, 100, out float low100, out float high100);
            Assert.That(low10, Is.LessThan(0.5f));
            Assert.That(high10, Is.GreaterThan(0.5f));
            Assert.That(high100 - low100, Is.LessThan(high10 - low10));
        }

        [Test]
        public void BatchSummaryComparesVariantsAndCountsWins()
        {
            var runs = new List<SimRun>();
            var metrics = new List<SimRunMetrics>();
            for (int v = 0; v < 2; v++)
            {
                for (int r = 0; r < 4; r++)
                {
                    var run = NewRun(duration: v == 0 ? 100f : 200f);
                    run.Info.Variant = v == 0 ? "Base" : "Slow";
                    run.Info.VariantIndex = v;
                    run.Info.Repetition = r;
                    run.Winner = "A";
                    run.FinalScores.Add(new SimScore { Name = "A", Score = 5f });
                    run.FinalScores.Add(new SimScore { Name = "B", Score = 1f + r });
                    runs.Add(run);
                    metrics.Add(SimRunAnalyzer.Analyze(run, new SimThresholdValues()));
                }
            }

            var summary = SimBatchAnalyzer.Summarize("Test", runs, metrics, "now");

            Assert.AreEqual(2, summary.Variants.Count);
            var ship = summary.Variants[0].WinRates.Find(w => w.Group == "Ship" && w.Key == "S1");
            Assert.AreEqual(4, ship.Wins);
            Assert.AreEqual(1, summary.Variants[0].Matchups.Count);
            var duration = summary.Comparisons.Find(c => c.Key == SimMetricKeys.Duration);
            Assert.AreEqual(100f, duration.Diff, 1e-3f);
        }

        [Test]
        public void OverridesChangeNestedFieldsAndRestoreThem()
        {
            var thresholds = ScriptableObject.CreateInstance<SimThresholds>();
            var batch = ScriptableObject.CreateInstance<SimBatch>();
            try
            {
                var overrides = new SimOverrides();
                overrides.Apply(new[]
                {
                    new SimOverride { Target = thresholds, Field = "values.StuckRadiusFraction", Value = "0.5" },
                    new SimOverride { Target = batch, Field = "Speed", Value = "8" },
                    new SimOverride { Target = batch, Field = "Difficulties[0]", Value = "Hard" }
                });
                Assert.AreEqual(0.5f, thresholds.Values.StuckRadiusFraction);
                Assert.AreEqual(8f, batch.Speed);
                Assert.AreEqual(Loading.BotDifficulty.Hard, batch.Difficulties[0]);

                overrides.Restore();
                Assert.AreEqual(new SimThresholdValues().StuckRadiusFraction, thresholds.Values.StuckRadiusFraction);
                Assert.AreEqual(4f, batch.Speed);
                Assert.AreEqual(Loading.BotDifficulty.Normal, batch.Difficulties[0]);
            }
            finally
            {
                Object.DestroyImmediate(thresholds);
                Object.DestroyImmediate(batch);
            }
        }

        [Test]
        public void ReportsRenderWithoutThrowing()
        {
            var run = NewRun(objective: "Flags");
            Fly(run, 1, 20f, _ => Vector2.zero);
            var runs = new List<SimRun> { run };
            var metrics = new List<SimRunMetrics> { SimRunAnalyzer.Analyze(run, new SimThresholdValues()) };
            var summary = SimBatchAnalyzer.Summarize("Test", runs, metrics, "now");

            string md = SimReportWriter.FlagsMarkdown(summary,
                new[] { new SimReportWriter.RunEntry("runs/v1-r01", run, metrics[0]) });
            string html = SimReportWriter.Html(summary, JsonUtility.ToJson(summary));

            StringAssert.Contains(SimFlagCodes.FlagNeverTaken, md);
            StringAssert.Contains("const S={", html);
        }
    }
}
