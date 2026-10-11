using System;
using CQC.Game.GameModes;
using CQC.Game.Maps;
using CQC.Game.ShipDefinition;
using Eflatun.SceneReference;
using Game.Player;
using NUnit.Framework;
using Unity.PlatformToolkit;
using UnityEngine;
using UnityEngine.InputSystem.Users;
using Object = UnityEngine.Object;

namespace CQC.Game.Loading.Tests
{
    public sealed class GameStartupInfoTests
    {
        private GameObject m_DatabaseObject;
        private LivePlayerDatabase m_Database;
        private GameModeDescription m_GameMode;
        private ShipDefinition.ShipDefinition m_ShipA;
        private ShipDefinition.ShipDefinition m_ShipB;
        private readonly IMapVariant m_Map = new TestMap();

        [SetUp]
        public void SetUp()
        {
            GameStartupInfo.Clear();
            m_DatabaseObject = new GameObject("Player Database Test");
            m_Database = m_DatabaseObject.AddComponent<LivePlayerDatabase>();
            m_GameMode = ScriptableObject.CreateInstance<GameModeDescription>();
            m_ShipA = ScriptableObject.CreateInstance<ShipDefinition.ShipDefinition>();
            m_ShipB = ScriptableObject.CreateInstance<ShipDefinition.ShipDefinition>();
        }

        [TearDown]
        public void TearDown()
        {
            GameStartupInfo.Clear();
            Object.DestroyImmediate(m_DatabaseObject);
            Object.DestroyImmediate(m_GameMode);
            Object.DestroyImmediate(m_ShipA);
            Object.DestroyImmediate(m_ShipB);
        }

        [Test]
        public void TryCreateLoadingParams_ReturnsFalse_WhenNoGameModeChosen()
        {
            GameStartupInfo.SetMap(m_Map);

            Assert.That(GameStartupInfo.HasPendingGame, Is.False);
            Assert.That(GameStartupInfo.TryCreateLoadingParams(m_Database, out var loadingParams), Is.False);
            Assert.That(loadingParams, Is.Null);
        }

        [Test]
        public void TryCreateLoadingParams_CopiesGameModeAndMap()
        {
            GameStartupInfo.SetGameMode(m_GameMode);
            GameStartupInfo.SetMap(m_Map);

            Assert.That(GameStartupInfo.TryCreateLoadingParams(m_Database, out var loadingParams), Is.True);
            Assert.That(loadingParams.GameModeDescription, Is.SameAs(m_GameMode));
            Assert.That(loadingParams.GameModeImplementationPrefab, Is.Null, "The coordinator resolves the implementation from the registry.");
            Assert.That(loadingParams.Map, Is.SameAs(m_Map));
        }

        [Test]
        public void TryCreateLoadingParams_UsesShipPlayersReadiedUpWith()
        {
            var first = AddPlayer(1, m_ShipA);
            var second = AddPlayer(2, m_ShipB);
            GameStartupInfo.SetGameMode(m_GameMode);

            GameStartupInfo.TryCreateLoadingParams(m_Database, out var loadingParams);

            Assert.That(loadingParams.GetShipForPlayer(first, out var firstShip), Is.True);
            Assert.That(firstShip, Is.SameAs(m_ShipA));
            Assert.That(loadingParams.GetShipForPlayer(second, out var secondShip), Is.True);
            Assert.That(secondShip, Is.SameAs(m_ShipB));
            Assert.DoesNotThrow(loadingParams.ThrowIfInvalid);
        }

        [Test]
        public void SetShipForPlayer_OverridesShipPlayerReadiedUpWith()
        {
            var player = AddPlayer(1, m_ShipA);
            GameStartupInfo.SetGameMode(m_GameMode);
            GameStartupInfo.SetShipForPlayer(player, m_ShipB);

            GameStartupInfo.TryCreateLoadingParams(m_Database, out var loadingParams);

            Assert.That(loadingParams.GetShipForPlayer(player, out var ship), Is.True);
            Assert.That(ship, Is.SameAs(m_ShipB));
        }

        [Test]
        public void TryCreateLoadingParams_LeavesPlayersWithoutShipForValidationToReport()
        {
            AddPlayer(1, m_ShipA);
            var shipless = AddPlayer(2, null);
            GameStartupInfo.SetGameMode(m_GameMode);

            GameStartupInfo.TryCreateLoadingParams(m_Database, out var loadingParams);

            Assert.That(loadingParams.GetShipForPlayer(shipless, out _), Is.False);
            Assert.Throws<InvalidOperationException>(loadingParams.ThrowIfInvalid);
        }

        [Test]
        public void SetShipForPlayer_IgnoresPlayersNotInDatabase()
        {
            var registered = AddPlayer(1, null);
            GameStartupInfo.SetGameMode(m_GameMode);
            GameStartupInfo.SetShipForPlayer(registered, m_ShipA);
            GameStartupInfo.SetShipForPlayer(new TestPlayer(5), m_ShipB);

            Assert.DoesNotThrow(() => GameStartupInfo.TryCreateLoadingParams(m_Database, out _));
        }

        [Test]
        public void Clear_RemovesAllChoices()
        {
            var player = AddPlayer(1, null);
            GameStartupInfo.SetGameMode(m_GameMode);
            GameStartupInfo.SetMap(m_Map);
            GameStartupInfo.SetShipForPlayer(player, m_ShipA);

            GameStartupInfo.Clear();

            Assert.That(GameStartupInfo.HasPendingGame, Is.False);
            Assert.That(GameStartupInfo.GameMode, Is.Null);
            Assert.That(GameStartupInfo.Map, Is.Null);

            GameStartupInfo.SetGameMode(m_GameMode);
            GameStartupInfo.TryCreateLoadingParams(m_Database, out var loadingParams);
            Assert.That(loadingParams.Map, Is.Null);
            Assert.That(loadingParams.GetShipForPlayer(player, out _), Is.False);
        }

        private TestPlayer AddPlayer(int playerID, IShipDefinition selectedShip)
        {
            var player = new TestPlayer(playerID) { SelectedShip = selectedShip };
            m_Database.AddPlayer(player);
            return player;
        }

        private sealed class TestMap : IMapVariant
        {
            public SceneReference Scene => null;
            public string DisplayName => "Test Map";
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
            public InputUser InputUser => default;
            public IAccount Account => null;
            public string PilotName { get; set; }
            public GameObject SpawnedShip { get; set; }
            public IShipDefinition SelectedShip { get; set; }

            public void SetPlayerID(int playerID)
            {
                PlayerID = playerID;
                PlayerInfoUpdated?.Invoke();
            }
        }
    }
}
