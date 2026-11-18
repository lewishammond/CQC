using Game.Player;
using NUnit.Framework;
using Unity.PlatformToolkit;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace CQC.Game.Menu.PlayerJoin.NameSelection.Tests
{
    public sealed class NameUpdaterTests
    {
        private GameObject m_UIRoot;
        private NameUpdater m_NameUpdater;
        private NameSelectionFlow m_NameSelectionFlow;
        private TMP_Text m_NameText;
        private GameObject m_PlayerJoinUIObject;
        private PlayerJoinUI m_PlayerJoinUI;

        [SetUp]
        public void SetUp()
        {
            m_UIRoot = new GameObject("UI Root");
            m_PlayerJoinUIObject = new GameObject("PlayerJoinUI");
            m_PlayerJoinUIObject.transform.SetParent(m_UIRoot.transform);
            m_PlayerJoinUI = m_PlayerJoinUIObject.AddComponent<PlayerJoinUI>();

            var updaterObject = new GameObject("NameUpdater");
            updaterObject.transform.SetParent(m_PlayerJoinUIObject.transform);
            m_NameUpdater = updaterObject.AddComponent<NameUpdater>();
            m_NameText = updaterObject.AddComponent<TextMeshProUGUI>();

            var selectionObject = new GameObject("NameSelection");
            selectionObject.transform.SetParent(updaterObject.transform);
            m_NameSelectionFlow = selectionObject.AddComponent<NameSelectionFlow>();
            // Prefabs serialize this event; a component added from code starts without one.
            m_NameSelectionFlow.onConfirmed = new UnityEvent<string>();

            SetNameUpdaterFields(m_NameUpdater, m_NameText, m_NameSelectionFlow);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_UIRoot);
        }

        [Test]
        public void OnEnable_InitializesWithPlayerName()
        {
            var player = new TestPlayer(1) { PilotName = "ACE" };
            m_PlayerJoinUI.SetPlayer(player);

            EnableUpdater(m_NameUpdater);

            Assert.That(m_NameText.text, Does.Contain("ACE"));
        }

        [Test]
        public void OnEnable_WithoutPlayer_ShowsPlaceholder()
        {
            EnableUpdater(m_NameUpdater);

            Assert.That(m_NameText.text, Does.Contain("???"));
        }

        [Test]
        public void OnNameUpdated_UpdatesPlayerPilotName()
        {
            var player = new TestPlayer(1) { PilotName = "ACE" };
            m_PlayerJoinUI.SetPlayer(player);
            EnableUpdater(m_NameUpdater);

            InvokeOnNameUpdated(m_NameUpdater, "FOX");

            Assert.That(player.PilotName, Is.EqualTo("FOX"));
        }

        [Test]
        public void OnNameUpdated_UpdatesUIText()
        {
            var player = new TestPlayer(1) { PilotName = "ACE" };
            m_PlayerJoinUI.SetPlayer(player);
            EnableUpdater(m_NameUpdater);

            InvokeOnNameUpdated(m_NameUpdater, "FOX");

            Assert.That(m_NameText.text, Does.Contain("FOX"));
        }

        [Test]
        public void OnNameUpdated_HandlesSwitchingPlayers()
        {
            var player1 = new TestPlayer(1) { PilotName = "ACE" };
            var player2 = new TestPlayer(2) { PilotName = "OWL" };
            m_PlayerJoinUI.SetPlayer(player1);
            EnableUpdater(m_NameUpdater);

            m_PlayerJoinUI.SetPlayer(player2);
            

            Assert.That(m_NameText.text, Does.Contain("OWL"));
        }

        [Test]
        public void OnNameUpdated_WithoutPlayer_ShowsConfirmedName()
        {
            EnableUpdater(m_NameUpdater);

            InvokeOnNameUpdated(m_NameUpdater, "FOX");

            Assert.That(m_NameText.text, Does.Contain("FOX"));
        }

        private static void EnableUpdater(NameUpdater updater)
        {
            // OnEnable is private and Edit Mode does not run it for plain MonoBehaviours, so invoke it directly.
            typeof(NameUpdater).GetMethod("OnEnable",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(updater, null);
        }

        private void InvokeOnNameUpdated(NameUpdater updater, string pilotName)
        {
            var method = typeof(NameUpdater).GetMethod("OnNameUpdated",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            method.Invoke(updater, new object[] { pilotName });
        }

        private void SetNameUpdaterFields(NameUpdater updater, TMP_Text nameText, NameSelectionFlow flow)
        {
            var textField = typeof(NameUpdater).GetField("nameText",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            textField.SetValue(updater, nameText);

            var flowField = typeof(NameUpdater).GetField("nameSelection",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            flowField.SetValue(updater, flow);
        }

        private sealed class TestPlayer : IPlayer
        {
            public UnityEngine.Color PlayerColor { get; set; }
            public TestPlayer(int playerID)
            {
                PlayerID = playerID;
            }

            public event System.Action PlayerInfoUpdated { add { } remove { } }
            public int PlayerID { get; private set; }
            public UnityEngine.InputSystem.Users.InputUser InputUser => default;
            public IAccount Account { get; }
            public string PilotName { get; set; }
            public GameObject SpawnedShip { get; set; }
            public global::CQC.Game.ShipDefinition.IShipDefinition SelectedShip { get; set; }

            public void SetPlayerID(int playerID)
            {
                PlayerID = playerID;
            }
        }
    }
}
