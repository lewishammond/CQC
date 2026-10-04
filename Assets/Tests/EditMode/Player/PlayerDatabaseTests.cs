using System;
using Game.Player;
using NUnit.Framework;
using Unity.PlatformToolkit;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Player.Tests
{
    public sealed class PlayerDatabaseTests
    {
        private GameObject m_DatabaseObject;
        private LivePlayerDatabase m_Database;
        private readonly System.Collections.Generic.List<InputDevice> m_Devices = new();

        [SetUp]
        public void SetUp()
        {
            m_DatabaseObject = new GameObject("Player Database Test");
            m_Database = m_DatabaseObject.AddComponent<LivePlayerDatabase>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(m_DatabaseObject);

            while (InputUser.all.Count > 0)
                InputUser.all[0].UnpairDevicesAndRemoveUser();

            foreach (InputDevice device in m_Devices)
                InputSystem.RemoveDevice(device);
        }

        [Test]
        public void GetNextPlayerId_ReturnsFirstAvailableSlot()
        {
            m_Database.AddPlayer(new TestPlayer(1));
            m_Database.AddPlayer(new TestPlayer(3));

            Assert.That(m_Database.GetNextPlayerId(), Is.EqualTo(2));
        }

        [Test]
        public void Players_ProvidesOrderedRosterAndLookup()
        {
            var first = new TestPlayer(1);
            var third = new TestPlayer(3);

            m_Database.AddPlayer(third);
            m_Database.AddPlayer(first);

            Assert.That(m_Database.Players, Is.EqualTo(new IPlayer[] { first, third }));
            Assert.That(m_Database.TryGetPlayer(3, out var found), Is.True);
            Assert.That(found, Is.SameAs(third));
            Assert.That(m_Database.TryGetPlayer(2, out _), Is.False);
        }

        [Test]
        public void AddPlayer_RaisesPlayerAddedWithNewPlayer()
        {
            var player = new TestPlayer(1);
            IPlayer addedPlayer = null;
            m_Database.PlayerAdded += added => addedPlayer = added;

            m_Database.AddPlayer(player);

            Assert.That(addedPlayer, Is.SameAs(player));
        }

        [Test]
        public void RemovePlayer_RaisesPlayerRemovedWithRemovedPlayer()
        {
            var player = new TestPlayer(1);
            IPlayer removedPlayer = null;
            m_Database.PlayerRemoved += removed => removedPlayer = removed;
            m_Database.AddPlayer(player);

            m_Database.RemovePlayer(player);

            Assert.That(removedPlayer, Is.SameAs(player));
        }

        [Test]
        public void DoesPlayerExist_ReturnsTrueOnlyForRegisteredPlayerInstance()
        {
            var player = new TestPlayer(1);
            m_Database.AddPlayer(player);

            Assert.That(m_Database.DoesPlayerExist(player), Is.True);
            Assert.That(m_Database.DoesPlayerExist(new TestPlayer(1)), Is.False);
            Assert.That(m_Database.DoesPlayerExist(null), Is.False);
        }

        [Test]
        public void RemovePlayer_CompactsRemainingIds()
        {
            var first = new TestPlayer(1);
            var removed = new TestPlayer(2);
            var third = new TestPlayer(3);
            var fourth = new TestPlayer(4);

            m_Database.AddPlayer(first);
            m_Database.AddPlayer(removed);
            m_Database.AddPlayer(third);
            m_Database.AddPlayer(fourth);

            m_Database.RemovePlayer(removed);

            Assert.That(first.PlayerID, Is.EqualTo(1));
            Assert.That(third.PlayerID, Is.EqualTo(2));
            Assert.That(fourth.PlayerID, Is.EqualTo(3));
            Assert.That(m_Database.PlayerCount, Is.EqualTo(3));
            Assert.That(m_Database.GetNextPlayerId(), Is.EqualTo(4));
        }

        [Test]
        public void RemovePlayer_RaisesPlayerInfoUpdatedOnSurvivorsWithChangedIds()
        {
            var first = new TestPlayer(1);
            var removed = new TestPlayer(2);
            var third = new TestPlayer(3);

            m_Database.AddPlayer(first);
            m_Database.AddPlayer(removed);
            m_Database.AddPlayer(third);

            var firstUpdated = false;
            var thirdUpdated = false;
            first.PlayerInfoUpdated += () => firstUpdated = true;
            third.PlayerInfoUpdated += () => thirdUpdated = true;

            m_Database.RemovePlayer(removed);

            Assert.That(firstUpdated, Is.False);
            Assert.That(thirdUpdated, Is.True);
        }

        [Test]
        public void RemovePlayer_RejectsDifferentPlayerWithSameId()
        {
            m_Database.AddPlayer(new TestPlayer(1));

            Assert.That(() => m_Database.RemovePlayer(new TestPlayer(1)),
                Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void Lock_PreventsPlayerMutationsUntilUnlocked()
        {
            m_Database.AddPlayer(new TestPlayer(1));
            m_Database.Lock();

            Assert.That(() => m_Database.AddPlayer(new TestPlayer(2)),
                Throws.TypeOf<InvalidOperationException>());
            Assert.That(() => m_Database.RemovePlayer(new TestPlayer(1)),
                Throws.TypeOf<InvalidOperationException>());
            Assert.That(() => m_Database.ResetPlayers(),
                Throws.TypeOf<InvalidOperationException>());

            m_Database.Unlock();
            Assert.That(m_Database.GetNextPlayerId(), Is.EqualTo(2));
        }

        [Test]
        public void LockAndUnlock_RejectInvalidStateTransitions()
        {
            Assert.That(() => m_Database.Unlock(), Throws.TypeOf<InvalidOperationException>());

            m_Database.Lock();
            Assert.That(() => m_Database.Lock(), Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void RemovePlayersWithDisconnectedControllers_RemovesAndUnpairsOnlyAffectedPlayers()
        {
            Keyboard connectedKeyboard = AddKeyboard();
            Keyboard disconnectedKeyboard = AddKeyboard();
            IPlayer connectedPlayer = RegisterPlayer(connectedKeyboard);
            IPlayer disconnectedPlayer = RegisterPlayer(disconnectedKeyboard);

            InputSystem.RemoveDevice(disconnectedKeyboard);
            m_Devices.Remove(disconnectedKeyboard);

            m_Database.RemovePlayersWithDisconnectedControllers();

            Assert.That(m_Database.Players, Is.EqualTo(new[] { connectedPlayer }));
            Assert.That(connectedPlayer.PlayerID, Is.EqualTo(1));
            Assert.That(disconnectedPlayer.InputUser.valid, Is.False);
        }

        private Keyboard AddKeyboard()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            m_Devices.Add(keyboard);
            return keyboard;
        }

        private IPlayer RegisterPlayer(InputDevice device)
        {
            InputUser inputUser = InputUser.CreateUserWithoutPairedDevices();
            inputUser = InputUser.PerformPairingWithDevice(device, inputUser);
            return m_Database.RegisterPlayer(inputUser);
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
