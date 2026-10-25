#if UNITY_EDITOR
using System;
using System.Collections;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.MatchEnd;
using CQC.Game.MatchResults;
using CQC.Game.UI.GameModeHud;
using CQC.Game.UI.MatchResults;
using Game.Player;
using NUnit.Framework;
using Unity.PlatformToolkit;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.Users;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CQC.Game.Match.Tests
{
    /// <summary>Runs a real Deathmatch with stand-in pilots and no ships, scores some kills, then force-ends it.</summary>
    public sealed class MatchEndTests
    {
        private const string ModePath = "Assets/Data/GameModes/Implementations/Deathmatch.asset";
        private const string DescriptionPath = "Assets/Data/GameModes/Deathmatch.asset";
        private const string ResultsHudPath = "Assets/Prefabs/UI/MatchResults/MatchResultsHud.prefab";
        private const float IntroTimeoutSeconds = 30f;

        private GameObject m_Root;
        private MatchContext m_Context;
        private MatchRunner m_Runner;
        private AbstractGameModeImplementation m_Mode;
        private GameModeDescription m_Description;
        private FakePlayer m_Ace;
        private FakePlayer m_Zap;
        private int m_EndedCount;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var modeAsset = AssetDatabase.LoadAssetAtPath<AbstractGameModeImplementation>(ModePath);
            m_Description = AssetDatabase.LoadAssetAtPath<GameModeDescription>(DescriptionPath);
            Assert.That(modeAsset, Is.Not.Null, ModePath);
            Assert.That(m_Description, Is.Not.Null, DescriptionPath);

            m_Root = new GameObject("MatchEndTests");
            m_Context = m_Root.AddComponent<MatchContext>();
            m_Runner = m_Root.AddComponent<MatchRunner>();
            m_Runner.MatchEnded += () => m_EndedCount++;
            m_EndedCount = 0;

            m_Mode = modeAsset.CreateRuntimeInstance(modeAsset);
            var prepare = m_Mode.PrepareGameMode();
            while (!prepare.IsCompleted)
                yield return null;
            prepare.GetAwaiter().GetResult();

            m_Ace = new FakePlayer(1, "ACE");
            m_Zap = new FakePlayer(2, "ZAP");
            m_Context.RegisterScoreable(m_Ace.PlayerID, m_Ace);
            m_Context.RegisterScoreable(m_Zap.PlayerID, m_Zap);

            m_Runner.Begin(new MatchStartInfo
            {
                GameMode = m_Mode,
                Description = m_Description,
                Players = new IPlayer[] { m_Ace, m_Zap },
            });

            float deadline = Time.realtimeSinceStartup + IntroTimeoutSeconds;
            while (!m_Runner.IsRunning && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(m_Runner.IsRunning, Is.True, "The match never started after the intro.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (m_Root != null)
                Object.Destroy(m_Root);
            yield return null;
            if (m_Mode != null)
                Object.Destroy(m_Mode);
        }

        [UnityTest]
        public IEnumerator ForceEndMatch_RunsEndSequenceAndKeepsFinalScores()
        {
            m_Context.RaiseShipKilled(m_Ace.PlayerID, m_Zap.PlayerID);
            m_Context.RaiseShipKilled(m_Ace.PlayerID, m_Zap.PlayerID);
            m_Context.RaiseShipKilled(m_Zap.PlayerID, m_Ace.PlayerID);
            yield return null;

            m_Runner.ForceEndMatch();

            Assert.That(m_EndedCount, Is.EqualTo(1));
            Assert.That(m_Runner.HasEnded, Is.True);
            Assert.That(m_Runner.IsRunning, Is.False);
            Assert.That(m_Mode.IsMatchStarted, Is.False);

            var scoreboard = (IntScoreboard)m_Runner.GameMode.Scoreboard;
            Assert.That(scoreboard.Get(m_Zap), Is.EqualTo(2));
            Assert.That(scoreboard.Get(m_Ace), Is.EqualTo(1));

            // The rules are unbound, so kills after the end don't count.
            m_Context.RaiseShipKilled(m_Zap.PlayerID, m_Ace.PlayerID);
            Assert.That(scoreboard.Get(m_Ace), Is.EqualTo(1));

            var result = ScoreboardResults.Create(scoreboard, m_Description.ScoreFormat,
                new IScoreable[] { m_Ace, m_Zap });
            Assert.That(result.Entries[0].Name, Is.EqualTo("ZAP"));
            Assert.That(result.Entries[0].Value, Is.EqualTo(2f));
            Assert.That(result.Entries[1].Name, Is.EqualTo("ACE"));
            Assert.That(result.Entries[1].Value, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator ForceEndMatch_OpensResultsScreen()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ResultsHudPath);
            Assert.That(prefab, Is.Not.Null, ResultsHudPath);
            GameModeHudSpawner.SpawnMatchHud(prefab, m_Runner, m_Root.scene);
            var screen = Object.FindAnyObjectByType<MatchResultsScreen>();
            Assert.That(screen, Is.Not.Null, "The results HUD wasn't spawned.");
            Assert.That(screen.IsPlaying, Is.False, "The results showed before the match ended.");

            m_Context.RaiseShipKilled(m_Ace.PlayerID, m_Zap.PlayerID);
            m_Runner.ForceEndMatch();
            yield return null;

            Assert.That(screen.IsPlaying, Is.True, "The results screen didn't open when the match ended.");
            Object.Destroy(screen.gameObject);
        }

        [Test]
        public void Results_IncludeBots_MarkedAsBots()
        {
            const int botShipId = 1000;
            m_Context.RegisterScoreable(botShipId, new BotScoreable("NOVA", Color.white, 0));
            m_Context.RaiseShipKilled(m_Ace.PlayerID, botShipId);
            m_Runner.ForceEndMatch();

            Assert.That(MatchRunnerResults.TryCreateReport(m_Runner, out var report), Is.True);
            var entries = report.Result.Entries;
            Assert.That(entries.Count, Is.EqualTo(3));
            Assert.That(entries[0].Name, Is.EqualTo("NOVA"));
            Assert.That(entries[0].Value, Is.EqualTo(1f));
            Assert.That(entries[0].Pilots[0].IsBot, Is.True);
            Assert.That(entries[0].Pilots[0].Id, Is.EqualTo(-1), "A bot's id comes from its roster slot.");
            Assert.That(entries[1].Pilots[0].IsBot, Is.False);
        }

        [Test]
        public void StatsRecorder_CountsKillsDeathsAndBestStreak()
        {
            var stats = new MatchStatsRecorder();
            stats.Start(m_Context);
            m_Context.RaiseShipKilled(m_Ace.PlayerID, m_Zap.PlayerID);
            m_Context.RaiseShipKilled(m_Ace.PlayerID, m_Zap.PlayerID);
            m_Context.RaiseShipKilled(m_Zap.PlayerID, m_Ace.PlayerID);
            m_Context.RaiseShipKilled(m_Ace.PlayerID, m_Zap.PlayerID);
            m_Context.RaiseShipKilled(m_Ace.PlayerID, PlayerKilledEvent.NoKiller);
            stats.Stop();

            Assert.That(Stat(stats, MatchStatsRecorder.Kills, m_Zap), Is.EqualTo(3f));
            Assert.That(Stat(stats, MatchStatsRecorder.KillStreak, m_Zap), Is.EqualTo(2f), "ZAP's streak ended when ACE killed them.");
            Assert.That(Stat(stats, MatchStatsRecorder.Kills, m_Ace), Is.EqualTo(1f));
            Assert.That(Stat(stats, MatchStatsRecorder.Deaths, m_Ace), Is.EqualTo(4f));
            Assert.That(stats.TryGetStat("accuracy", m_Ace.PlayerID, out _), Is.False);

            // Kills after the end aren't recorded.
            m_Context.RaiseShipKilled(m_Ace.PlayerID, m_Zap.PlayerID);
            Assert.That(Stat(stats, MatchStatsRecorder.Kills, m_Zap), Is.EqualTo(3f));
        }

        private static float Stat(IMatchStats stats, string statId, IPlayer pilot)
        {
            Assert.That(stats.TryGetStat(statId, pilot.PlayerID, out float value), Is.True, statId);
            return value;
        }

        [UnityTest]
        public IEnumerator ForceEndMatch_Twice_EndsOnce()
        {
            m_Runner.ForceEndMatch();
            yield return null;
            m_Runner.ForceEndMatch();

            Assert.That(m_EndedCount, Is.EqualTo(1));
            Assert.That(m_Runner.HasEnded, Is.True);
        }

        [UnityTest]
        public IEnumerator AfterForceEnd_RunnerStopsTickingTheMode()
        {
            m_Runner.ForceEndMatch();
            yield return null;
            yield return null;

            Assert.That(m_EndedCount, Is.EqualTo(1));
            Assert.That(m_Runner.IsRunning, Is.False);
        }

        private sealed class FakePlayer : IPlayer
        {
            public FakePlayer(int id, string name)
            {
                PlayerID = id;
                PilotName = name;
            }

            public event Action PlayerInfoUpdated;
            public int PlayerID { get; private set; }
            public InputUser InputUser => default;
            public IAccount Account => null;
            public string PilotName { get; set; }
            public Color PlayerColor { get; set; } = Color.white;
            public GameObject SpawnedShip { get; set; }
            public CQC.Game.ShipDefinition.IShipDefinition SelectedShip { get; set; }

            void IPlayer.SetPlayerID(int playerID)
            {
                PlayerID = playerID;
                PlayerInfoUpdated?.Invoke();
            }
        }
    }
}
#endif
