using System.Reflection;
using Game.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Users;
using UnityEngine.SceneManagement;

namespace CQC.Game.Menu.PlayerJoin.Tests
{
    public sealed class PlayerJoinAndLeaveMonitorTests
    {
        private GameObject m_DatabaseObject;
        private LivePlayerDatabase m_Database;
        private GameObject m_MonitorObject;
        private InputActionAsset m_Actions;
        private InputActionReference m_JoinActionReference;
        private InputActionReference m_LeaveActionReference;
        private readonly System.Collections.Generic.List<InputDevice> m_Devices = new();
        private Scene m_PreviousScene;
        private Scene m_TestScene;

        [SetUp]
        public void SetUp()
        {
            m_PreviousScene = SceneManager.GetActiveScene();
            m_TestScene = SceneManager.CreateScene(nameof(PlayerJoinAndLeaveMonitorTests));
            SceneManager.SetActiveScene(m_TestScene);

            m_DatabaseObject = new GameObject("Player Database Test");
            m_Database = m_DatabaseObject.AddComponent<LivePlayerDatabase>();

            m_Actions = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap joinLeaveMap = m_Actions.AddActionMap("JoinLeave");
            InputAction joinAction = joinLeaveMap.AddAction("Join", InputActionType.Button, "<Keyboard>/h");
            InputAction leaveAction = joinLeaveMap.AddAction("Leave", InputActionType.Button, "<Keyboard>/h");
            m_JoinActionReference = InputActionReference.Create(joinAction);
            m_LeaveActionReference = InputActionReference.Create(leaveAction);
        }

        [TearDown]
        public void TearDown()
        {
            if (m_MonitorObject != null)
                Object.DestroyImmediate(m_MonitorObject);
            if (m_DatabaseObject != null)
                Object.DestroyImmediate(m_DatabaseObject);

            while (InputUser.all.Count > 0)
                InputUser.all[0].UnpairDevicesAndRemoveUser();

            foreach (InputDevice device in m_Devices)
                InputSystem.RemoveDevice(device);

            Object.DestroyImmediate(m_JoinActionReference);
            Object.DestroyImmediate(m_LeaveActionReference);
            Object.DestroyImmediate(m_Actions);

            if (m_PreviousScene.IsValid() && m_PreviousScene.isLoaded)
                SceneManager.SetActiveScene(m_PreviousScene);
            if (m_TestScene.IsValid() && m_TestScene.isLoaded)
                SceneManager.UnloadSceneAsync(m_TestScene);
        }

        [Test]
        public void JoinAction_RegistersPlayerForTheUnpairedDevice()
        {
            Keyboard keyboard = AddKeyboard();
            CreateJoinMonitorAndRegistrar();

            Press(keyboard, Key.H);
            Release(keyboard);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
            Assert.That(m_Database.Players[0].InputUser.valid, Is.True);
            Assert.That(m_Database.Players[0].InputUser.pairedDevices, Has.Member(keyboard));
        }

        [Test]
        public void LeaveAction_RemovesNewlyJoinedPlayerAndInputUser()
        {
            Keyboard keyboard = AddKeyboard();
            CreateJoinMonitorAndRegistrar();
            CreateLeaveMonitor();

            Press(keyboard, Key.H);
            Release(keyboard);
            IPlayer player = m_Database.Players[0];

            Press(keyboard, Key.H);
            Release(keyboard);

            Assert.That(m_Database.PlayerCount, Is.Zero);
            Assert.That(player.InputUser.valid, Is.False);
        }

        [Test]
        public void LeaveAction_IgnoresAnUnpairedDevice()
        {
            Keyboard playerKeyboard = AddKeyboard();
            Keyboard otherKeyboard = AddKeyboard();
            RegisterPlayer(playerKeyboard);
            CreateLeaveMonitor();

            Press(otherKeyboard, Key.H);
            Release(otherKeyboard);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
        }

        [Test]
        public void LeaveAction_TracksPlayersRegisteredBeforeTheMonitorIsEnabled()
        {
            Keyboard keyboard = AddKeyboard();
            IPlayer player = RegisterPlayer(keyboard);
            CreateLeaveMonitor();

            Press(keyboard, Key.H);
            Release(keyboard);

            Assert.That(m_Database.PlayerCount, Is.Zero);
            Assert.That(player.InputUser.valid, Is.False);
        }

        [Test]
        public void LeaveAction_DoesNothingWhileTheMonitorIsDisabled()
        {
            Keyboard keyboard = AddKeyboard();
            RegisterPlayer(keyboard);
            PlayerLeaveMonitor monitor = CreateLeaveMonitor();
            monitor.gameObject.SetActive(false);

            Press(keyboard, Key.H);
            Release(keyboard);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
        }

        [Test]
        public void LeaveAction_DoesNothingWhileTheDatabaseIsLocked()
        {
            Keyboard keyboard = AddKeyboard();
            RegisterPlayer(keyboard);
            CreateLeaveMonitor();
            m_Database.Lock();

            Press(keyboard, Key.H);
            Release(keyboard);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
        }

        [Test]
        public void DeviceDisconnect_RemovesTheRegisteredPlayer()
        {
            Keyboard keyboard = AddKeyboard();
            IPlayer player = RegisterPlayer(keyboard);
            PlayerLeaveMonitor monitor = CreateLeaveMonitor();

            NotifyDeviceDisconnected(monitor, keyboard);

            Assert.That(m_Database.PlayerCount, Is.Zero);
            Assert.That(player.InputUser.valid, Is.False);
        }

        private void CreateJoinMonitorAndRegistrar()
        {
            m_MonitorObject = new GameObject("Player Monitors");
            m_MonitorObject.SetActive(false);

            PlayerJoinMonitor joinMonitor = m_MonitorObject.AddComponent<PlayerJoinMonitor>();
            SetField(joinMonitor, "joinAction", m_JoinActionReference);
            PlayerRegistar registar = m_MonitorObject.AddComponent<PlayerRegistar>();
            SetField(registar, "monitor", joinMonitor);
            m_MonitorObject.SetActive(true);
        }

        private PlayerLeaveMonitor CreateLeaveMonitor()
        {
            if (m_MonitorObject == null)
            {
                m_MonitorObject = new GameObject("Player Monitors");
                m_MonitorObject.SetActive(false);
            }
            else
            {
                m_MonitorObject.SetActive(false);
            }

            PlayerLeaveMonitor monitor = m_MonitorObject.AddComponent<PlayerLeaveMonitor>();
            SetField(monitor, "leaveAction", m_LeaveActionReference);
            m_MonitorObject.SetActive(true);
            return monitor;
        }

        private IPlayer RegisterPlayer(InputDevice device)
        {
            InputUser inputUser = InputUser.CreateUserWithoutPairedDevices();
            inputUser = InputUser.PerformPairingWithDevice(device, inputUser);
            return m_Database.RegisterPlayer(inputUser);
        }

        private Keyboard AddKeyboard()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            m_Devices.Add(keyboard);
            return keyboard;
        }

        private static void Press(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            InputSystem.Update();
        }

        private static void Release(Keyboard keyboard)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
        }

        private static void NotifyDeviceDisconnected(PlayerLeaveMonitor monitor, InputDevice device)
        {
            MethodInfo method = typeof(PlayerLeaveMonitor).GetMethod("OnDeviceChange",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, "Could not find the device-change handler.");
            method.Invoke(monitor, new object[] { device, InputDeviceChange.Disconnected });
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Could not find {fieldName} on {target.GetType().Name}.");
            field.SetValue(target, value);
        }
    }
}
