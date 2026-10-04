using System;
using System.Collections.Generic;
using System.Reflection;
using CQC.Game.Loading;
using CQC.Game.Menu.PlayerJoin;
using Game.Player;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using Unity.PlatformToolkit;
using UnityEngine;

namespace CQC.Game.Splitscreen.Tests
{
    [NoAutoStaticsCleanup]
    public sealed class SplitscreenPlayerCountSetupTests
    {
        private static readonly FieldInfo PlayerCountField = typeof(SplitscreenController)
            .GetField("playerCount", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo PlayersField = typeof(SplitscreenController)
            .GetField("m_Players", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo JoinViewSplitscreenField = typeof(PlayerJoinViewCreator)
            .GetField("splitscreenController", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo NoPlayerScreenField = typeof(PlayerJoinViewCreator)
            .GetField("noPlayerScreen", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo StartsPPVolumeField = typeof(PlayerJoinViewCreator)
            .GetField("startsPPVolume", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo JoinViewOnEnableMethod = typeof(PlayerJoinViewCreator)
            .GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo JoinViewOnDisableMethod = typeof(PlayerJoinViewCreator)
            .GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo JoinViewLateUpdateMethod = typeof(PlayerJoinViewCreator)
            .GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo LivePlayerDatabaseInstanceField = typeof(LivePlayerDatabase)
            .GetField("Instance", BindingFlags.Static | BindingFlags.NonPublic);

        [Test]
        public void SetupForPlayers_AppliesPlayerCountBeforeAwake()
        {
            var controllerObject = new GameObject("Inactive Splitscreen Controller Test");
            controllerObject.SetActive(false);

            try
            {
                var controller = controllerObject.AddComponent<SplitscreenController>();

                ((IRequiresPlayerCountSetup)controller).SetupForPlayers(4);

                Assert.That(PlayerCountField, Is.Not.Null);
                Assert.That(PlayerCountField.GetValue(controller), Is.EqualTo(4));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        [Test]
        public void SetupForPlayers_AcceptsZeroPlayersBeforeAwake()
        {
            var controllerObject = new GameObject("Inactive Splitscreen Controller Test");
            controllerObject.SetActive(false);

            try
            {
                var controller = controllerObject.AddComponent<SplitscreenController>();

                ((IRequiresPlayerCountSetup)controller).SetupForPlayers(0);

                Assert.That(PlayerCountField.GetValue(controller), Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        [Test]
        public void SetupForPlayers_InvokesPlayerCountChangedOnlyWhenTheCountChanges()
        {
            var controllerObject = new GameObject("Inactive Splitscreen Controller Test");
            controllerObject.SetActive(false);

            try
            {
                var controller = controllerObject.AddComponent<SplitscreenController>();
                var receivedPlayerCounts = new List<int>();
                controller.PlayerCountChanged += receivedPlayerCounts.Add;

                controller.SetupForPlayers(2);
                controller.SetupForPlayers(2);
                controller.SetupForPlayers(4);

                Assert.That(receivedPlayerCounts, Is.EqualTo(new[] { 2, 4 }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        [Test]
        public void RemovePlayerAtIndex_RemovesRequestedPlayerAndCompactsRemainingPlayers()
        {
            var controllerObject = new GameObject("Inactive Splitscreen Controller Test");
            controllerObject.SetActive(false);

            try
            {
                var controller = controllerObject.AddComponent<SplitscreenController>();
                var first = new TestPlayer(1);
                var second = new TestPlayer(2);
                var removed = new TestPlayer(3);
                var fourth = new TestPlayer(4);

                controller.SetupForPlayers(new List<IPlayer> { first, second, removed, fourth });
                controller.RemovePlayerAtIndex(2);

                Assert.That(PlayerCountField.GetValue(controller), Is.EqualTo(3));
                Assert.That(PlayersField.GetValue(controller), Is.EqualTo(new IPlayer[] { first, second, fourth }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        [TestCase(-1)]
        [TestCase(3)]
        public void RemovePlayerAtIndex_RejectsAnIndexOutsideTheConfiguredPlayers(int playerIndex)
        {
            var controllerObject = new GameObject("Inactive Splitscreen Controller Test");
            controllerObject.SetActive(false);

            try
            {
                var controller = controllerObject.AddComponent<SplitscreenController>();
                controller.SetupForPlayers(new List<IPlayer> { new TestPlayer(1), new TestPlayer(2), new TestPlayer(3) });

                Assert.That(() => controller.RemovePlayerAtIndex(playerIndex), Throws.TypeOf<ArgumentOutOfRangeException>());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        [Test]
        public void RemovePlayerAtIndex_RemovingTheLastPlayerLeavesNoPlayers()
        {
            var controllerObject = new GameObject("Inactive Splitscreen Controller Test");
            controllerObject.SetActive(false);

            try
            {
                var controller = controllerObject.AddComponent<SplitscreenController>();
                controller.SetupForPlayers(new List<IPlayer> { new TestPlayer(1) });

                controller.RemovePlayerAtIndex(0);

                Assert.That(PlayerCountField.GetValue(controller), Is.Zero);
                Assert.That(PlayersField.GetValue(controller), Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        [Test]
        public void PlayerJoinViewCreator_RemovingTheLastPlayerRestoresNoPlayerScreen()
        {
            var controllerObject = new GameObject("Inactive Splitscreen Controller Test");
            var creatorObject = new GameObject("Inactive Player Join View Creator Test");
            var noPlayerScreen = new GameObject("No Players Screen Test");
            var startsPPVolume = new GameObject("Starts PP Volume Test");
            var databaseObject = new GameObject("Player Database Test");
            controllerObject.SetActive(false);
            creatorObject.SetActive(false);
            PlayerJoinViewCreator creator = null;

            try
            {
                var controller = controllerObject.AddComponent<SplitscreenController>();
                creator = creatorObject.AddComponent<PlayerJoinViewCreator>();
                var database = databaseObject.AddComponent<LivePlayerDatabase>();
                var player = new TestPlayer(1);
                LivePlayerDatabaseInstanceField.SetValue(null, database);
                database.AddPlayer(player);

                JoinViewSplitscreenField.SetValue(creator, controller);
                NoPlayerScreenField.SetValue(creator, noPlayerScreen);
                StartsPPVolumeField.SetValue(creator, startsPPVolume);
                JoinViewOnEnableMethod.Invoke(creator, null);

                Assert.That(noPlayerScreen.activeSelf, Is.False);
                Assert.That(startsPPVolume.activeSelf, Is.False);

                database.RemovePlayer(player);
                JoinViewLateUpdateMethod.Invoke(creator, null);

                Assert.That(controller.PlayerCount, Is.Zero);
                Assert.That(noPlayerScreen.activeSelf, Is.True);
                Assert.That(startsPPVolume.activeSelf, Is.True);
            }
            finally
            {
                if (creator != null)
                    JoinViewOnDisableMethod.Invoke(creator, null);

                LivePlayerDatabaseInstanceField.SetValue(null, null);
                UnityEngine.Object.DestroyImmediate(creatorObject);
                UnityEngine.Object.DestroyImmediate(databaseObject);
                UnityEngine.Object.DestroyImmediate(noPlayerScreen);
                UnityEngine.Object.DestroyImmediate(startsPPVolume);
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        private sealed class TestPlayer : IPlayer
        {
            public UnityEngine.Color PlayerColor { get; set; }
            public TestPlayer(int playerID)
            {
                PlayerID = playerID;
            }

            public event Action PlayerInfoUpdated;

            public int PlayerID { get; private set; }
            public UnityEngine.InputSystem.Users.InputUser InputUser => default;
            public IAccount Account { get; }
            public string PilotName { get; set; }
            public GameObject SpawnedShip { get; set; }
            public global::CQC.Game.ShipDefinition.IShipDefinition SelectedShip { get; set; }

            public void SetPlayerID(int playerID)
            {
                PlayerID = playerID;
                PlayerInfoUpdated?.Invoke();
            }
        }
    }
}
