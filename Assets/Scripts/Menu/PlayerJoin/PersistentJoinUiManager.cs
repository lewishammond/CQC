using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CQC.Game.Splitscreen;
using Game.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

using PlayerCapacity = Game.Player.PlayerCount;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>Keeps each player's JoinUI instance while split-screen viewports are rebuilt.</summary>
    public class PersistentJoinUiManager : SplitScreenPlayerUiManager
    {
        [SerializeField] private GameObject joinUiTemplate;

        [Tooltip("Views built the first time the manager is set up. Instantiating a JoinUI is expensive, " +
                 "so pre-spawning every supported slot means joining a player only shows a pooled view.")]
        [SerializeField, Range(0, PlayerCapacity.MaxSupported)]
        private int prewarmViewCount = PlayerCapacity.MaxSupported;

        private readonly Dictionary<IPlayer, PlayerJoinUI> m_Views = new(PlayerReferenceComparer.Instance);
        private readonly List<IPlayer> m_OrderedPlayers = new();
        private readonly List<IPlayer> m_RemovedPlayers = new();

        // A player who leaves returns their view to the pool instead of destroying it, so the next
        // join reuses an already built view rather than instantiating one mid-frame.
        private readonly List<PlayerJoinUI> m_FreeViews = new();
        private readonly List<PlayerJoinUI> m_ShownViews = new();
        private readonly List<InputActionAsset> m_OwnedActions = new();
        private SplitscreenCamera[] m_Cameras;
        private GameObject m_ViewTemplate;
        private InputActionAsset m_ViewTemplateActions;
        private bool m_HasPrewarmed;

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

            BeginPrewarm();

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

            foreach (var view in m_FreeViews)
            {
                if (view != null)
                    DestroyView(view.gameObject);
            }

            m_Views.Clear();
            m_FreeViews.Clear();
            m_OrderedPlayers.Clear();

            foreach (var actions in m_OwnedActions)
                DestroyPooledObject(actions);
            m_OwnedActions.Clear();

            if (m_ViewTemplateActions != null)
                DestroyPooledObject(m_ViewTemplateActions);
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
                    ReleaseView(view);
                m_Views.Remove(player);
            }

            m_ShownViews.Clear();
            m_OrderedPlayers.Clear();
            for (var playerIndex = 0; playerIndex < players.Count; playerIndex++)
            {
                var player = players[playerIndex];
                if (player == null)
                    throw new ArgumentException("Split-screen players cannot be null.", nameof(players));

                m_OrderedPlayers.Add(player);
                var isNewView = !m_Views.TryGetValue(player, out var view) || view == null;
                if (isNewView)
                {
                    view = TakeView();
                    if (view == null)
                        continue;
                    m_Views[player] = view;
                }

                view.name = $"Player {player.PlayerID} HUD";
                // A pooled view is still disabled here, so its layout and player are set before it shows.
                view.ConfigureJoinUi(m_Cameras[playerIndex], player, players.Count,
                    GetHudScaleForPlayerCount(players.Count),
                    GetHudPaddingForPlayer(players.Count, playerIndex + 1));

                if (isNewView)
                    m_ShownViews.Add(view);
            }

            foreach (var view in m_ShownViews)
            {
                view.gameObject.SetActive(true);
                // PlayerInput only has a valid InputUser once the whole view is active.
                view.SyncInputUser();
            }

            m_ShownViews.Clear();
        }

        private void Start()
        {
            // Building the pool here keeps it off the join path: Start runs before any LateUpdate,
            // so the first join finds views already waiting.
            BeginPrewarm();
        }

        /// <summary>
        /// Fills the pool one view per frame. Instantiating a JoinUI costs a few milliseconds
        /// (TextMeshPro constructors and prefab deserialization), so building all of them in one
        /// call would only move the spike from the join to the scene's first frame.
        /// </summary>
        private void BeginPrewarm()
        {
            // Edit Mode has no coroutines and no frames to spread the work over.
            if (m_HasPrewarmed || prewarmViewCount <= 0 || !Application.isPlaying)
                return;

            m_HasPrewarmed = true;
            StartCoroutine(PrewarmOverFrames());
        }

        private IEnumerator PrewarmOverFrames()
        {
            while (m_FreeViews.Count < prewarmViewCount)
            {
                var view = CreateView();
                if (view == null)
                    yield break;

                m_FreeViews.Add(view);
                yield return null;
            }
        }

        private PlayerJoinUI TakeView()
        {
            while (m_FreeViews.Count > 0)
            {
                var lastIndex = m_FreeViews.Count - 1;
                var pooled = m_FreeViews[lastIndex];
                m_FreeViews.RemoveAt(lastIndex);
                if (pooled != null)
                    return pooled;
            }

            return CreateView();
        }

        private void ReleaseView(PlayerJoinUI view)
        {
            view.gameObject.SetActive(false);
            m_FreeViews.Add(view);
        }

        private PlayerJoinUI CreateView()
        {
            if (joinUiTemplate == null || !joinUiTemplate.TryGetComponent<PlayerJoinUI>(out _))
            {
                Debug.LogWarning("Persistent split-screen UI needs a JoinUI prefab with PlayerJoinUI on its root.", this);
                return null;
            }

            // The template is inactive, so the clone starts disabled and nothing on it reacts to input
            // until the view is assigned a player and shown.
            var viewObject = Instantiate(GetViewTemplate());
            viewObject.SetActive(false);
            SceneManager.MoveGameObjectToScene(viewObject, gameObject.scene);

            if (viewObject.TryGetComponent<PlayerInput>(out var input))
            {
                // Each view needs its own actions asset: pairing one shared asset to a player's devices
                // restricts it to those devices and hides every other device from the other views.
                if (input.actions != null)
                {
                    var actions = Instantiate(input.actions);
                    actions.name = input.actions.name;
                    input.actions = actions;
                    m_OwnedActions.Add(actions);
                }

                // Auto-switching would pair devices from other players with this view's user.
                input.neverAutoSwitchControlSchemes = true;
            }

            ApplyCurrentUIFlagsTo(viewObject);

            return viewObject.GetComponent<PlayerJoinUI>();
        }

        /// <summary>
        /// PlayerInput only copies its actions when another active PlayerInput already uses them, so views are
        /// made from an inactive copy of the prefab that has its own actions asset, and each view then clones
        /// that asset again for itself.
        /// </summary>
        private GameObject GetViewTemplate()
        {
            if (m_ViewTemplate != null)
                return m_ViewTemplate;

            var holder = new GameObject("JoinUI Template");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            m_ViewTemplate = Instantiate(joinUiTemplate, holder.transform);
            m_ViewTemplate.SetActive(false);

            if (!m_ViewTemplate.TryGetComponent<PlayerInput>(out var input))
                return m_ViewTemplate;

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
            DestroyPooledObject(viewObject);
        }

        private static void DestroyPooledObject(UnityEngine.Object target)
        {
            if (target == null)
                return;

            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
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
