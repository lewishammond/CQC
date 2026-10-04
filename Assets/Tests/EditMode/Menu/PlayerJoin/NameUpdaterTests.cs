using Game.Player;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin.NameSelection.Tests
{
    public sealed class NameUpdaterTests
    {
        private GameObject m_UIRoot;
        private NameUpdater m_NameUpdater;
        private NameSelectionFlow m_NameSelectionFlow;
        private TMP_Text m_NameText;
        private GameObject m_PlayerJoinUIObject;
        private MockPlayerJoinUI m_PlayerJoinUI;

        [SetUp]
        public void SetUp()
        {
            m_UIRoot = new GameObject("UI Root");
            m_PlayerJoinUIObject = new GameObject("PlayerJoinUI");
            m_PlayerJoinUIObject.transform.SetParent(m_UIRoot.transform);
            m_PlayerJoinUI = m_PlayerJoinUIObject.AddComponent<MockPlayerJoinUI>();

            var updaterObject = new GameObject("NameUpdater");
            updaterObject.transform.SetParent(m_PlayerJoinUIObject.transform);
            m_NameUpdater = updaterObject.AddComponent<NameUpdater>();
            m_NameText = updaterObject.AddComponent<TextMeshProUGUI>();

            var selectionObject = new GameObject("NameSelection");
            selectionObject.transform.SetParent(updaterObject.transform);
            m_NameSelectionFlow = selectionObject.AddComponent<NameSelectionFlow>();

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

            m_NameUpdater.OnEnable();

            Assert.That(m_NameText.text, Does.Contain("ACE"));
        }

        [Test]
        public void OnEnable_HandlesNullPlayer()
        {
            m_PlayerJoinUI.SetPlayer(null);

            m_NameUpdater.OnEnable();

            Assert.That(m_NameText.text, Does.Contain("???"));
        }

        [Test]
        public void OnNameUpdated_UpdatesPlayerPilotName()
        {
            var player = new TestPlayer(1) { PilotName = "ACE" };
            m_PlayerJoinUI.SetPlayer(player);
            m_NameUpdater.OnEnable();

            InvokeOnNameUpdated(m_NameUpdater, "FOX");

            Assert.That(player.PilotName, Is.EqualTo("FOX"));
        }

        [Test]
        public void OnNameUpdated_UpdatesUIText()
        {
            var player = new TestPlayer(1) { PilotName = "ACE" };
            m_PlayerJoinUI.SetPlayer(player);
            m_NameUpdater.OnEnable();

            InvokeOnNameUpdated(m_NameUpdater, "FOX");

            Assert.That(m_NameText.text, Does.Contain("FOX"));
        }

        [Test]
        public void OnNameUpdated_HandlesSwitchingPlayers()
        {
            var player1 = new TestPlayer(1) { PilotName = "ACE" };
            var player2 = new TestPlayer(2) { PilotName = "OWL" };
            m_PlayerJoinUI.SetPlayer(player1);
            m_NameUpdater.OnEnable();

            m_PlayerJoinUI.SetPlayer(player2);
            m_PlayerJoinUI.InvokePlayerChanged();

            Assert.That(m_NameText.text, Does.Contain("OWL"));
        }

        [Test]
        public void OnNameUpdated_IgnoresWhenPlayerIsNull()
        {
            m_PlayerJoinUI.SetPlayer(null);
            m_NameUpdater.OnEnable();

            InvokeOnNameUpdated(m_NameUpdater, "FOX");

            Assert.That(m_NameText.text, Does.Contain("???"));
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

        private sealed class MockPlayerJoinUI : MonoBehaviour
        {
            public IPlayer Player { get; private set; }
            public event System.Action PlayerChanged;

            public void SetPlayer(IPlayer player)
            {
                Player = player;
            }

            public void InvokePlayerChanged()
            {
                PlayerChanged?.Invoke();
            }
        }
    }
}
