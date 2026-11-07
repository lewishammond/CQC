using System;
using System.Collections.Generic;
using CQC.Game.Player.Names;
using Game.Player;
using NUnit.Framework;
using Unity.PlatformToolkit;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin.Tests
{
    public sealed class PlayerRegistarNameAssignmentTests
    {
        private GameObject m_RegistarObject;
        private PlayerRegistar m_Registar;
        private GameObject m_DatabaseObject;
        private LivePlayerDatabase m_Database;
        private DefaultNamesRegistry m_NamesRegistry;

        [SetUp]
        public void SetUp()
        {
            m_DatabaseObject = new GameObject("Player Database Test");
            m_Database = m_DatabaseObject.AddComponent<LivePlayerDatabase>();

            m_RegistarObject = new GameObject("Registar Test");
            m_Registar = m_RegistarObject.AddComponent<PlayerRegistar>();

            m_NamesRegistry = ScriptableObject.CreateInstance<DefaultNamesRegistry>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(m_RegistarObject);
            UnityEngine.Object.DestroyImmediate(m_DatabaseObject);
            UnityEngine.Object.DestroyImmediate(m_NamesRegistry);
        }

        [Test]
        public void GetUniqueName_WithEmptyDatabase_ReturnsAnyNameFromRegistry()
        {
            m_NamesRegistry.EditorSetNames(new[] { "ACE", "FOX", "OWL" });
            SetRegistarNamesRegistry(m_Registar, m_NamesRegistry);

            string name = GetUniqueName(m_Registar, m_Database);

            Assert.That(new[] { "ACE", "FOX", "OWL" }, Does.Contain(name));
        }

        [Test]
        public void GetUniqueName_AvoidsDuplicateNames()
        {
            m_NamesRegistry.EditorSetNames(new[] { "ACE", "FOX", "OWL" });
            SetRegistarNamesRegistry(m_Registar, m_NamesRegistry);

            var player1 = new TestPlayer(1) { PilotName = "ACE" };
            var player2 = new TestPlayer(2) { PilotName = "FOX" };
            m_Database.AddPlayer(player1);
            m_Database.AddPlayer(player2);

            string name = GetUniqueName(m_Registar, m_Database);

            Assert.That(name, Is.EqualTo("OWL"));
            Assert.That(name, Is.Not.EqualTo("ACE"));
            Assert.That(name, Is.Not.EqualTo("FOX"));
        }

        [Test]
        public void GetUniqueName_WithMultipleAttempts_FindsAvailableName()
        {
            m_NamesRegistry.EditorSetNames(new[] { "ACE", "FOX", "OWL", "BAT", "RAT" });
            SetRegistarNamesRegistry(m_Registar, m_NamesRegistry);

            var usedPlayer = new TestPlayer(1) { PilotName = "RAT" };
            m_Database.AddPlayer(usedPlayer);

            string name = GetUniqueName(m_Registar, m_Database);

            Assert.That(new[] { "ACE", "FOX", "OWL", "BAT" }, Does.Contain(name));
            Assert.That(name, Is.Not.EqualTo("RAT"));
        }

        [Test]
        public void GetUniqueName_WithAllNamesTaken_StillReturnsAName()
        {
            m_NamesRegistry.EditorSetNames(new[] { "ACE", "FOX" });
            SetRegistarNamesRegistry(m_Registar, m_NamesRegistry);

            var player1 = new TestPlayer(1) { PilotName = "ACE" };
            var player2 = new TestPlayer(2) { PilotName = "FOX" };
            m_Database.AddPlayer(player1);
            m_Database.AddPlayer(player2);

            string name = GetUniqueName(m_Registar, m_Database);

            Assert.That(string.IsNullOrEmpty(name), Is.False);
        }

        [Test]
        public void IsNameInUse_ReturnsTrueForUsedName()
        {
            var player = new TestPlayer(1) { PilotName = "ACE" };
            m_Database.AddPlayer(player);

            bool isInUse = IsNameInUse(m_Registar, m_Database, "ACE");

            Assert.That(isInUse, Is.True);
        }

        [Test]
        public void IsNameInUse_ReturnsFalseForUnusedName()
        {
            var player = new TestPlayer(1) { PilotName = "ACE" };
            m_Database.AddPlayer(player);

            bool isInUse = IsNameInUse(m_Registar, m_Database, "FOX");

            Assert.That(isInUse, Is.False);
        }

        [Test]
        public void IsNameInUse_WithEmptyDatabase_ReturnsFalse()
        {
            bool isInUse = IsNameInUse(m_Registar, m_Database, "ACE");

            Assert.That(isInUse, Is.False);
        }

        [Test]
        public void IsNameInUse_IsCaseSensitive()
        {
            var player = new TestPlayer(1) { PilotName = "ACE" };
            m_Database.AddPlayer(player);

            bool exactMatch = IsNameInUse(m_Registar, m_Database, "ACE");
            bool caseVariant = IsNameInUse(m_Registar, m_Database, "ace");

            Assert.That(exactMatch, Is.True);
            Assert.That(caseVariant, Is.False);
        }

        private string GetUniqueName(PlayerRegistar registar, IPlayerDatabase db)
        {
            var method = typeof(PlayerRegistar).GetMethod("GetUniqueName",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            return (string)method.Invoke(registar, new object[] { db });
        }

        private bool IsNameInUse(PlayerRegistar registar, IPlayerDatabase db, string name)
        {
            var method = typeof(PlayerRegistar).GetMethod("IsNameInUse",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            return (bool)method.Invoke(registar, new object[] { db, name });
        }

        private void SetRegistarNamesRegistry(PlayerRegistar registar, DefaultNamesRegistry registry)
        {
            var field = typeof(PlayerRegistar).GetField("defaultNames",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            field.SetValue(registar, registry);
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
