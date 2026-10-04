using System.Reflection;
using Game.Player;
using NUnit.Framework;
using Unity.PlatformToolkit;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin.Tests
{
    [NoAutoStaticsCleanup]
    public sealed class PlayerReadyManagerTests
    {
        private static readonly FieldInfo s_InstanceField =
            typeof(LivePlayerDatabase).GetField("Instance", BindingFlags.Static | BindingFlags.NonPublic);

        private GameObject m_DatabaseObject;
        private LivePlayerDatabase m_Database;
        private GameObject m_ManagerObject;
        private PlayerReadyManager m_Manager;
        private LivePlayerDatabase m_PreviousDatabase;

        [SetUp]
        public void SetUp()
        {
            // LivePlayerDatabase.Instance is a domain-lifetime singleton other test classes may have left set;
            // swap it out so this test's own database (not a leftover from another test) is the one every
            // component under test resolves via IPlayerDatabase.Get().
            m_PreviousDatabase = (LivePlayerDatabase)s_InstanceField.GetValue(null);
            s_InstanceField.SetValue(null, null);

            m_DatabaseObject = new GameObject("Player Database Test");
            m_Database = m_DatabaseObject.AddComponent<LivePlayerDatabase>();
            s_InstanceField.SetValue(null, m_Database);

            m_ManagerObject = new GameObject("Ready Manager Test");
            m_Manager = m_ManagerObject.AddComponent<PlayerReadyManager>();

            // Edit Mode doesn't run the Unity lifecycle automatically (no Play Mode pump), so OnEnable -
            // which binds m_PlayerDatabase - has to be invoked by hand, same as other MonoBehaviour tests
            // in this codebase (e.g. NameUpdaterTests calling OnEnable directly).
            InvokeLifecycle(m_Manager, "OnEnable");
        }

        private static void InvokeLifecycle(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            method.Invoke(target, null);
        }

        [TearDown]
        public void TearDown()
        {
            if (m_Manager != null)
                InvokeLifecycle(m_Manager, "OnDisable");

            Object.DestroyImmediate(m_ManagerObject);
            Object.DestroyImmediate(m_DatabaseObject);
            s_InstanceField.SetValue(null, m_PreviousDatabase);
        }

        [Test]
        public void SetReady_MarksPlayerReady()
        {
            var player = new TestPlayer(1);
            m_Database.AddPlayer(player);

            m_Manager.SetReady(player, true);

            Assert.That(m_Manager.IsReady(player), Is.True);
            Assert.That(m_Manager.ReadyCount, Is.EqualTo(1));
        }

        [Test]
        public void SetReady_False_UnreadiesPlayer()
        {
            // Two players, only one ready: AllReady is false, so un-readying is allowed.
            var player1 = new TestPlayer(1);
            var player2 = new TestPlayer(2);
            m_Database.AddPlayer(player1);
            m_Database.AddPlayer(player2);
            m_Manager.SetReady(player1, true);

            m_Manager.SetReady(player1, false);

            Assert.That(m_Manager.IsReady(player1), Is.False);
        }

        [Test]
        public void SetReady_False_IsIgnoredForASoloReadyPlayer()
        {
            // A lone player readying up satisfies AllReady immediately, which locks them in by design.
            var player = new TestPlayer(1);
            m_Database.AddPlayer(player);
            m_Manager.SetReady(player, true);

            m_Manager.SetReady(player, false);

            Assert.That(m_Manager.IsReady(player), Is.True);
        }

        [Test]
        public void AllReady_FalseWithNoPlayers()
        {
            Assert.That(m_Manager.AllReady, Is.False);
        }

        [Test]
        public void AllReady_TrueWhenEveryPlayerIsReady()
        {
            var player1 = new TestPlayer(1);
            var player2 = new TestPlayer(2);
            m_Database.AddPlayer(player1);
            m_Database.AddPlayer(player2);

            m_Manager.SetReady(player1, true);
            Assert.That(m_Manager.AllReady, Is.False);

            m_Manager.SetReady(player2, true);
            Assert.That(m_Manager.AllReady, Is.True);
        }

        [Test]
        public void SetReady_False_IsIgnoredWhenAllPlayersAreReady()
        {
            var player1 = new TestPlayer(1);
            var player2 = new TestPlayer(2);
            m_Database.AddPlayer(player1);
            m_Database.AddPlayer(player2);
            m_Manager.SetReady(player1, true);
            m_Manager.SetReady(player2, true);

            m_Manager.SetReady(player1, false);

            Assert.That(m_Manager.IsReady(player1), Is.True, "Un-ready should be blocked once everyone is ready.");
        }

        [Test]
        public void RemovingPlayer_ClearsReadyState()
        {
            var player = new TestPlayer(1);
            m_Database.AddPlayer(player);
            m_Manager.SetReady(player, true);

            m_Database.RemovePlayer(player);

            Assert.That(m_Manager.IsReady(player), Is.False);
        }

        [Test]
        public void IsNameUiOpen_FalseByDefault()
        {
            var player = new TestPlayer(1);
            m_Database.AddPlayer(player);

            Assert.That(m_Manager.IsNameUiOpen(player), Is.False);
        }

        [Test]
        public void SetNameUiOpen_TrueThenFalse_TogglesReportedState()
        {
            var player = new TestPlayer(1);
            m_Database.AddPlayer(player);

            m_Manager.SetNameUiOpen(player, true);
            Assert.That(m_Manager.IsNameUiOpen(player), Is.True);

            m_Manager.SetNameUiOpen(player, false);
            Assert.That(m_Manager.IsNameUiOpen(player), Is.False);
        }

        [Test]
        public void RemovingPlayer_ClearsNameUiOpenState()
        {
            var player = new TestPlayer(1);
            m_Database.AddPlayer(player);
            m_Manager.SetNameUiOpen(player, true);

            m_Database.RemovePlayer(player);

            Assert.That(m_Manager.IsNameUiOpen(player), Is.False);
        }

        [Test]
        public void WasLeaveConsumed_TrueOnlyDuringSameFrameItWasConsumed()
        {
            var player = new TestPlayer(1);
            m_Database.AddPlayer(player);

            Assert.That(m_Manager.WasLeaveConsumed(player), Is.False);

            m_Manager.ConsumeLeave(player);

            Assert.That(m_Manager.WasLeaveConsumed(player), Is.True);
        }

        private sealed class TestPlayer : IPlayer
        {
            public UnityEngine.Color PlayerColor { get; set; }
            public TestPlayer(int playerID)
            {
                PlayerID = playerID;
            }

            public int PlayerID { get; private set; }
            public UnityEngine.InputSystem.Users.InputUser InputUser => default;
            public IAccount Account { get; }
            public string PilotName { get; set; }
            public GameObject SpawnedShip { get; set; }
            public global::CQC.Game.ShipDefinition.IShipDefinition SelectedShip { get; set; }

            public event System.Action PlayerInfoUpdated
            {
                add { }
                remove { }
            }

            public void SetPlayerID(int playerID)
            {
                PlayerID = playerID;
            }
        }
    }
}
