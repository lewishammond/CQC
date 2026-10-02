using System;
using CQC.Game.ShipDefinition;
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
    public class ShipBrowseFlow : MonoBehaviour
    {
        private const string JoinMap = "JoinUI";

        [SerializeField] private ShipRoster roster;
        [SerializeField] private PlayerInput input;

        [Header("Events")]
        public UnityEvent<ShipDefinition> onSelectionChanged;

        public event Action<ShipDefinition> SelectionChanged;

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
        }

        private void OnDisable()
        {
            nextShip.performed -= HandleNextShip;
            prevShip.performed -= HandlePrevShip;

            if (joinUi != null)
                joinUi.PlayerChanged -= OnPlayerChanged;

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
        private void HandleNextShip(InputAction.CallbackContext context) => Select(cursor.Next());
        private void HandlePrevShip(InputAction.CallbackContext context) => Select(cursor.Prev());

        private void OnPlayerChanged()
        {
            cursor = new ShipRosterCursor(cursor.Count);
            if (activeView != null)
                activeView.Show(roster, cursor, instant: true);
            RaiseSelectionChanged();
        }

        private void Select(ShipRosterCursor next)
        {
            if (roster == null || roster.Count < 2)
                return;

            cursor = next;
            if (activeView != null)
                activeView.Show(roster, cursor, instant: false);
            RaiseSelectionChanged();
        }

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
