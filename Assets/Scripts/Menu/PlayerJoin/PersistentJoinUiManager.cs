using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CQC.Game.Splitscreen;
using Game.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>Keeps each player's JoinUI instance while split-screen viewports are rebuilt.</summary>
    public class PersistentJoinUiManager : SplitScreenPlayerUiManager
    {
        [SerializeField] private GameObject joinUiTemplate;

        private readonly Dictionary<IPlayer, PlayerJoinUI> m_Views = new(PlayerReferenceComparer.Instance);
        private readonly List<IPlayer> m_OrderedPlayers = new();
        private readonly List<IPlayer> m_RemovedPlayers = new();
        private SplitscreenCamera[] m_Cameras;
        private GameObject m_ViewTemplate;
        private InputActionAsset m_ViewTemplateActions;

        protected override void OnUIFlagsChanged()
        {
            foreach (var view in m_Views.Values)
                ApplyCurrentUIFlagsTo(view.gameObject);
        }

        protected override void SetupPlayerUis(SplitscreenCamera[] cameras, IReadOnlyList<IPlayer> players)
        {
            if (cameras == null)
                throw new ArgumentNullException(nameof(cameras));
            if (players != null && players.Count != cameras.Length)
                throw new ArgumentException("Each split-screen camera must have a player.", nameof(players));

            const float yProgression = 100f;
            for (int i = 0; i < cameras.Length; i++)
            {
                var splitscreenCamera = cameras[i];
                splitscreenCamera.transform.position = new Vector3(splitscreenCamera.transform.position.x,
                    yProgression * i, splitscreenCamera.transform.position.z);
            }

            m_Cameras = cameras;
            if (players != null)
                Synchronize(players);
        }

        protected override void SetPlayers(IReadOnlyList<IPlayer> players)
        {
            if (players == null)
                throw new ArgumentException("Each split-screen HUD must have a player.", nameof(players));

            if (m_Cameras != null)
                Synchronize(players);
        }

        protected override bool GetUIForPlayer<T>(IPlayer player, out T playerUi)
        {
            if (player != null && m_Views.TryGetValue(player, out var view) && view is T typedView)
            {
                playerUi = typedView;
                return true;
            }

            playerUi = null;
            return false;
        }

        protected override bool GetUIByIndex<T>(int playerIndex, out T playerUi)
        {
            if (playerIndex >= 0 && playerIndex < m_OrderedPlayers.Count)
                return GetUIForPlayer(m_OrderedPlayers[playerIndex], out playerUi);

            playerUi = null;
            return false;
        }

        protected override void OnValidate()
        {
            base.OnValidate();

            if (Application.isPlaying && m_Cameras != null && m_OrderedPlayers.Count == m_Cameras.Length)
                Synchronize(new List<IPlayer>(m_OrderedPlayers));
        }

        protected override void OnDestroy()
        {
            foreach (var view in m_Views.Values)
            {
                if (view != null)
                    DestroyView(view.gameObject);
            }

            m_Views.Clear();
            m_OrderedPlayers.Clear();
            if (m_ViewTemplateActions != null)
            {
                if (Application.isPlaying)
                    Destroy(m_ViewTemplateActions);
                else
                    DestroyImmediate(m_ViewTemplateActions);
            }
            base.OnDestroy();
        }

        private void Synchronize(IReadOnlyList<IPlayer> players)
        {
            if (players.Count != m_Cameras.Length)
                throw new ArgumentException("Each split-screen camera must have a player.", nameof(players));

            m_RemovedPlayers.Clear();
            foreach (var entry in m_Views)
            {
                if (!ContainsPlayer(players, entry.Key))
                    m_RemovedPlayers.Add(entry.Key);
            }

            foreach (var player in m_RemovedPlayers)
            {
                var view = m_Views[player];
                if (view != null)
                    DestroyView(view.gameObject);
                m_Views.Remove(player);
            }

            m_OrderedPlayers.Clear();
            for (var playerIndex = 0; playerIndex < players.Count; playerIndex++)
            {
                var player = players[playerIndex];
                if (player == null)
                    throw new ArgumentException("Split-screen players cannot be null.", nameof(players));

                m_OrderedPlayers.Add(player);
                if (!m_Views.TryGetValue(player, out var view) || view == null)
                {
                    view = CreateView(player);
                    if (view == null)
                        continue;
                    m_Views[player] = view;
                }

                view.name = $"Player {player.PlayerID} HUD";
                view.ConfigureJoinUi(m_Cameras[playerIndex], player, players.Count,
                    GetHudScaleForPlayerCount(players.Count),
                    GetHudPaddingForPlayer(players.Count, playerIndex + 1));
            }
        }

        private PlayerJoinUI CreateView(IPlayer player)
        {
            if (joinUiTemplate == null || !joinUiTemplate.TryGetComponent<PlayerJoinUI>(out _))
            {
                Debug.LogWarning("Persistent split-screen UI needs a JoinUI prefab with PlayerJoinUI on its root.", this);
                return null;
            }

            GameObject viewObject;
            if (player.InputUser.valid && player.InputUser.pairedDevices.Count > 0)
            {
                // Pairs the view's own PlayerInput to only this player's devices from the moment it enables,
                // so its actions never react to another player's device.
                var input = PlayerInput.Instantiate(GetViewTemplate(), controlScheme: null,
                    pairWithDevices: player.InputUser.pairedDevices.ToArray());
                viewObject = input.gameObject;
            }
            else
            {
                viewObject = Instantiate(joinUiTemplate);
            }

            SceneManager.MoveGameObjectToScene(viewObject, gameObject.scene);
            var view = viewObject.GetComponent<PlayerJoinUI>();

            ApplyCurrentUIFlagsTo(viewObject);

            return view;
        }

        /// <summary>
        /// PlayerInput only copies its actions when another active PlayerInput already uses them, so the first
        /// view would run on the project-wide asset. Pairing it to its player then restricts that shared asset to
        /// the player's devices, which hides every other device from the join action. Views are made from an
        /// inactive copy of the prefab that has its own actions asset instead.
        /// </summary>
        private GameObject GetViewTemplate()
        {
            if (m_ViewTemplate != null)
                return m_ViewTemplate;

            var holder = new GameObject("JoinUI Template");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            m_ViewTemplate = Instantiate(joinUiTemplate, holder.transform);

            var input = m_ViewTemplate.GetComponent<PlayerInput>();
            var shared = input.actions;
            if (shared != null)
            {
                m_ViewTemplateActions = Instantiate(shared);
                m_ViewTemplateActions.name = shared.name;

                // The setter disables the asset it replaces; keep the shared asset's maps as they were.
                var enabledMaps = new List<InputActionMap>();
                foreach (var map in shared.actionMaps)
                {
                    if (map.enabled)
                        enabledMaps.Add(map);
                }

                input.actions = m_ViewTemplateActions;
                foreach (var map in enabledMaps)
                    map.Enable();
            }

            return m_ViewTemplate;
        }

        private static bool ContainsPlayer(IReadOnlyList<IPlayer> players, IPlayer candidate)
        {
            foreach (var player in players)
            {
                if (ReferenceEquals(player, candidate))
                    return true;
            }

            return false;
        }

        private static void DestroyView(GameObject viewObject)
        {
            viewObject.SetActive(false);
            if (Application.isPlaying)
                Destroy(viewObject);
            else
                DestroyImmediate(viewObject);
        }

        [NoAutoStaticsCleanup]
        private sealed class PlayerReferenceComparer : IEqualityComparer<IPlayer>
        {
            internal static readonly PlayerReferenceComparer Instance = new();

            public bool Equals(IPlayer left, IPlayer right) => ReferenceEquals(left, right);

            public int GetHashCode(IPlayer player) => RuntimeHelpers.GetHashCode(player);
        }
    }
}
