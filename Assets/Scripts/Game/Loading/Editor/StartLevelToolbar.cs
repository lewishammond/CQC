using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CQC.Game.GameModes;
using CQC.Game.Maps;
using Game.Player;
using Unity.PlatformToolkit;
using Unity.Scripting.LifecycleManagement;
using ShipDatabaseAsset = CQC.Game.ShipDefinition.ShipDatabase;
using ShipDefinitionAsset = CQC.Game.ShipDefinition.ShipDefinition;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Toolbars;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CQC.Game.Loading.Editor
{
    [InitializeOnLoad]
    [NoAutoStaticsCleanup]
    internal static class StartLevelToolbar
    {
        private const string ToolbarPath = "CQC/Start Level";
        private const string LoadingScenePath = "Assets/Scenes/LoadingScene.unity";
        private const string DevScenesFolder = "Assets/Scenes/Devs/";
        private const string GameModesFolder = "Assets/Data/GameModes";
        private const string ShipDatabaseFolder = "Assets/Data/Ships";
        private const string SelectedGameModeKey = "CQC.StartLevel.SelectedGameMode";
        private const string SelectedMapKey = "CQC.StartLevel.SelectedMap";
        private const string SelectedPlayerCountKey = "CQC.StartLevel.SelectedPlayerCount";
        private const string SelectedShipKeyPrefix = "CQC.StartLevel.SelectedShip.";
        private const string PreviousStartSceneKey = "CQC.StartLevel.PreviousStartScene";
        private const string StartRequestedKey = "CQC.StartLevel.StartRequested";
        private const string RecentScenesKey = "CQC.Toolbar.RecentScenes";
        private const int RecentSceneLimit = 5;
        private const string RecentScenesToolbarPath = "CQC/Recent Scenes";

        private static ShipDatabaseAsset s_ShipDatabase;
        private static bool s_HasLoadedShipDatabase;

        private sealed class GameModeOption
        {
            public string AssetPath;
            public GameModeDescription Description;
        }

        private sealed class EditorPlayBarPlayer : IPlayer
        {
            public UnityEngine.Color PlayerColor { get; set; }
            public EditorPlayBarPlayer(int playerID)
            {
                if (playerID is < 1 or > 8)
                    throw new ArgumentOutOfRangeException(nameof(playerID), playerID,
                        "PlayerID must be between 1 and 8.");

                PlayerID = playerID;
                PlayerColor = PlayerColors.ForId(playerID);
            }

            public event Action PlayerInfoUpdated;

            public int PlayerID { get; private set; }
            public UnityEngine.InputSystem.Users.InputUser InputUser => default;
            public IAccount Account { get; }
            public string PilotName { get; set; }
            public GameObject SpawnedShip { get; set; }
            public global::CQC.Game.ShipDefinition.IShipDefinition SelectedShip { get; set; }

            void IPlayer.SetPlayerID(int playerID)
            {
                PlayerID = playerID;
                PlayerInfoUpdated?.Invoke();
            }
        }

        private sealed class EditorPlayBarPlayerDatabase : IPlayerDatabase
        {
            private readonly Dictionary<int, IPlayer> m_PlayersById = new();
            private readonly List<IPlayer> m_Players = new();

            public int PlayerCount => m_Players.Count;
            public bool IsLocked { get; private set; }
            public IReadOnlyList<IPlayer> Players => m_Players;
            public event Action PlayersChanged;
            public event Action<IPlayer> PlayerAdded;
            public event Action<IPlayer> PlayerRemoved
            {
                add { }
                remove { }
            }

            public IPlayer RegisterPlayer(UnityEngine.InputSystem.Users.InputUser inputUser)
            {
                throw new NotSupportedException("The editor preview roster does not support input registration.");
            }

            public void AddPlayer(IPlayer player)
            {
                if (IsLocked)
                    throw new InvalidOperationException("The editor preview roster is locked.");

                m_PlayersById.Add(player.PlayerID, player);
                m_Players.Add(player);
                PlayerAdded?.Invoke(player);
                PlayersChanged?.Invoke();
            }

            public void RemovePlayer(IPlayer player)
            {
                throw new NotSupportedException("The editor preview roster does not support player removal.");
            }

            public bool DoesPlayerExist(IPlayer player)
            {
                return player != null &&
                       m_PlayersById.TryGetValue(player.PlayerID, out IPlayer registeredPlayer) &&
                       registeredPlayer == player;
            }

            public bool IsInputDeviceAssigned(InputDevice device, out IPlayer player)
            {
                foreach (var p in Players)
                {
                    if (p.InputUser.pairedDevices.Contains(device))
                    {
                        player = p;
                        return true;
                    }
                }

                player = null;
                return false;
            }

            public bool TryGetPlayer(int playerId, out IPlayer player)
            {
                return m_PlayersById.TryGetValue(playerId, out player);
            }

            public void RemovePlayersWithDisconnectedControllers()
            {
                throw new NotSupportedException("The editor preview roster does not support input registration.");
            }

            public void ResetPlayers()
            {
                if (IsLocked)
                    throw new InvalidOperationException("The editor preview roster is locked.");

                m_PlayersById.Clear();
                m_Players.Clear();
                PlayersChanged?.Invoke();
            }

            public void Lock()
            {
                IsLocked = true;
            }

            public void Unlock()
            {
                IsLocked = false;
            }
        }

        static StartLevelToolbar()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorApplication.delayCall += RefreshShipDatabase;
            ClearStaleLoadingSceneStart();
        }

        private static void RefreshShipDatabase()
        {
            s_ShipDatabase = AssetDatabase.FindAssets("t:ShipDatabase", new[] { ShipDatabaseFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<ShipDatabaseAsset>)
                .FirstOrDefault(database => database != null);
            s_HasLoadedShipDatabase = true;
            MainToolbar.Refresh(ToolbarPath);
        }

        private static void ClearStaleLoadingSceneStart()
        {
            if (SessionState.GetBool(StartRequestedKey, false))
                return;

            var startScene = EditorSceneManager.playModeStartScene;
            if (startScene == null)
                return;

            // Dev scenes are played by opening them, so they are never a valid play-mode start scene.
            var startPath = AssetDatabase.GetAssetPath(startScene);
            if (startPath != LoadingScenePath && !startPath.StartsWith(DevScenesFolder))
                return;

            EditorSceneManager.playModeStartScene = null;
            SessionState.EraseString(PreviousStartSceneKey);
        }

        [MainToolbarElement(ToolbarPath, defaultDockPosition = MainToolbarDockPosition.Middle, defaultDockIndex = 1)]
        private static IEnumerable<MainToolbarElement> CreateToolbar()
        {
            // Built fresh on every MainToolbar.Refresh: element properties set after creation aren't reliably redrawn.
            MainToolbarContent playContent;
            bool canPlay;
            try
            {
                playContent = CreatePlayButtonContent();
                canPlay = CanPlaySelectedConfiguration();
            }
            catch (Exception exception)
            {
                // A throwing builder leaves the toolbar frozen on its last state, so degrade instead.
                Debug.LogException(exception);
                playContent = new MainToolbarContent("Play", "Start Level toolbar failed to build; see the console");
                canPlay = false;
            }

            yield return new MainToolbarButton(playContent, PlaySelectedConfiguration) { enabled = canPlay };
            yield return new MainToolbarDropdown(
                new MainToolbarContent(string.Empty, "Choose a game mode, map variant, and player count"),
                ShowConfigurationMenu)
            {
                enabled = !EditorApplication.isPlayingOrWillChangePlaymode
            };
        }

        [MainToolbarElement(RecentScenesToolbarPath, defaultDockPosition = MainToolbarDockPosition.Middle, defaultDockIndex = 2)]
        private static IEnumerable<MainToolbarElement> CreateRecentScenesToolbar()
        {
            yield return new MainToolbarDropdown(CreateRecentScenesContent(), ShowRecentScenesMenu)
            {
                enabled = !EditorApplication.isPlayingOrWillChangePlaymode
            };
        }

        private static MainToolbarContent CreateRecentScenesContent()
        {
            var icon = EditorGUIUtility.IconContent("d_SceneList Icon");
            return new MainToolbarContent(
                string.Empty,
                icon?.image as Texture2D,
                "Open one of the five most recently opened scenes");
        }

        private static MainToolbarContent CreatePlayButtonContent()
        {
            var icon = EditorGUIUtility.IconContent("PlayButton");
            var textContent = CreateButtonContent();
            return new MainToolbarContent(
                textContent.text,
                icon?.image as Texture2D,
                textContent.tooltip);
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
                return;

            var recentScenes = GetRecentScenes()
                .Where(path => path != scene.path)
                .ToList();
            recentScenes.Insert(0, scene.path);
            SetRecentScenes(recentScenes.Take(RecentSceneLimit));
            MainToolbar.Refresh(RecentScenesToolbarPath);
        }

        private static string[] GetRecentScenes()
        {
            return SessionState.GetString(RecentScenesKey, string.Empty)
                .Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(path => AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                .Take(RecentSceneLimit)
                .ToArray();
        }

        private static void SetRecentScenes(IEnumerable<string> paths)
        {
            SessionState.SetString(RecentScenesKey, string.Join("\n", paths));
        }

        private static void ShowRecentScenesMenu(Rect buttonRect)
        {
            var menu = new GenericMenu();
            var recentScenes = GetRecentScenes();
            var activeScenePath = EditorSceneManager.GetActiveScene().path;

            if (recentScenes.Length == 0)
                menu.AddDisabledItem(new GUIContent("No recently opened scenes"));
            else
                foreach (var scenePath in recentScenes)
                {
                    var capturedPath = scenePath;
                    menu.AddItem(
                        new GUIContent(Path.GetFileNameWithoutExtension(scenePath)),
                        scenePath == activeScenePath,
                        () => OpenRecentScene(capturedPath));
                }

            menu.DropDown(buttonRect);
        }

        private static void OpenRecentScene(string scenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }

        private static MainToolbarContent CreateButtonContent()
        {
            var mode = FindGameModes().FirstOrDefault(candidate => candidate.AssetPath ==
                SessionState.GetString(SelectedGameModeKey, string.Empty));
            if (mode == null)
                return new MainToolbarContent("Play", "Select a game configuration");

            var maps = FindSupportedMaps(mode.Description);
            var selectedMapPath = SessionState.GetString(SelectedMapKey, string.Empty);
            var map = maps.FirstOrDefault(candidate => candidate.Scene.Path == selectedMapPath);
            var mapName = map == null ? "—" : map.Scene.Name;
            var playerCount = Mathf.Clamp(
                SessionState.GetInt(SelectedPlayerCountKey, mode.Description.MinPlayers),
                mode.Description.MinPlayers,
                mode.Description.MaxPlayers);

            var hasImplementation = FindImplementation(mode.Description) != null;
            var modeName = GetModeShortName(mode);
            var label = $"{modeName} | {mapName} | {playerCount}";
            var tooltip = "Play the selected game configuration through LoadingScene";
            if (!hasImplementation)
            {
                label = $"⚠ {modeName}";
                tooltip = $"Warning: no implementation assigned. Current configuration: {modeName} | {mapName} | {playerCount}";
            }

            return new MainToolbarContent(label, tooltip);
        }

        private static GameLoadingParams GetSelectedConfiguration()
        {
            var modes = FindGameModes();
            if (modes.Length == 0)
                return null;

            var selectedMode = modes.FirstOrDefault(mode => mode.AssetPath ==
                SessionState.GetString(SelectedGameModeKey, string.Empty));
            if (selectedMode == null)
            {
                selectedMode = modes[0];
                SessionState.SetString(SelectedGameModeKey, selectedMode.AssetPath);
            }

            if (FindImplementation(selectedMode.Description) == null)
                return null;

            var maps = FindSupportedMaps(selectedMode.Description);
            if (maps.Length == 0)
                return null;

            var selectedMap = maps.FirstOrDefault(map => map.Scene.Path ==
                SessionState.GetString(SelectedMapKey, string.Empty));
            if (selectedMap == null)
            {
                selectedMap = maps[0];
                SessionState.SetString(SelectedMapKey, selectedMap.Scene.Path);
            }

            var playerCount = Mathf.Clamp(
                SessionState.GetInt(SelectedPlayerCountKey, selectedMode.Description.MinPlayers),
                selectedMode.Description.MinPlayers,
                selectedMode.Description.MaxPlayers);
            SessionState.SetInt(SelectedPlayerCountKey, playerCount);

            var ships = FindShips();
            if (ships.Length == 0)
                return null;

            IPlayerDatabase playerDatabase = Application.isPlaying
                ? IPlayerDatabase.Get()
                : new EditorPlayBarPlayerDatabase();
            if (playerDatabase.IsLocked)
                playerDatabase.Unlock();
            playerDatabase.ResetPlayers();

            var players = new List<IPlayer>(playerCount);
            for (var playerIndex = 0; playerIndex < playerCount; playerIndex++)
            {
                var player = new EditorPlayBarPlayer(playerIndex + 1);
                players.Add(player);
                playerDatabase.AddPlayer(player);
            }

            var configuration = new GameLoadingParams(playerDatabase)
            {
                GameModeDescription = selectedMode.Description,
                GameModeImplementationPrefab = FindImplementation(selectedMode.Description),
                Map = selectedMap
            };

            for (var playerIndex = 0; playerIndex < playerCount; playerIndex++)
            {
                var ship = GetSelectedShip(ships, playerIndex);
                if (ship == null)
                    return null;

                // PlayerID is one-based (1-8); playerIndex is zero-based (0-7).
                configuration.SetShipForPlayer(players[playerIndex], ship);
            }

            if (Application.isPlaying)
                playerDatabase.Lock();

            return configuration;
        }

        private static bool CanPlaySelectedConfiguration()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode && GetSelectedConfiguration() != null;
        }

        private static void PlaySelectedConfiguration()
        {
            var configuration = GetSelectedConfiguration();
            if (configuration != null)
                StartConfiguration(configuration);
        }

        private static void ShowConfigurationMenu(Rect buttonRect)
        {
            var menu = new GenericMenu();
            var modes = FindGameModes();
            var configuration = GetSelectedConfiguration();
            var selectedModePath = SessionState.GetString(SelectedGameModeKey, string.Empty);

            if (modes.Length == 0)
                menu.AddDisabledItem(new GUIContent("Game Mode/No game modes found"));
            else
                foreach (var mode in modes)
                {
                    var capturedMode = mode;
                    menu.AddItem(
                        new GUIContent($"Game Mode/{GetModeName(mode)}"),
                        mode.AssetPath == selectedModePath,
                        () => SelectGameMode(capturedMode));
                }

            var selectedMode = modes.FirstOrDefault(mode => mode.AssetPath == selectedModePath);
            if (selectedMode != null && FindImplementation(selectedMode.Description) == null)
                menu.AddDisabledItem(new GUIContent("⚠ Warning: no implementation assigned"));

            menu.AddSeparator(string.Empty);
            AddMapItems(menu, configuration);
            AddPlayerCountItems(menu, configuration);
            AddShipItems(menu, configuration);

            menu.AddSeparator(string.Empty);
            string openScene = SceneManager.GetActiveScene().path;
            if (CanPlayScene(openScene))
                menu.AddItem(new GUIContent("▶ Play Open Level + Bots"), false,
                    () => PlayScene(openScene, 1, DefaultBotCount, null));
            else
                menu.AddDisabledItem(new GUIContent("▶ Play Open Level + Bots (open scene is not a map)"));
            menu.DropDown(buttonRect);
        }

        private const string BotCountKey = "CQC.StartLevel.BotCount";
        internal const int DefaultBotCount = 3;

        /// <summary>True when some implemented game mode lists a map variant whose scene is <paramref name="scenePath"/>.</summary>
        internal static bool CanPlayScene(string scenePath)
        {
            return !string.IsNullOrEmpty(scenePath) && FindModeForScene(scenePath, null) != null;
        }

        /// <summary>
        /// Starts a match on the map variant whose scene is <paramref name="scenePath"/>, with <paramref name="humans"/>
        /// keyboard/editor players and <paramref name="bots"/> AI bots. Uses <paramref name="mode"/> when it supports the
        /// map, otherwise the first implemented mode that does. Returns false when nothing can play the scene.
        /// </summary>
        internal static bool PlayScene(string scenePath, int humans, int bots, GameModeDescription mode)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return false;

            GameModeOption option = FindModeForScene(scenePath, mode);
            if (option == null)
                return false;

            int maxPlayers = option.Description.MaxPlayers;
            humans = Mathf.Clamp(humans, 1, maxPlayers);
            SessionState.SetString(SelectedGameModeKey, option.AssetPath);
            SessionState.SetString(SelectedMapKey, scenePath);
            SessionState.SetInt(SelectedPlayerCountKey, Mathf.Max(humans, option.Description.MinPlayers - bots));
            SessionState.SetInt(BotCountKey, Mathf.Clamp(bots, 0, maxPlayers - humans));
            PlaySelectedConfiguration();
            return true;
        }

        private static GameModeOption FindModeForScene(string scenePath, GameModeDescription preferred)
        {
            GameModeOption fallback = null;
            foreach (GameModeOption option in FindGameModes())
            {
                if (FindImplementation(option.Description) == null ||
                    FindSupportedMaps(option.Description).All(map => map.Scene.Path != scenePath))
                    continue;
                if (preferred == null || option.Description == preferred)
                    return option;
                fallback ??= option;
            }

            return fallback;
        }

        private static void AddMapItems(GenericMenu menu, GameLoadingParams configuration)
        {
            var mode = configuration?.GameModeDescription as GameModeDescription ??
                       FindGameModes().FirstOrDefault(candidate => candidate.AssetPath ==
                           SessionState.GetString(SelectedGameModeKey, string.Empty))?.Description;
            if (mode == null)
            {
                menu.AddDisabledItem(new GUIContent("Map Variant/Select a game mode first"));
                return;
            }

            var maps = FindSupportedMaps(mode);
            if (maps.Length == 0)
            {
                menu.AddDisabledItem(new GUIContent("Map Variant/No supported maps found"));
                return;
            }

            foreach (var map in maps)
            {
                var capturedMap = map;
                menu.AddItem(
                    new GUIContent($"Map Variant/{map.Scene.Name}"),
                    SessionState.GetString(SelectedMapKey, string.Empty) == map.Scene.Path,
                    () =>
                    {
                        SessionState.SetString(SelectedMapKey, capturedMap.Scene.Path);
                        UpdateToolbar();
                    });
            }
        }

        private static void AddPlayerCountItems(GenericMenu menu, GameLoadingParams configuration)
        {
            var mode = configuration?.GameModeDescription ??
                       FindGameModes().FirstOrDefault(candidate => candidate.AssetPath ==
                           SessionState.GetString(SelectedGameModeKey, string.Empty))?.Description;
            if (mode == null)
            {
                menu.AddDisabledItem(new GUIContent("Player Count/Select a game mode first"));
                return;
            }

            var selectedCount = SessionState.GetInt(SelectedPlayerCountKey, mode.MinPlayers);
            for (var count = mode.MinPlayers;
                 count <= mode.MaxPlayers;
                 count++)
            {
                var capturedCount = count;
                menu.AddItem(
                    new GUIContent($"Player Count/{count}"),
                    selectedCount == count,
                    () =>
                    {
                        SessionState.SetInt(SelectedPlayerCountKey, capturedCount);
                        UpdateToolbar();
                    });
            }
        }

        private static void AddShipItems(GenericMenu menu, GameLoadingParams configuration)
        {
            var ships = FindShips();
            if (configuration == null || ships.Length == 0)
            {
                menu.AddDisabledItem(new GUIContent("Ship/No ships configured in ShipDB"));
                return;
            }

            menu.AddSeparator(string.Empty);
            for (var playerIndex = 0; playerIndex < configuration.PlayerCount; playerIndex++)
            {
                var capturedPlayerIndex = playerIndex;
                var selectedShipPath = SessionState.GetString(GetSelectedShipKey(playerIndex), string.Empty);
                foreach (var ship in ships)
                {
                    var capturedShip = ship;
                    menu.AddItem(
                        new GUIContent($"Ship/Player {playerIndex + 1}/{ship.name}"),
                        selectedShipPath == AssetDatabase.GetAssetPath(ship),
                        () =>
                        {
                            SessionState.SetString(GetSelectedShipKey(capturedPlayerIndex),
                                AssetDatabase.GetAssetPath(capturedShip));
                            UpdateToolbar();
                        });
                }
            }
        }

        private static void SelectGameMode(GameModeOption mode)
        {
            SessionState.SetString(SelectedGameModeKey, mode.AssetPath);
            SessionState.EraseString(SelectedMapKey);
            SessionState.SetInt(SelectedPlayerCountKey, mode.Description.MinPlayers);
            UpdateToolbar();
        }

        private static AbstractGameModeImplementation FindImplementation(GameModeDescription description)
        {
            var registry = AssetDatabase.FindAssets("t:GameModeImplementationRegistry", new[] { GameModesFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GameModeImplementationRegistry>)
                .FirstOrDefault(asset => asset != null);
            return registry != null ? registry.GetImplementation(description) : null;
        }

        private static GameModeOption[] FindGameModes()
        {
            return AssetDatabase.FindAssets("t:GameModeDescription", new[] { GameModesFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(path => new GameModeOption
                {
                    AssetPath = path,
                    Description = AssetDatabase.LoadAssetAtPath<GameModeDescription>(path)
                })
                .Where(mode => mode.Description != null)
                .OrderBy(GetModeName, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        private static IMapVariant[] FindSupportedMaps(GameModeDescription mode)
        {
            return mode.GetSupportedMapVariants()
                ?.Where(map => map != null && map.Scene != null)
                .OrderBy(map => map.Scene.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray() ?? Array.Empty<IMapVariant>();
        }

        private static ShipDefinitionAsset[] FindShips()
        {
            if (!s_HasLoadedShipDatabase)
                EditorApplication.delayCall += RefreshShipDatabase;

            return s_ShipDatabase?.Ships
                .Where(ship => ship != null)
                .OrderBy(ship => ship.name, StringComparer.OrdinalIgnoreCase)
                .ToArray() ?? Array.Empty<ShipDefinitionAsset>();
        }

        private static ShipDefinitionAsset GetSelectedShip(ShipDefinitionAsset[] ships, int playerIndex)
        {
            var selectedPath = SessionState.GetString(GetSelectedShipKey(playerIndex), string.Empty);
            var ship = ships.FirstOrDefault(candidate => AssetDatabase.GetAssetPath(candidate) == selectedPath);
            if (ship != null)
                return ship;

            ship = ships[0];
            SessionState.SetString(GetSelectedShipKey(playerIndex), AssetDatabase.GetAssetPath(ship));
            return ship;
        }

        private static string GetSelectedShipKey(int playerIndex)
        {
            return $"{SelectedShipKeyPrefix}{playerIndex}";
        }

        private static string GetModeName(GameModeOption mode)
        {
            return string.IsNullOrWhiteSpace(mode.Description.Name)
                ? Path.GetFileNameWithoutExtension(mode.AssetPath)
                : mode.Description.Name;
        }

        private static string GetModeShortName(GameModeOption mode)
        {
            return string.IsNullOrWhiteSpace(mode.Description.ShortName)
                ? GetModeName(mode)
                : mode.Description.ShortName;
        }

        private static void StartConfiguration(GameLoadingParams configuration)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            var loadingScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(LoadingScenePath);
            var mapScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(configuration.Map.Scene.Path);
            if (loadingScene == null || mapScene == null)
            {
                Debug.LogError($"Could not start the selected configuration through '{LoadingScenePath}'.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            SessionState.SetString(SelectedGameModeKey, FindGameModePath(configuration.GameModeDescription));
            SessionState.SetString(SelectedMapKey, configuration.Map.Scene.Path);
            SessionState.SetInt(SelectedPlayerCountKey, configuration.PlayerCount);
            SessionState.SetString(
                PreviousStartSceneKey,
                AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            EditorSceneManager.playModeStartScene = loadingScene;
            SessionState.SetBool(StartRequestedKey, true);
            EditorApplication.isPlaying = true;
            UpdateToolbar();
            // Unity can refuse the request (e.g. compile errors) without raising playModeStateChanged.
            EditorApplication.update -= WatchForRefusedPlay;
            EditorApplication.update += WatchForRefusedPlay;
        }

        private static void WatchForRefusedPlay()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.update -= WatchForRefusedPlay;
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            EditorApplication.update -= WatchForRefusedPlay;
            if (!SessionState.GetBool(StartRequestedKey, false))
                return;

            SessionState.EraseBool(StartRequestedKey);
            RestorePreviousStartScene();
            UpdateToolbar();
        }

        private static void StoreInStartupInfo(GameLoadingParams configuration)
        {
            GameStartupInfo.SetGameMode(configuration.GameModeDescription);
            GameStartupInfo.SetMap(configuration.Map);

            // Only a Play Level request sets bots; the plain toolbar play keeps whatever Bot Setup chose.
            int botCount = SessionState.GetInt(BotCountKey, -1);
            SessionState.EraseInt(BotCountKey);
            if (botCount >= 0)
                GameStartupInfo.Bots.SetCount(botCount);

            foreach (var player in configuration.Players)
            {
                if (configuration.GetShipForPlayer(player, out var ship))
                    GameStartupInfo.SetShipForPlayer(player, ship);
            }
        }

        private static string FindGameModePath(IGameModeDescription description)
        {
            return FindGameModes().FirstOrDefault(mode => mode.Description == (GameModeDescription)description)?.AssetPath ?? string.Empty;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                var startRequested = SessionState.GetBool(StartRequestedKey, false);
                SessionState.EraseBool(StartRequestedKey);
                if (!startRequested)
                {
                    UpdateToolbar();
                    return;
                }

                try
                {
                    var configuration = GetSelectedConfiguration();
                    var coordinator = UnityEngine.Object.FindAnyObjectByType<GameStartupCoordinator>(FindObjectsInactive.Include);
                    if (configuration != null && coordinator != null)
                    {
                        StoreInStartupInfo(configuration);
                        // The coordinator's Start may already have run with nothing pending; this call covers that order.
                        coordinator.TryLoadFromStartupInfo();
                    }
                    else if (configuration != null)
                        EditorApplication.isPlaying = false;
                }
                finally
                {
                    // Must run even if startup throws, or LoadingScene stays the play-mode start scene.
                    RestorePreviousStartScene();
                    UpdateToolbar();
                }

                return;
            }

            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(StartRequestedKey);
                // Defer one tick: isPlayingOrWillChangePlaymode can still read true inside this callback.
                EditorApplication.delayCall += UpdateToolbar;
            }

            UpdateToolbar();
        }

        private static void RestorePreviousStartScene()
        {
            var previousPath = SessionState.GetString(PreviousStartSceneKey, string.Empty);
            SessionState.EraseString(PreviousStartSceneKey);
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previousPath)
                ? null
                : AssetDatabase.LoadAssetAtPath<SceneAsset>(previousPath);
        }

        private static void UpdateToolbar()
        {
            MainToolbar.Refresh(ToolbarPath);
            MainToolbar.Refresh(RecentScenesToolbarPath);
            LevelPlayLauncher.RaisePlayStateChanged();
        }
    }
}
