using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Props.Hill;
using Game.Player;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Match.Tests
{
    public sealed class KingOfTheHillRuleTests
    {
        private const float Step = 0.02f;

        private GameObject m_MatchObject;
        private MatchContext m_Match;
        private FloatScoreboard m_Scores;
        private MatchRuleContext m_Context;

        [SetUp]
        public void SetUp()
        {
            m_MatchObject = new GameObject(nameof(MatchContext));
            m_Match = m_MatchObject.AddComponent<MatchContext>();
            m_Scores = new FloatScoreboard();
            m_Context = new MatchRuleContext(m_Match, m_Scores);
        }

        [TearDown]
        public void TearDown()
        {
            HillRotation.ClearConfiguration();
            Object.DestroyImmediate(m_MatchObject);
        }

        private void Hold(int shipId, float seconds, bool isLead = true)
        {
            int steps = Mathf.RoundToInt(seconds / Step);
            for (int i = 0; i < steps; i++)
                m_Match.RaiseHillHeld(new HillHeldEvent(shipId, 0, Step, isLead));
        }

        // ---- ScoreOnHold ----

        [Test]
        public void ScoreOnHold_AddsOnePointPerSecond_InWholePointsOnly()
        {
            var pilot = new FakeScorer("ACE");
            m_Match.RegisterScoreable(1, pilot);
            var rule = new ScoreOnHold();
            rule.Bind(m_Context);
            int changes = 0;
            m_Scores.ScoreChanged += (_, _) => changes++;

            Hold(1, 0.5f);
            Assert.That(m_Scores.Get(pilot), Is.Zero, "Half a second banks, but doesn't reach the scoreboard yet.");
            Assert.That(changes, Is.Zero);

            Hold(1, 0.5f);
            Assert.That(m_Scores.Get(pilot), Is.EqualTo(1f));
            Assert.That(changes, Is.EqualTo(1), "One score change per whole point, not one per physics step.");

            Hold(1, 2f);
            Assert.That(m_Scores.Get(pilot), Is.EqualTo(3f));
            Assert.That(changes, Is.EqualTo(3));
            rule.Unbind(m_Context);
        }

        [Test]
        public void ScoreOnHold_CarriesTheFractionAcrossBreaksInTheHold()
        {
            var pilot = new FakeScorer("ACE");
            m_Match.RegisterScoreable(1, pilot);
            var rule = new ScoreOnHold();
            rule.Bind(m_Context);

            Hold(1, 0.6f);
            // ...the pilot is knocked out of the hill, then comes back...
            Hold(1, 0.6f);

            Assert.That(m_Scores.Get(pilot), Is.EqualTo(1f));
            Assert.That(rule.BankedPoints(pilot), Is.EqualTo(0.2f).Within(0.01f));
            rule.Unbind(m_Context);
        }

        [Test]
        public void ScoreOnHold_TeammatesInsideTogether_ScoreTheTeamOnce()
        {
            var blue = new FakeTeam("BLUE");
            m_Match.RegisterTeam(1, blue);
            m_Match.RegisterTeam(2, blue);
            var rule = new ScoreOnHold();
            rule.Bind(m_Context);

            int steps = Mathf.RoundToInt(2f / Step);
            for (int i = 0; i < steps; i++)
            {
                m_Match.RaiseHillHeld(new HillHeldEvent(1, 0, Step, isLead: true));
                m_Match.RaiseHillHeld(new HillHeldEvent(2, 0, Step, isLead: false));
            }

            Assert.That(m_Scores.Get(blue), Is.EqualTo(2f), "Two seconds held = two points, however many teammates are inside.");
            rule.Unbind(m_Context);
        }

        [Test]
        public void ScoreOnHold_IgnoresShipsWithNoScorer_AndStopsOnceUnbound()
        {
            var pilot = new FakeScorer("ACE");
            m_Match.RegisterScoreable(1, pilot);
            var rule = new ScoreOnHold();
            rule.Bind(m_Context);

            Assert.DoesNotThrow(() => Hold(99, 1f));
            rule.Unbind(m_Context);
            Hold(1, 2f);

            Assert.That(m_Scores.Scores.Count, Is.Zero);
        }

        // ---- HoldLimitRule ----

        [Test]
        public void HoldLimit_DefaultsTo100Seconds_AndIsReachedThere()
        {
            var pilot = new FakeScorer("ACE");
            var rule = new HoldLimitRule();
            Assert.That(rule.HoldSeconds, Is.EqualTo(100f));
            rule.Bind(m_Context);

            m_Scores.Add(pilot, 99f);
            Assert.That(rule.IsReached, Is.False);
            m_Scores.Add(pilot, 1f);
            Assert.That(rule.IsReached, Is.True);
            rule.Unbind(m_Context);
        }

        [Test]
        public void HoldLimit_Setting_IsATimeFrom30To300InTens_InTheMatchEndGroup()
        {
            var rule = new HoldLimitRule();
            var settings = new List<RuleSetting>();
            rule.GetSettings(settings);
            RuleSetting limit = settings.Find(s => s.Id == HoldLimitRule.SettingId);

            Assert.That(limit.Kind, Is.EqualTo(RuleSettingKind.Time));
            Assert.That(limit.Min, Is.EqualTo(30f));
            Assert.That(limit.Max, Is.EqualTo(300f));
            Assert.That(limit.Step, Is.EqualTo(10f));
            Assert.That(limit.AllowsUnlimited, Is.True);
            Assert.That(limit.LimitGroup, Is.EqualTo(MatchEndLimits.Group));

            limit.Value = 60f;
            Assert.That(rule.HoldSeconds, Is.EqualTo(60f));
        }

        [Test]
        public void HoldLimit_Unlimited_IsNeverReached()
        {
            var pilot = new FakeScorer("ACE");
            var rule = new HoldLimitRule();
            var settings = new List<RuleSetting>();
            rule.GetSettings(settings);
            settings.Find(s => s.Id == HoldLimitRule.SettingId).Value = float.PositiveInfinity;
            Assert.That(rule.IsUnlimited, Is.True);
            rule.Bind(m_Context);

            m_Scores.Add(pilot, 1000f);

            Assert.That(rule.IsReached, Is.False);
            rule.Unbind(m_Context);
        }

        // ---- HillSelectionRule ----

        [Test]
        public void HillSelection_DefaultsToRandom_MovingAfter25s_With5sActivation()
        {
            var rule = new HillSelectionRule();
            var settings = new List<RuleSetting>();
            rule.GetSettings(settings);

            RuleSetting selection = settings.Find(s => s.Id == HillSelectionRule.SelectionSettingId);
            Assert.That(selection.Kind, Is.EqualTo(RuleSettingKind.Choice));
            Assert.That(selection.Choices.Count, Is.EqualTo(2));
            Assert.That(selection.Value, Is.EqualTo((float)HillSelection.Random));
            Assert.That(settings.Find(s => s.Id == HillSelectionRule.MoveAfterSettingId).Value, Is.EqualTo(25f));
            Assert.That(settings.Find(s => s.Id == HillSelectionRule.ActivationDelaySettingId).Value, Is.EqualTo(5f));

            selection.StepBy(1);
            Assert.That(rule.Selection, Is.EqualTo(HillSelection.Fixed), "Choices wrap.");
        }

        [Test]
        public void HillSelection_Bind_ConfiguresTheRotation_AndUnbindClearsIt()
        {
            var rule = new HillSelectionRule();
            var settings = new List<RuleSetting>();
            rule.GetSettings(settings);
            settings.Find(s => s.Id == HillSelectionRule.SelectionSettingId).Value = (float)HillSelection.Fixed;
            settings.Find(s => s.Id == HillSelectionRule.ActivationDelaySettingId).Value = 3f;

            rule.Bind(m_Context);
            Assert.That(HillRotation.IsConfigured, Is.True);
            Assert.That(HillRotation.Selection, Is.EqualTo(HillSelection.Fixed));
            Assert.That(HillRotation.ActivationDelay, Is.EqualTo(3f));
            Assert.That(HillRotation.HasBegun, Is.False, "Hills wait for play to begin.");

            rule.Unbind(m_Context);
            Assert.That(HillRotation.IsConfigured, Is.False);
        }

        private sealed class FakeScorer : IScoreable
        {
            public FakeScorer(string name) => DisplayName = name;
            public string DisplayName { get; }
            public Color DisplayColor => Color.white;
        }

        private sealed class FakeTeam : ITeam
        {
            public FakeTeam(string name) => DisplayName = name;
            public string DisplayName { get; }
            public Color DisplayColor => Color.white;
            public IReadOnlyList<IScoreable> Members => System.Array.Empty<IScoreable>();
        }
    }
}
