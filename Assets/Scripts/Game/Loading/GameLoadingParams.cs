using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Maps;
using CQC.Game.ShipDefinition;
using Game.Player;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.Loading
{
    public sealed class GameLoadingParams
    {
        public IGameModeDescription GameModeDescription;
        public IGameModeImplementation GameModeImplementationPrefab;
        public IMapVariant Map;

        private readonly IPlayerDatabase m_PlayerDatabase;
        private Dictionary<IPlayer, IShipDefinition> m_PlayersToShips;

        public GameLoadingParams(IPlayerDatabase playerDatabase)
        {
            m_PlayerDatabase = playerDatabase ?? throw new ArgumentNullException(nameof(playerDatabase));
        }

        public IReadOnlyList<IPlayer> Players => m_PlayerDatabase.Players;
        public int PlayerCount => m_PlayerDatabase.PlayerCount;

        public void SetShipForPlayer(IPlayer player, IShipDefinition ship)
        {
            if (player == null)
                throw new ArgumentNullException(nameof(player));
            if (!m_PlayerDatabase.TryGetPlayer(player.PlayerID, out var registeredPlayer) || registeredPlayer != player)
                throw new ArgumentException("The player must be registered in the player database.", nameof(player));

            m_PlayersToShips ??= new Dictionary<IPlayer, IShipDefinition>();
            m_PlayersToShips[player] = ship;
        }

        public bool GetShipForPlayer(IPlayer player, out IShipDefinition shipDefinition)
        {
            if (m_PlayersToShips != null && m_PlayersToShips.TryGetValue(player, out shipDefinition))
            {
                return true;
            }
            
            shipDefinition = null;
            return false;

        }

        public void ThrowIfInvalid()
        {
            if (PlayerCount < 1)
                throw new InvalidOperationException("Invalid Player Count");
            
            if (m_PlayersToShips == null || m_PlayersToShips.Count != PlayerCount)
                throw new InvalidOperationException("Invalid Ships");
        }
    }
}
