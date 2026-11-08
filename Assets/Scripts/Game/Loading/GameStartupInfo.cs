using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Maps;
using CQC.Game.MatchResults;
using CQC.Game.Playlists;
using CQC.Game.Localization;
using CQC.Game.ShipDefinition;
using CQC.Game.Teams;
using Game.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Loading
{
    /// <summary>
    /// Match choices made across the menu scenes (mode, map, ships) and the active <see cref="Playlists.Playlist"/>.
    /// Lives on a DontDestroyOnLoad object so it survives scene transitions; <see cref="GameStartupCoordinator"/> turns
    /// it into <see cref="GameLoadingParams"/> and clears the one-off choices before loading starts. The playlist
    /// stays until it is cancelled or completed (<see cref="ClearPlaylist"/>).
    /// </summary>
    [AutoStaticsCleanup]
    public sealed partial class GameStartupInfo : MonoBehaviour
    {
        private static GameStartupInfo s_Instance;

        private IGameModeDescription m_GameMode;
        private IMapVariant m_Map;
        private readonly Dictionary<IPlayer, IShipDefinition> m_ShipsByPlayer = new();
        private IGameModeDescription m_LastGameMode;
        private IMapVariant m_LastMap;
        private readonly Dictionary<IPlayer, IShipDefinition> m_LastShipsByPlayer = new();
        private readonly Playlist m_Playlist = new();
        private int m_PlaylistIndex;
        private bool m_PlaylistLoaded;
        private PlaylistStandings m_Standings;
        private readonly System.Random m_Random = new();
        private BotSettings m_Bots = new();
        private MatchSettings m_Match = new();
        private MatchRuleOverrides m_RuleOverrides = new();
        // Host-chosen team names, indexed by TeamId - 1; null keeps the localised default.
        private readonly string[] m_TeamNames = new string[TeamIds.Count];

        /// <summary>True once a game mode has been chosen or the playlist has entries, i.e. there is a match waiting to be loaded.</summary>
        public static bool HasPendingGame => s_Instance != null && (s_Instance.m_GameMode != null || !s_Instance.m_Playlist.IsEmpty);

        /// <summary>The active playlist, created on first use. Menus add to it; matches are loaded from it.</summary>
        public static Playlist Playlist => GetOrCreate().m_Playlist;

        /// <summary>The active playlist, or null when there is none yet. Doesn't create one.</summary>
        public static Playlist CurrentPlaylist => s_Instance != null ? s_Instance.m_Playlist : null;

        public static bool HasPlaylist => s_Instance != null && !s_Instance.m_Playlist.IsEmpty;

        /// <summary>True when the active playlist was loaded from a save (the Playlists browser) rather than built in the menus.</summary>
        public static bool IsPlaylistLoaded => s_Instance != null && s_Instance.m_PlaylistLoaded && !s_Instance.m_Playlist.IsEmpty;

        /// <summary>Replaces the active playlist with a copy of <paramref name="source"/>'s name and entries.</summary>
        public static void LoadPlaylist(Playlist source)
        {
            if (source == null)
                throw new System.ArgumentNullException(nameof(source));
            ClearPlaylist();
            var info = GetOrCreate();
            info.m_GameMode = null;
            info.m_Map = null;
            foreach (var entry in source.Entries)
                info.m_Playlist.Add(entry);
            info.m_Playlist.Name = source.Name;
            info.m_PlaylistLoaded = true;
        }

        /// <summary>Index of the playlist entry the next match loads.</summary>
        public static int PlaylistIndex {
            get => s_Instance != null ? s_Instance.m_PlaylistIndex : 0;
            set => GetOrCreate().m_PlaylistIndex = Mathf.Max(0, value);
        }

        /// <summary>
        /// The active playlist's points so far, or null before its first match has finished. Kept until the playlist
        /// ends.
        /// </summary>
        public static PlaylistStandings Standings => s_Instance != null ? s_Instance.m_Standings : null;

        /// <summary>
        /// Adds a finished playlist match to <see cref="Standings"/>, starting them afresh on the playlist's first match.
        /// </summary>
        public static PlaylistStandings RecordPlaylistResult(IMatchResult result)
        {
            var info = GetOrCreate();
            int count = info.m_Playlist.Count;
            if (info.m_Standings == null || info.m_PlaylistIndex == 0 || info.m_Standings.MatchCount != count ||
                info.m_Standings.IsComplete)
                info.m_Standings = new PlaylistStandings(count);
            info.m_Standings.Record(result);
            return info.m_Standings;
        }

        /// <summary>Bots chosen on the Bot Setup screen. Kept between matches so the choices carry over.</summary>
        public static BotSettings Bots => GetOrCreate().m_Bots;

        /// <summary>Rules chosen on the Match Settings screen. Kept between matches so the choices carry over.</summary>
        public static MatchSettings Match => GetOrCreate().m_Match;

        /// <summary>Game-mode rule values (time limit, kill limit, ...) chosen in the menus, keyed by rule ID. Kept between matches.</summary>
        public static MatchRuleOverrides RuleOverrides => GetOrCreate().m_RuleOverrides;

        /// <summary>Total player counts (humans + bots) the active playlist allows; <see cref="PlayerRange.Any"/> without one.</summary>
        public static PlayerRange AllowedPlayerCounts
        {
            get
            {
                var playlist = CurrentPlaylist;
                return playlist != null && !playlist.IsEmpty ? playlist.PlayerRange : PlayerRange.Any;
            }
        }

        public static IGameModeDescription GameMode => s_Instance != null ? s_Instance.m_GameMode : null;

        /// <summary>Whether the chosen mode, or any mode in the playlist, plays in teams (its implementation in
        /// <paramref name="registry"/> has the <see cref="TeamsRequired"/> rule); Bot Setup then asks the host to assign
        /// them.</summary>
        public static bool UsesTeams(GameModeImplementationRegistry registry)
        {
            if (s_Instance == null || registry == null)
                return false;
            if (registry.UsesTeams(s_Instance.m_GameMode))
                return true;
            var playlist = s_Instance.m_Playlist;
            for (int i = 0; i < playlist.Count; i++)
            {
                if (registry.UsesTeams(playlist[i].Mode))
                    return true;
            }
            return false;
        }
        public static IMapVariant Map => s_Instance != null ? s_Instance.m_Map : null;

        /// <summary>
        /// The name <paramref name="team"/> plays under: the host's custom name from the Roster screen, otherwise the
        /// localised default (Team.Blue / Team.Red). Kept between matches.
        /// </summary>
        public static string TeamName(TeamId team)
        {
            string custom = CustomTeamName(team);
            return custom ?? TextTables.Ui(Team.NameKey(team));
        }

        /// <summary>The host's custom name for <paramref name="team"/>, or null while it uses the default.</summary>
        public static string CustomTeamName(TeamId team)
        {
            int index = (int)team - 1;
            return s_Instance != null && index >= 0 && index < TeamIds.Count ? s_Instance.m_TeamNames[index] : null;
        }

        /// <summary>Renames <paramref name="team"/>; a blank name goes back to the default.</summary>
        public static void SetTeamName(TeamId team, string name)
        {
            int index = (int)team - 1;
            if (index < 0 || index >= TeamIds.Count)
                return;
            GetOrCreate().m_TeamNames[index] = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        }

        public static void SetGameMode(IGameModeDescription gameMode)
        {
            GetOrCreate().m_GameMode = gameMode;
        }

        public static void SetMap(IMapVariant map)
        {
            GetOrCreate().m_Map = map;
        }

        /// <summary>Overrides the ship for <paramref name="player"/>; otherwise the ship they readied up with is used.</summary>
        public static void SetShipForPlayer(IPlayer player, IShipDefinition ship)
        {
            if (player == null)
                throw new System.ArgumentNullException(nameof(player));

            GetOrCreate().m_ShipsByPlayer[player] = ship;
        }

        /// <summary>
        /// Builds loading params for the players in <paramref name="playerDatabase"/>: from the playlist entry at
        /// <see cref="PlaylistIndex"/> when there is a playlist (rolling a random map for the current player count),
        /// otherwise from the chosen mode and map. Returns false when there is nothing to load. Validation of the
        /// result is left to <see cref="GameLoadingParams.ThrowIfInvalid"/>.
        /// </summary>
        public static bool TryCreateLoadingParams(IPlayerDatabase playerDatabase, out GameLoadingParams loadingParams)
        {
            if (!HasPendingGame || playerDatabase == null)
            {
                loadingParams = null;
                return false;
            }

            var info = s_Instance;
            int humans = playerDatabase.PlayerCount;
            var bots = info.m_Bots.Clone();
            // Bot Setup already holds the count in range; this only matters if the roster changed since.
            bots.SetCount(PlaylistRules.ClampBots(AllowedPlayerCounts, humans, bots.Count), PilotNames(playerDatabase));
            if (!info.m_Playlist.IsEmpty)
            {
                int index = Mathf.Clamp(info.m_PlaylistIndex, 0, info.m_Playlist.Count - 1);
                var entry = info.m_Playlist[index];
                loadingParams = new GameLoadingParams(playerDatabase)
                {
                    GameModeDescription = entry.Mode,
                    Map = entry.Variant != null
                        ? entry.Variant
                        : PlaylistRules.PickRandomMap(entry.Mode, humans + bots.Count, info.m_Random),
                    Playlist = info.m_Playlist,
                    PlaylistIndex = index
                };
            }
            else
            {
                loadingParams = new GameLoadingParams(playerDatabase)
                {
                    GameModeDescription = info.m_GameMode,
                    Map = info.m_Map
                };
            }

            loadingParams.Bots = bots;
            loadingParams.Match = info.m_Match.Clone();
            loadingParams.RuleOverrides = info.m_RuleOverrides.Clone();
            loadingParams.TeamNames = new[] { TeamName(TeamId.A), TeamName(TeamId.B) };

            foreach (var player in playerDatabase.Players)
            {
                if (!info.m_ShipsByPlayer.TryGetValue(player, out var ship))
                    ship = player.SelectedShip;

                // Players without a ship are left out so ThrowIfInvalid reports it inside the loading flow.
                if (ship != null)
                    loadingParams.SetShipForPlayer(player, ship);
            }

            return true;
        }

        private static IEnumerable<string> PilotNames(IPlayerDatabase playerDatabase)
        {
            foreach (var player in playerDatabase.Players)
                yield return player.PilotName;
        }

        /// <summary>Clears the one-off mode, map and ship choices once a match has been built, keeping the playlist.</summary>
        public static void ClearMatchChoices()
        {
            if (s_Instance == null)
                return;

            // Kept so the pause menu's Restart can load the same one-off match again.
            s_Instance.m_LastGameMode = s_Instance.m_GameMode;
            s_Instance.m_LastMap = s_Instance.m_Map;
            s_Instance.m_LastShipsByPlayer.Clear();
            foreach (var pair in s_Instance.m_ShipsByPlayer)
                s_Instance.m_LastShipsByPlayer[pair.Key] = pair.Value;

            s_Instance.m_GameMode = null;
            s_Instance.m_Map = null;
            s_Instance.m_ShipsByPlayer.Clear();
        }

        /// <summary>
        /// Puts back the one-off choices of the match last loaded, so loading again replays it. A playlist match needs
        /// nothing restored: its index still points at the current match. Returns false when nothing can be replayed.
        /// </summary>
        public static bool RestoreLastMatch()
        {
            if (s_Instance == null)
                return false;
            if (!s_Instance.m_Playlist.IsEmpty)
                return true;
            if (s_Instance.m_LastGameMode == null)
                return false;

            s_Instance.m_GameMode = s_Instance.m_LastGameMode;
            s_Instance.m_Map = s_Instance.m_LastMap;
            s_Instance.m_ShipsByPlayer.Clear();
            foreach (var pair in s_Instance.m_LastShipsByPlayer)
                s_Instance.m_ShipsByPlayer[pair.Key] = pair.Value;
            return true;
        }

        /// <summary>Ends the playlist (cancelled or completed).</summary>
        public static void ClearPlaylist()
        {
            if (s_Instance == null)
                return;

            s_Instance.m_Playlist.Clear();
            s_Instance.m_PlaylistIndex = 0;
            s_Instance.m_PlaylistLoaded = false;
            s_Instance.m_Standings = null;
        }

        /// <summary>Clears everything, including the playlist.</summary>
        public static void Clear()
        {
            if (s_Instance == null)
                return;

            var info = s_Instance;
            s_Instance = null;
            info.m_GameMode = null;
            info.m_Map = null;
            info.m_ShipsByPlayer.Clear();
            info.m_LastGameMode = null;
            info.m_LastMap = null;
            info.m_LastShipsByPlayer.Clear();
            info.m_Playlist.Clear();
            info.m_PlaylistIndex = 0;
            info.m_PlaylistLoaded = false;
            info.m_Standings = null;
            info.m_Bots = new BotSettings();
            info.m_Match = new MatchSettings();
            info.m_RuleOverrides = new MatchRuleOverrides();
            System.Array.Clear(info.m_TeamNames, 0, info.m_TeamNames.Length);

            if (Application.isPlaying)
                Destroy(info.gameObject);
            else
                DestroyImmediate(info.gameObject);
        }

        private static GameStartupInfo GetOrCreate()
        {
            if (s_Instance != null)
                return s_Instance;

            // Assigned here rather than in Awake, which does not run outside Play Mode.
            s_Instance = new GameObject(nameof(GameStartupInfo)).AddComponent<GameStartupInfo>();
            return s_Instance;
        }

        private void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }
    }
}
