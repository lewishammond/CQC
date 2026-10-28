using System.Reflection;
using Game.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Menu.PlayerJoin.Tests
{
    public sealed class PlayerJoinAndLeaveMonitorTests : InputTestFixture
    {
        private GameObject m_DatabaseObject;
        private LivePlayerDatabase m_Database;
        private GameObject m_MonitorObject;
        private InputActionAsset m_Actions;
        private InputActionReference m_JoinActionReference;
        private InputActionReference m_LeaveActionReference;
        private readonly System.Collections.Generic.List<InputDevice> m_Devices = new();
        private LivePlayerDatabase m_PreviousDatabase;

        public override void Setup()
        {
            base.Setup();

            FieldInfo instanceField = typeof(LivePlayerDatabase).GetField("Instance",
                BindingFlags.Static | BindingFlags.NonPublic);
            m_PreviousDatabase = (LivePlayerDatabase)instanceField.GetValue(null);
            instanceField.SetValue(null, null);

            m_DatabaseObject = new GameObject("Player Database Test");
            m_Database = m_DatabaseObject.AddComponent<LivePlayerDatabase>();
            instanceField.SetValue(null, m_Database);

            m_Actions = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap joinLeaveMap = m_Actions.AddActionMap("JoinLeave");
            InputAction joinAction = joinLeaveMap.AddAction("Join", InputActionType.Button, "<Keyboard>/h");
            joinAction.AddBinding("<Gamepad>/buttonSouth");
            InputAction leaveAction = joinLeaveMap.AddAction("Leave", InputActionType.Button, "<Keyboard>/j");
            m_JoinActionReference = InputActionReference.Create(joinAction);
            m_LeaveActionReference = InputActionReference.Create(leaveAction);
        }

        public override void TearDown()
        {
            if (m_MonitorObject != null)
            {
                foreach (PlayerJoinMonitor monitor in m_MonitorObject.GetComponents<PlayerJoinMonitor>())
                    monitor.StopListening();
                foreach (PlayerLeaveMonitor monitor in m_MonitorObject.GetComponents<PlayerLeaveMonitor>())
                {
                    monitor.StopListening();
                    InvokeLifecycle(monitor, "OnDisable");
                }
                foreach (PlayerRegistar registar in m_MonitorObject.GetComponents<PlayerRegistar>())
                    InvokeLifecycle(registar, "OnDisable");
            }

            if (m_MonitorObject != null)
                Object.DestroyImmediate(m_MonitorObject);
            if (m_DatabaseObject != null)
                Object.DestroyImmediate(m_DatabaseObject);

            typeof(LivePlayerDatabase).GetField("Instance", BindingFlags.Static | BindingFlags.NonPublic)
                .SetValue(null, m_PreviousDatabase);

            while (InputUser.all.Count > 0)
                InputUser.all[0].UnpairDevicesAndRemoveUser();

            foreach (InputDevice device in m_Devices)
                InputSystem.RemoveDevice(device);

            Object.DestroyImmediate(m_JoinActionReference);
            Object.DestroyImmediate(m_LeaveActionReference);
            Object.DestroyImmediate(m_Actions);

            base.TearDown();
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

            Press(keyboard, Key.J);
            Release(keyboard);

            Assert.That(m_Database.PlayerCount, Is.Zero);
            Assert.That(player.InputUser.valid, Is.False);
        }

        [Test]
        public void JoinAction_RegistersAGamepadAsTheFirstPlayer()
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            m_Devices.Add(gamepad);
            AddKeyboard();
            CreateJoinMonitorAndRegistrar();

            Press(gamepad.buttonSouth);
            Release(gamepad.buttonSouth);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
            Assert.That(m_Database.Players[0].InputUser.pairedDevices, Has.Member(gamepad));
        }

        [Test]
        public void LeaveAction_WithNobodyJoined_RequestsBack()
        {
            Keyboard keyboard = AddKeyboard();
            PlayerLeaveMonitor monitor = CreateLeaveMonitor();
            int requests = 0;
            monitor.BackRequested += () => requests++;

            Press(keyboard, Key.J);
            Release(keyboard);

            Assert.That(requests, Is.EqualTo(1));
        }

        [Test]
        public void LeaveAction_WhileSomeoneHasJoined_DoesNotRequestBack()
        {
            Keyboard playerKeyboard = AddKeyboard();
            Keyboard otherKeyboard = AddKeyboard();
            RegisterPlayer(playerKeyboard);
            PlayerLeaveMonitor monitor = CreateLeaveMonitor();
            int requests = 0;
            monitor.BackRequested += () => requests++;

            Press(otherKeyboard, Key.J);
            Release(otherKeyboard);
            Press(playerKeyboard, Key.J);
            Release(playerKeyboard);

            Assert.That(requests, Is.Zero);
            Assert.That(m_Database.PlayerCount, Is.Zero);
        }

        [Test]
        public void LeaveAction_IgnoresAnUnpairedDevice()
        {
            Keyboard playerKeyboard = AddKeyboard();
            Keyboard otherKeyboard = AddKeyboard();
            RegisterPlayer(playerKeyboard);
            CreateLeaveMonitor();

            Press(otherKeyboard, Key.J);
            Release(otherKeyboard);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
        }

        [Test]
        public void LeaveAction_TracksPlayersRegisteredBeforeTheMonitorIsEnabled()
        {
            Keyboard keyboard = AddKeyboard();
            IPlayer player = RegisterPlayer(keyboard);
            CreateLeaveMonitor();

            Press(keyboard, Key.J);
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
            monitor.StopListening();
            InvokeLifecycle(monitor, "OnDisable");

            Press(keyboard, Key.J);
            Release(keyboard);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
        }

        [Test]
        public void LeaveAction_SuppressedWhilePlayerHasNameUiOpen()
        {
            Keyboard keyboard = AddKeyboard();
            IPlayer player = RegisterPlayer(keyboard);
            PlayerLeaveMonitor monitor = CreateLeaveMonitor();
            PlayerReadyManager readyManager = m_MonitorObject.AddComponent<PlayerReadyManager>();
            InvokeLifecycle(readyManager, "OnEnable");
            SetField(monitor, "readyManager", readyManager);
            readyManager.SetNameUiOpen(player, true);

            Press(keyboard, Key.J);
            Release(keyboard);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1), "Leave should be suppressed while the name UI is open.");
            Assert.That(player.InputUser.valid, Is.True);

            readyManager.SetNameUiOpen(player, false);

            Press(keyboard, Key.J);
            Release(keyboard);

            Assert.That(m_Database.PlayerCount, Is.Zero, "Leave should work again once the name UI is closed.");

            InvokeLifecycle(readyManager, "OnDisable");
        }

        [Test]
        public void LeaveAction_DoesNothingWhileTheDatabaseIsLocked()
        {
            Keyboard keyboard = AddKeyboard();
            RegisterPlayer(keyboard);
            CreateLeaveMonitor();
            m_Database.Lock();

            Press(keyboard, Key.J);
            Release(keyboard);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
        }

        [Test]
        public void DeviceRemoval_KeepsTheRegisteredPlayerDuringGracePeriod()
        {
            Keyboard keyboard = AddKeyboard();
            IPlayer player = RegisterPlayer(keyboard);
            CreateLeaveMonitor();

            InputSystem.RemoveDevice(keyboard);
            m_Devices.Remove(keyboard);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
            Assert.That(player.InputUser.valid, Is.True);
            Assert.That(player.InputUser.lostDevices, Has.Member(keyboard));
        }

        [Test]
        public void DeviceRemoval_RemovesOnlyTheAffectedPlayerAfterGracePeriod()
        {
            Keyboard firstKeyboard = AddKeyboard();
            Keyboard secondKeyboard = AddKeyboard();
            IPlayer firstPlayer = RegisterPlayer(firstKeyboard);
            IPlayer secondPlayer = RegisterPlayer(secondKeyboard);
            PlayerLeaveMonitor monitor = CreateLeaveMonitor();
            SetField(monitor, "disconnectGraceSeconds", 1f);

            InputSystem.RemoveDevice(secondKeyboard);
            m_Devices.Remove(secondKeyboard);
            monitor.ProcessExpiredDisconnects(Time.unscaledTime);
            Assert.That(m_Database.PlayerCount, Is.EqualTo(2));

            monitor.ProcessExpiredDisconnects(Time.unscaledTime + 2f);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
            Assert.That(m_Database.Players[0], Is.SameAs(firstPlayer));
            Assert.That(firstPlayer.InputUser.valid, Is.True);
            Assert.That(secondPlayer.InputUser.valid, Is.False);
        }

        [Test]
        public void DeviceRegain_CancelsThePendingRemoval()
        {
            Keyboard keyboard = AddKeyboard();
            IPlayer player = RegisterPlayer(keyboard);
            PlayerLeaveMonitor monitor = CreateLeaveMonitor();

            InputSystem.RemoveDevice(keyboard);
            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
            InputSystem.AddDevice(keyboard);
            monitor.ProcessExpiredDisconnects(Time.unscaledTime + 20f);

            Assert.That(m_Database.PlayerCount, Is.EqualTo(1));
            Assert.That(player.InputUser.valid, Is.True);
            Assert.That(player.InputUser.pairedDevices, Has.Member(keyboard));
            Assert.That(player.InputUser.lostDevices.Count, Is.Zero);
        }

        [Test]
        public void JoinUi_ReportsDeviceLossAndRegainForItsAssignedPlayer()
        {
            Keyboard keyboard = AddKeyboard();
            IPlayer player = RegisterPlayer(keyboard);
            var viewObject = new GameObject("Player Join UI Test");
            var view = viewObject.AddComponent<PlayerJoinUI>();
            InvokeLifecycle(view, "OnEnable");
            view.SetPlayer(player);

            try
            {
                InputSystem.RemoveDevice(keyboard);
                Assert.That(view.IsDeviceDisconnected, Is.True);

                InputSystem.AddDevice(keyboard);
                Assert.That(view.IsDeviceDisconnected, Is.False);
            }
            finally
            {
                InvokeLifecycle(view, "OnDisable");
                Object.DestroyImmediate(viewObject);
            }
        }

        [Test]
        public void JoinUi_DisconnectedGraphicShowsOnlyWhileDeviceIsLost()
        {
            Keyboard keyboard = AddKeyboard();
            IPlayer player = RegisterPlayer(keyboard);
            var viewObject = new GameObject("Player Join UI Test");
            var view = viewObject.AddComponent<PlayerJoinUI>();
            var graphicObject = new GameObject("Disconnected Graphic");
            graphicObject.transform.SetParent(viewObject.transform);
            var canvasGroup = graphicObject.AddComponent<CanvasGroup>();
            var graphic = graphicObject.AddComponent<PlayerJoinDisconnectedGraphic>();
            InvokeLifecycle(view, "OnEnable");
            InvokeLifecycle(graphic, "OnEnable");
            view.SetPlayer(player);

            try
            {
                Assert.That(canvasGroup.alpha, Is.Zero);

                InputSystem.RemoveDevice(keyboard);
                Assert.That(canvasGroup.alpha, Is.EqualTo(1f));

                InputSystem.AddDevice(keyboard);
                Assert.That(canvasGroup.alpha, Is.Zero);
            }
            finally
            {
                InvokeLifecycle(graphic, "OnDisable");
                InvokeLifecycle(view, "OnDisable");
                Object.DestroyImmediate(viewObject);
            }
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
            InvokeLifecycle(registar, "OnEnable");
            joinMonitor.StartListening();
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
            InvokeLifecycle(monitor, "OnEnable");
            monitor.StartListening();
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

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Could not find {fieldName} on {target.GetType().Name}.");
            field.SetValue(target, value);
        }

        private static void InvokeLifecycle(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(target, null);
        }
    }
}
