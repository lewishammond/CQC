using CQC.Game.GameModes;
using CQC.Game.MatchEnd;
using CQC.Game.MatchResults;
using Game.Player;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Match.Tests
{
    /// <summary>King of the Hill stats in <see cref="MatchStatsRecorder"/>: zoneTime, zoneHoldTime, zoneSteals.</summary>
    public sealed class ZoneStatsRecorderTests
    {
        private const float Step = 0.02f;

        private GameObject m_MatchObject;
        private MatchContext m_Match;
        private MatchStatsRecorder m_Stats;
        private BotScoreable m_Ace;
        private BotScoreable m_Zap;

        [SetUp]
        public void SetUp()
        {
            m_MatchObject = new GameObject(nameof(MatchContext));
            m_Match = m_MatchObject.AddComponent<MatchContext>();
            m_Ace = new BotScoreable("ACE", Color.white, 0);
            m_Zap = new BotScoreable("ZAP", Color.white, 1);
            m_Match.RegisterScoreable(101, m_Ace);
            m_Match.RegisterScoreable(102, m_Zap);
            m_Stats = new MatchStatsRecorder();
            m_Stats.Start(m_Match);
        }

        [TearDown]
        public void TearDown()
        {
            m_Stats.Stop();
            Object.DestroyImmediate(m_MatchObject);
        }

        private float Stat(string statId, IScoreable pilot)
        {
            Assert.That(ResultPilot.TryGetId(pilot, out int id), Is.True);
            Assert.That(m_Stats.TryGetStat(statId, id, out float value), Is.True, statId);
            return value;
        }

        private int IdOf(IScoreable pilot)
        {
            ResultPilot.TryGetId(pilot, out int id);
            return id;
        }

        [Test]
        public void RecordHold_AddsUpZoneTime_AndKeepsTheLongestUnbrokenHold()
        {
            int ace = IdOf(m_Ace);
            float t = 0f;
            for (int i = 0; i < 150; i++, t += Step)          // 3 s held
                m_Stats.RecordHold(ace, Step, t);
            t += 5f;                                            // knocked out for 5 s
            for (int i = 0; i < 50; i++, t += Step)           // 1 s held
                m_Stats.RecordHold(ace, Step, t);

            Assert.That(Stat(MatchStatsRecorder.ZoneTime, m_Ace), Is.EqualTo(4f).Within(0.01f));
            Assert.That(Stat(MatchStatsRecorder.ZoneHoldTime, m_Ace), Is.EqualTo(3f).Within(0.01f));
        }

        [Test]
        public void ZoneHoldTime_CountsAStreakStillGoingAtTheEnd()
        {
            int ace = IdOf(m_Ace);
            float t = 0f;
            for (int i = 0; i < 50; i++, t += Step)
                m_Stats.RecordHold(ace, Step, t);
            t += 2f;
            for (int i = 0; i < 250; i++, t += Step)
                m_Stats.RecordHold(ace, Step, t);

            Assert.That(Stat(MatchStatsRecorder.ZoneHoldTime, m_Ace), Is.EqualTo(5f).Within(0.01f));
        }

        [Test]
        public void TakingTheHillStraightFromAnotherScorer_IsASteal()
        {
            m_Match.RaiseHillStatusChanged(new HillStatusEvent(HillStatus.Captured, 0, 101));
            m_Match.RaiseHillStatusChanged(new HillStatusEvent(HillStatus.Contested, 0, 101, 101));
            m_Match.RaiseHillStatusChanged(new HillStatusEvent(HillStatus.Captured, 0, 102, 101));

            Assert.That(Stat(MatchStatsRecorder.ZoneSteals, m_Zap), Is.EqualTo(1f));
            Assert.That(Stat(MatchStatsRecorder.ZoneSteals, m_Ace), Is.Zero, "The first capture of an empty hill isn't a steal.");
        }

        [Test]
        public void RetakingYourOwnHillAfterAContest_IsNotASteal()
        {
            m_Match.RaiseHillStatusChanged(new HillStatusEvent(HillStatus.Captured, 0, 101));
            m_Match.RaiseHillStatusChanged(new HillStatusEvent(HillStatus.Contested, 0, 101, 101));
            m_Match.RaiseHillStatusChanged(new HillStatusEvent(HillStatus.Captured, 0, 101, 101));

            Assert.That(Stat(MatchStatsRecorder.ZoneSteals, m_Ace), Is.Zero);
        }

        [Test]
        public void HillHeldEvents_FeedZoneTime()
        {
            for (int i = 0; i < 50; i++)
                m_Match.RaiseHillHeld(new HillHeldEvent(102, 0, Step, isLead: false));

            Assert.That(Stat(MatchStatsRecorder.ZoneTime, m_Zap), Is.EqualTo(1f).Within(0.01f),
                "Every ship inside gets its own hold time, lead or not.");
        }
    }
}
