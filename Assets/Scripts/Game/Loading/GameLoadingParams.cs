using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Maps;
using CQC.Game.Playlists;
using CQC.Game.ShipDefinition;
using CQC.Game.Teams;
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
        /// <summary>The playlist this match belongs to, or null for a one-off match (e.g. started from the debug toolbar).</summary>
        public Playlist Playlist;
        /// <summary>Index of this match's entry in <see cref="Playlist"/>; -1 without a playlist.</summary>
        public int PlaylistIndex = -1;
        /// <summary>AI bots joining the players; never null. <see cref="BotSettings.Count"/> is already clamped to fit the match.</summary>
        public BotSettings Bots = new();
        /// <summary>Rules for every ship in the match; never null.</summary>
        public MatchSettings Match = new();
        /// <summary>Player-chosen game-mode rule values (time limit, kill limit, ...); never null.</summary>
        public MatchRuleOverrides RuleOverrides = new();
        /// <summary>Display names of teams A and B, already resolved (custom or localised); null uses the defaults.</summary>
        public string[] TeamNames;

        private readonly IPlayerDatabase m_PlayerDatabase;
        private Dictionary<IPlayer, IShipDefinition> m_PlayersToShips;

        /// <summary>Whether the chosen mode plays in two teams: its implementation has the
        /// <see cref="TeamsRequired"/> rule.</summary>
        public bool TeamBased => GameModeImplementationPrefab != null && GameModeImplementationPrefab.UsesTeams;


        public GameLoadingParams(IPlayerDatabase playerDatabase)
        {
            m_PlayerDatabase = playerDatabase ?? throw new ArgumentNullException(nameof(playerDatabase));
        }

        public IReadOnlyList<IPlayer> Players => m_PlayerDatabase.Players;
        public int PlayerCount => m_PlayerDatabase.PlayerCount;
        public int BotCount => Bots?.Count ?? 0;
        /// <summary>Players plus bots.</summary>
        public int TotalCombatants => PlayerCount + BotCount;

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
