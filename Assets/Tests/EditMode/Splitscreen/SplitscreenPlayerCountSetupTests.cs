using System;
using System.Collections.Generic;
using System.Reflection;
using CQC.Game.Loading;
using Game.Player;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Splitscreen.Tests
{
    public sealed class SplitscreenPlayerCountSetupTests
    {
        private static readonly FieldInfo PlayerCountField = typeof(SplitscreenController)
            .GetField("playerCount", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo PlayersField = typeof(SplitscreenController)
            .GetField("m_Players", BindingFlags.Instance | BindingFlags.NonPublic);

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
        public void RemovePlayerAt_RemovesRequestedPlayerAndCompactsRemainingPlayers()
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
                controller.RemovePlayerAt(2);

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
        public void RemovePlayerAt_RejectsAnIndexOutsideTheConfiguredPlayers(int playerIndex)
        {
            var controllerObject = new GameObject("Inactive Splitscreen Controller Test");
            controllerObject.SetActive(false);

            try
            {
                var controller = controllerObject.AddComponent<SplitscreenController>();
                controller.SetupForPlayers(new List<IPlayer> { new TestPlayer(1), new TestPlayer(2), new TestPlayer(3) });

                Assert.That(() => controller.RemovePlayerAt(playerIndex), Throws.TypeOf<ArgumentOutOfRangeException>());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        [Test]
        public void RemovePlayerAt_RemovingTheLastPlayerLeavesNoPlayers()
        {
            var controllerObject = new GameObject("Inactive Splitscreen Controller Test");
            controllerObject.SetActive(false);

            try
            {
                var controller = controllerObject.AddComponent<SplitscreenController>();
                controller.SetupForPlayers(new List<IPlayer> { new TestPlayer(1) });

                controller.RemovePlayerAt(0);

                Assert.That(PlayerCountField.GetValue(controller), Is.Zero);
                Assert.That(PlayersField.GetValue(controller), Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        private sealed class TestPlayer : IPlayer
        {
            public TestPlayer(int playerID)
            {
                PlayerID = playerID;
            }

            public int PlayerID { get; private set; }
            public UnityEngine.InputSystem.Users.InputUser InputUser => default;
            public GameObject SpawnedShip { get; set; }

            public void SetPlayerID(int playerID)
            {
                PlayerID = playerID;
            }
        }
    }
}
