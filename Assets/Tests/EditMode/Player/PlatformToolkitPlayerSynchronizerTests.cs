using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CQC.Game.Menu.PlayerJoin;
using Game.Player;
using NUnit.Framework;
using Unity.PlatformToolkit;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Player.Tests
{
    public sealed class PlatformToolkitPlayerSynchronizerTests
    {
        private GameObject m_DatabaseObject;
        private LivePlayerDatabase m_Database;
        private readonly List<InputDevice> m_Devices = new();

        [SetUp]
        public void SetUp()
        {
            m_DatabaseObject = new GameObject("Platform Toolkit Player Database Test");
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
        public void Synchronize_PcWithoutAccounts_PreservesManuallyRegisteredPlayer()
        {
            var device = AddGamepad();
            var inputUser = InputUser.CreateUserWithoutPairedDevices();
            InputUser.PerformPairingWithDevice(device, inputUser);
            var player = m_Database.RegisterPlayer(inputUser);

            PlatformToolkitPlayerSynchronizer.Synchronize(m_Database, Array.Empty<IAccount>(), _ => null);

            Assert.That(m_Database.Players, Is.EqualTo(new[] { player }));
        }

        [Test]
        public void Synchronize_ConsoleAccountControllerPairing_AddsRemovesAndRestoresPlayer()
        {
            var account = new TestAccount();
            var device = AddGamepad();
            InputDevice ownedDevice = device;

            PlatformToolkitPlayerSynchronizer.Synchronize(m_Database, new[] { account }, _ => ownedDevice);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
            Assert.That(m_Database.Players[0].Account, Is.SameAs(account));
            Assert.That(m_Database.Players[0].InputUser.pairedDevices, Contains.Item(device));

            ownedDevice = null;
            PlatformToolkitPlayerSynchronizer.Synchronize(m_Database, new[] { account }, _ => ownedDevice);

            Assert.That(m_Database.Players, Is.Empty);

            ownedDevice = device;
            PlatformToolkitPlayerSynchronizer.Synchronize(m_Database, new[] { account }, _ => ownedDevice);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
            Assert.That(m_Database.Players[0].Account, Is.SameAs(account));
            Assert.That(m_Database.Players[0].InputUser.pairedDevices, Contains.Item(device));
        }

        private Gamepad AddGamepad()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            m_Devices.Add(gamepad);
            return gamepad;
        }

        private sealed class TestAccount : IAccount
        {
            public AccountState State => AccountState.SignedIn;
            public Task<bool> SignOut() => throw new NotSupportedException();
            public Task<string> GetName() => throw new NotSupportedException();
            public Task<Texture2D> GetPicture() => throw new NotSupportedException();
            public bool HasAttribute<T>(string attributeName) => false;
            public Task<ISavingSystem> GetSavingSystem() => throw new NotSupportedException();
            public Task<IAchievementSystem> GetAchievementSystem() => throw new NotSupportedException();
        }
    }
}
