using CQC.Game.DebugMenu;
using Unity.Scripting.LifecycleManagement;
using System;
using CQC.Game.ShipDefinition;
using Game.Player;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace CQC.Game.Menu.PlayerJoin.ShipBrowse
{
    // Inside the namespace so it wins over the CQC.Game.ShipDefinition namespace of the same name.
    using ShipDefinition = CQC.Game.ShipDefinition.ShipDefinition;

    /// <summary>
    /// Tabs a player through the ships in a <see cref="ShipRoster"/>. Sits on the JoinUI root next to its
    /// PlayerInput and listens to that PlayerInput's JoinUI/NextShip and JoinUI/PrevShip actions, the same way
    /// NameSelectionFlow and ReadyUp do.
    /// Each layout below the root (JoinUI-1/2/4) has its own <see cref="ShipBrowseView"/>: the one in the active
    /// layout is driven, and the selection is kept here so it follows the player if the active layout changes.
    /// </summary>
    [AutoStaticsCleanup]
    public partial class ShipBrowseFlow : MonoBehaviour
    {
        private const string JoinMap = "JoinUI";

        [SerializeField] private ShipRoster roster;
        [SerializeField] private PlayerInput input;
        [SerializeField] private PlayerReadyManager readyManager;

        [Header("Events")]
        public UnityEvent<ShipDefinition> onSelectionChanged;

        public event Action<ShipDefinition> SelectionChanged;

        /// <summary>Any player tabbed to another ship (+1 next, -1 previous). For presentation such as audio.</summary>
        public static event Action<int> AnyBrowsed;

        private InputAction nextShip;
        private InputAction prevShip;
        private ShipBrowseView[] views;
        private ShipBrowseView activeView;
        private ShipRosterCursor cursor;
        private PlayerJoinUI joinUi;

        public ShipDefinition SelectedShip =>
            roster != null && roster.Count > 0 ? roster[cursor.Index] : null;

        private void OnEnable()
        {
            if (input == null)
                input = GetComponentInParent<PlayerInput>();
            if (readyManager == null)
                readyManager = FindAnyObjectByType<PlayerReadyManager>();

            cursor = new ShipRosterCursor(roster != null ? roster.Count : 0);

            // Looked up here, not in Awake: PlayerInput may swap in its own copy of the actions when it enables.
            // Same as NameSelectionFlow and ReadyUp, so it is this player's PlayerInput that drives it.
            nextShip = input.actions[JoinMap + "/NextShip"];
            prevShip = input.actions[JoinMap + "/PrevShip"];
            nextShip.performed += HandleNextShip;
            prevShip.performed += HandlePrevShip;

            // Views are pooled, so a new player must not inherit the previous player's selection.
            joinUi = GetComponentInParent<PlayerJoinUI>();
            if (joinUi != null)
                joinUi.PlayerChanged += OnPlayerChanged;

            if (readyManager != null)
                readyManager.ReadyChanged += OnReadyChanged;
        }

        private void OnDisable()
        {
            nextShip.performed -= HandleNextShip;
            prevShip.performed -= HandlePrevShip;

            if (joinUi != null)
                joinUi.PlayerChanged -= OnPlayerChanged;

            if (readyManager != null)
                readyManager.ReadyChanged -= OnReadyChanged;

            joinUi = null;
            activeView = null;
        }

        private void LateUpdate()
        {
            // The active layout changed (e.g. player count changed): show the selection on the new one.
            var view = FindActiveView();
            if (view == activeView)
                return;

            activeView = view;
            if (activeView != null)
                activeView.Show(roster, cursor, instant: true);
        }

        // Not named On<ActionName>: PlayerInput's Send Messages behaviour looks up methods by that name for every
        // action and throws when the signature isn't the one it sends.
        private void HandleNextShip(InputAction.CallbackContext context) => Select(cursor.Next(), 1);
        private void HandlePrevShip(InputAction.CallbackContext context) => Select(cursor.Prev(), -1);

        // Views are pooled, so start from the ship the newly bound player already owns (if any), not the last
        // player's selection.
        private void OnPlayerChanged()
        {
            var owned = roster != null && joinUi != null && joinUi.Player != null
                ? roster.IndexOf(joinUi.Player.SelectedShip)
                : -1;
            cursor = new ShipRosterCursor(cursor.Count, Mathf.Max(owned, 0));

            if (activeView != null)
                activeView.Show(roster, cursor, instant: true);
            RaiseSelectionChanged();
        }

        // Readying up locks in the shown ship; un-readying clears it.
        private void OnReadyChanged(IPlayer player, bool ready)
        {
            if (joinUi == null || !ReferenceEquals(joinUi.Player, player))
                return;

            player.SelectedShip = ready ? SelectedShip : null;

            #if CQC_DEBUG_PLAYER_READY && EXT_DEBUG_ENABLE
            var shipName = player.SelectedShip is ShipDefinition ship ? ship.DisplayName : "none";
            extDebug.Notifications.DN.Notify(this,
                ready ? $"Player {player.PlayerID} locked in ship {shipName}." : $"Player {player.PlayerID} ship cleared.",
                DebugNotify.Brief);
            #endif
        }

        private void Select(ShipRosterCursor next, int direction)
        {
            if (roster == null || roster.Count < 2)
                return;

            // The choice is locked in while ready, so the recorded ship can't diverge from the shown one.
            if (IsReady())
                return;

            cursor = next;
            if (activeView != null)
                activeView.Show(roster, cursor, instant: false);
            RaiseSelectionChanged();
            AnyBrowsed?.Invoke(direction);
        }

        private bool IsReady() =>
            readyManager != null && joinUi != null && joinUi.Player != null && readyManager.IsReady(joinUi.Player);

        private void RaiseSelectionChanged()
        {
            var ship = SelectedShip;
            SelectionChanged?.Invoke(ship);
            onSelectionChanged?.Invoke(ship);
        }

        /// <summary>The ship browser in the layout that is currently shown.</summary>
        private ShipBrowseView FindActiveView()
        {
            // The layouts never change after the view is built, so look them up once: this runs every LateUpdate.
            views ??= GetComponentsInChildren<ShipBrowseView>(true);

            foreach (var view in views)
            {
                // Layout = the ancestor directly under this root.
                var layout = view.transform;
                while (layout.parent != null && layout.parent != transform)
                    layout = layout.parent;

                if (layout.gameObject.activeInHierarchy)
                    return view;
            }

            return null;
        }
    }
}
