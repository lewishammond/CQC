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

        private HashSet<IPlayer> m_Players = new HashSet<IPlayer>();
        private Dictionary<IPlayer, IShipDefinition> m_PlayersToShips;

        public IReadOnlyCollection<IPlayer> Players => m_Players;

        public void SetShipForPlayer(IPlayer player, IShipDefinition ship)
        {
            if (player == null)
                throw new ArgumentNullException(nameof(player));
            if (player.PlayerID is < 1 or > 8)
                throw new ArgumentOutOfRangeException(nameof(player), player.PlayerID,
                    "PlayerID must be between 1 and 8.");

            m_PlayersToShips ??= new Dictionary<IPlayer, IShipDefinition>();
            m_PlayersToShips[player] = ship;
            m_Players.Add(player);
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
            
            if (m_Players.Count != PlayerCount)
                throw new InvalidOperationException("Invalid Player Count");

            if (m_PlayersToShips.Count != PlayerCount)
                throw new InvalidOperationException("Invalid Ships");
        }
        
        public int PlayerCount;
    }
}
