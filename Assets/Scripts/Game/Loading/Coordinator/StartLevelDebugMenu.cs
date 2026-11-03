#if CQC_DEBUG_LOADING && EXT_DEBUG_ENABLE && CQC_DEBUG_ALLOW_LVL_MENU
using System;
using System.Collections.Generic;
using System.Linq;
using CQC.Game.DebugMenu;
using CQC.Game.GameModes;
using CQC.Game.Maps;
using extDebug.Menu;
using Game.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.SceneManagement;

namespace CQC.Game.Loading
{
    [DefaultExecutionOrder(-10000)]
    [AutoStaticsCleanup]
    internal sealed partial class StartLevelDebugMenu : MonoBehaviour
    {
        private const string GameModeLabel = "GameMode";
        private const string LoadingSceneName = "LoadingScene";

        private static StartLevelDebugMenu s_Instance;

        private readonly List<GameModeDescription> m_GameModes = new();
        private readonly List<IMapVariant> m_MapVariants = new();
        private string m_Status = "Loading game modes...";
        private int m_SelectedMode;
        private int m_SelectedMap;
        private int m_SelectedPlayerCount = 1;
        private bool m_MenuRegistered;
        private UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<IList<GameModeDescription>> m_GameModesHandle;
        private UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<IList<Map>> m_MapsHandle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateInstance()
        {
            if (s_Instance != null)
                return;

            var gameObject = new GameObject(nameof(StartLevelDebugMenu));
            DontDestroyOnLoad(gameObject);
            s_Instance = gameObject.AddComponent<StartLevelDebugMenu>();
        }

        private async void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            RegisterStatusItem();

            m_MapsHandle = Addressables.LoadAssetsAsync<Map>("Map", null);
            m_GameModesHandle = Addressables.LoadAssetsAsync<GameModeDescription>(GameModeLabel, null);
            while (!m_MapsHandle.IsDone || !m_GameModesHandle.IsDone)
                await Awaitable.NextFrameAsync();

            if (m_MapsHandle.Status != UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationStatus.Succeeded ||
                m_GameModesHandle.Status != UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationStatus.Succeeded)
            {
                m_Status = "Failed to load game modes";
                Debug.LogError("Could not load the Addressables map or game-mode catalog.", this);
                DM.Root.RequestRepaint();
                return;
            }

            m_GameModes.AddRange(m_GameModesHandle.Result
                .Where(mode => mode != null)
                .OrderBy(mode => mode.Name, StringComparer.OrdinalIgnoreCase));

            if (m_GameModes.Count == 0)
            {
                m_Status = "No game modes found";
                DM.Root.RequestRepaint();
                return;
            }

            SetSelectedMode(0);
            RegisterSelectionItems();
            m_Status = "Ready";
            DM.Root.RequestRepaint();
        }

        private void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        private void RegisterStatusItem()
        {
            DM.Add(DebugMenuPaths.StartLevel + "Status", () => m_Status);
        }

        private void RegisterSelectionItems()
        {
            if (m_MenuRegistered)
                return;

            m_MenuRegistered = true;
            DM.Add(DebugMenuPaths.StartLevel + "Game Mode", GetSelectedModeName, SetSelectedMode,
                m_GameModes.Select(GetModeName).ToArray());
            DM.Add(DebugMenuPaths.StartLevel + "Map Variant", GetSelectedMapName, SetSelectedMap,
                m_MapVariants.Select(map => map.DisplayName).ToArray());
            DM.Add(DebugMenuPaths.StartLevel + "Player Count", () => m_SelectedPlayerCount,
                SetSelectedPlayerCount, GetPlayerCountVariants());
            DM.Add(DebugMenuPaths.StartLevel + "Start", _ => StartSelectedLevel(), "Load the selected configuration");
        }

        private string GetSelectedModeName()
        {
            return m_GameModes.Count == 0 ? "—" : GetModeName(m_GameModes[m_SelectedMode]);
        }

        private string GetSelectedMapName()
        {
            return m_MapVariants.Count == 0 ? "—" : m_MapVariants[m_SelectedMap].DisplayName;
        }

        private void SetSelectedMode(string modeName)
        {
            var index = m_GameModes.FindIndex(mode => GetModeName(mode) == modeName);
            if (index >= 0)
                SetSelectedMode(index);
        }

        private void SetSelectedMode(int index)
        {
            m_SelectedMode = Mathf.Clamp(index, 0, m_GameModes.Count - 1);
            m_MapVariants.Clear();
            m_MapVariants.AddRange(m_GameModes[m_SelectedMode].GetSupportedMapVariants()
                .Where(map => map != null && map.Scene != null)
                .OrderBy(map => map.DisplayName, StringComparer.OrdinalIgnoreCase));
            m_SelectedMap = 0;
            m_SelectedPlayerCount = m_GameModes[m_SelectedMode].MinPlayers;
        }

        private void SetSelectedMap(string mapName)
        {
            var index = m_MapVariants.FindIndex(map => map.DisplayName == mapName);
            if (index >= 0)
                m_SelectedMap = index;
        }

        private void SetSelectedPlayerCount(int playerCount)
        {
            var mode = m_GameModes[m_SelectedMode];
            m_SelectedPlayerCount = Mathf.Clamp(playerCount, mode.MinPlayers, mode.MaxPlayers);
        }

        private int[] GetPlayerCountVariants()
        {
            if (m_GameModes.Count == 0)
                return Array.Empty<int>();

            var mode = m_GameModes[m_SelectedMode];
            return Enumerable.Range(mode.MinPlayers, mode.MaxPlayers - mode.MinPlayers + 1).ToArray();
        }

        private void StartSelectedLevel()
        {
            if (m_GameModes.Count == 0 || m_MapVariants.Count == 0)
            {
                m_Status = "No playable configuration selected";
                DM.Root.RequestRepaint();
                return;
            }

            var mode = m_GameModes[m_SelectedMode];

            // Nobody went through PlayerJoin, so seat the chosen number of input-less players; the coordinator gives them ships.
            var playerDatabase = IPlayerDatabase.Get();
            if (playerDatabase.IsLocked)
                playerDatabase.Unlock();
            playerDatabase.ResetPlayers();
            for (var playerId = 1; playerId <= m_SelectedPlayerCount; playerId++)
                playerDatabase.AddPlayer(new Player(playerId, default));

            GameStartupInfo.SetGameMode(mode);
            GameStartupInfo.SetMap(m_MapVariants[m_SelectedMap]);
            m_Status = "Starting...";
            SceneManager.LoadScene(LoadingSceneName, LoadSceneMode.Single);
        }

        private static string GetModeName(GameModeDescription mode)
        {
            return string.IsNullOrWhiteSpace(mode.Name) ? mode.name : mode.Name;
        }
    }
}
#endif
