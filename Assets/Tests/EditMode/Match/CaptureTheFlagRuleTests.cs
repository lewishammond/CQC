using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Teams;
using Game.Player;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Match.Tests
{
    public sealed class CaptureTheFlagRuleTests
    {
        private GameObject m_MatchObject;
        private MatchContext m_Match;
        private IntScoreboard m_Scores;
        private MatchRuleContext m_Context;

        [SetUp]
        public void SetUp()
        {
            m_MatchObject = new GameObject(nameof(MatchContext));
            m_Match = m_MatchObject.AddComponent<MatchContext>();
            m_Scores = new IntScoreboard();
            m_Context = new MatchRuleContext(m_Match, m_Scores);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_MatchObject);
        }

        private static FlagCapturedEvent Capture(int shipId, TeamId scoringTeam) =>
            new(shipId, scoringTeam, scoringTeam == TeamId.A ? TeamId.B : TeamId.A);

        [Test]
        public void ScoreOnCapture_AddsAPointToTheCarriersTeam()
        {
            var blue = new FakeTeam("BLUE");
            var red = new FakeTeam("RED");
            m_Match.RegisterTeam(1, blue);
            m_Match.RegisterTeam(2, blue);
            m_Match.RegisterTeam(3, red);
            var rule = new ScoreOnCapture();
            rule.Bind(m_Context);

            m_Match.RaiseFlagCaptured(Capture(1, TeamId.A));
            m_Match.RaiseFlagCaptured(Capture(2, TeamId.A));
            m_Match.RaiseFlagCaptured(Capture(3, TeamId.B));

            Assert.That(m_Scores.Get(blue), Is.EqualTo(2), "Both blue carriers score for the team.");
            Assert.That(m_Scores.Get(red), Is.EqualTo(1));
            rule.Unbind(m_Context);
        }

        [Test]
        public void ScoreOnCapture_StopsScoringOnceUnbound()
        {
            var blue = new FakeTeam("BLUE");
            m_Match.RegisterTeam(1, blue);
            var rule = new ScoreOnCapture();
            rule.Bind(m_Context);
            rule.Unbind(m_Context);

            m_Match.RaiseFlagCaptured(Capture(1, TeamId.A));

            Assert.That(m_Scores.Get(blue), Is.Zero);
        }

        [Test]
        public void ScoreOnCapture_IgnoresShipsWithNoScorer()
        {
            var rule = new ScoreOnCapture();
            rule.Bind(m_Context);

            Assert.DoesNotThrow(() => m_Match.RaiseFlagCaptured(Capture(99, TeamId.A)));
            Assert.That(m_Scores.Scores.Count, Is.Zero);
            rule.Unbind(m_Context);
        }

        [Test]
        public void CaptureLimit_IsReached_WhenATeamHitsTheLimit()
        {
            var blue = new FakeTeam("BLUE");
            var rule = new CaptureLimitRule();
            Assert.That(rule.CaptureLimit, Is.EqualTo(3), "Default limit.");
            Assert.That(rule.IsUnlimited, Is.False);
            rule.Bind(m_Context);

            m_Scores.Add(blue, 2);
            Assert.That(rule.IsReached, Is.False);

            m_Scores.Add(blue, 1);
            Assert.That(rule.IsReached, Is.True);
            rule.Unbind(m_Context);
        }

        [Test]
        public void CaptureLimit_Unlimited_IsNeverReached()
        {
            var blue = new FakeTeam("BLUE");
            var rule = new CaptureLimitRule();
            var settings = new List<RuleSetting>();
            rule.GetSettings(settings);
            RuleSetting limit = settings.Find(s => s.Id == CaptureLimitRule.SettingId);
            Assert.That(limit.AllowsUnlimited, Is.True);
            Assert.That(limit.LimitGroup, Is.EqualTo(MatchEndLimits.Group));
            limit.Value = float.PositiveInfinity;
            Assert.That(rule.IsUnlimited, Is.True);
            rule.Bind(m_Context);

            m_Scores.Add(blue, 50);

            Assert.That(rule.IsReached, Is.False);
            rule.Unbind(m_Context);
        }

        [Test]
        public void CaptureLimit_SettingChangesTheLimit()
        {
            var blue = new FakeTeam("BLUE");
            var rule = new CaptureLimitRule();
            var settings = new List<RuleSetting>();
            rule.GetSettings(settings);
            settings.Find(s => s.Id == CaptureLimitRule.SettingId).Value = 5f;
            rule.Bind(m_Context);

            m_Scores.Add(blue, 4);
            Assert.That(rule.IsReached, Is.False);
            m_Scores.Add(blue, 1);
            Assert.That(rule.IsReached, Is.True);
            rule.Unbind(m_Context);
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
