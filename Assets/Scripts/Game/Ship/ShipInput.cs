using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Ship
{
    /// <summary>
    /// The ship's input, driven by its pilot's own <see cref="InputUser"/> rather than a PlayerInput (which always
    /// creates a user of its own). The ship gets a private copy of <see cref="actionsTemplate"/> so that restricting
    /// it to one pilot's devices doesn't affect any other ship.
    /// </summary>
    public sealed class ShipInput : MonoBehaviour, IShipControlSource
    {
        [SerializeField] private InputActionAsset actionsTemplate;
        [SerializeField] private string actionMap = "Player";

        private InputActionAsset actions;
        private InputUser user;
        private bool disconnected;
        private InputAction m_Move, m_Rotate, m_PrimaryFire, m_FlightAssistToggle;

        /// <summary>This ship's own copy of the actions. Until a pilot is assigned it listens to every device.</summary>
        public InputActionAsset Actions
        {
            get
            {
                if (actions == null)
                {
                    actions = Instantiate(actionsTemplate);
                    actions.name = actionsTemplate.name;
                }
                return actions;
            }
        }

        public InputUser User => user;

        public ShipControls Read()
        {
            if (disconnected)
                return ShipControls.None;

            if (m_Move == null)
            {
                m_Move = Actions["Move"];
                m_Rotate = Actions["Rotate"];
                m_PrimaryFire = Actions["PrimaryFire"];
                m_FlightAssistToggle = Actions["FlightAssistToggle"];
            }

            return new ShipControls
            {
                Move = m_Move.ReadValue<Vector2>(),
                Aim = m_Rotate.ReadValue<Vector2>(),
                PrimaryFire = m_PrimaryFire.IsPressed(),
                ToggleFlightAssist = m_FlightAssistToggle.WasPressedThisFrame()
            };
        }

        /// <summary>
        /// Hands this ship's actions to <paramref name="pilot"/>: the actions only see the pilot's paired devices,
        /// and follow that user when a device is lost or regained.
        /// </summary>
        public void AssignUser(InputUser pilot)
        {
            ReleaseUser();
            if (!pilot.valid)
                return;

            user = pilot;
            user.AssociateActionsWithUser(Actions);

            // A pilot can join with only part of a scheme (a keyboard without its mouse), so take the closest
            // scheme and pair whatever else it requires; otherwise those bindings (e.g. mouse fire) stay dead.
            var devices = user.pairedDevices.ToArray();
            var scheme = InputControlScheme.FindControlSchemeForDevices(devices, Actions.controlSchemes,
                allowUnsuccesfulMatch: true);
            if (scheme.HasValue)
                user.ActivateControlScheme(scheme.Value).AndPairRemainingDevices();
        }

        /// <summary>
        /// For ships no person flies (bots): the actions stop listening to any device and <see cref="Read"/> returns
        /// no controls, so the ship isn't flown by whoever touches a controller.
        /// </summary>
        public void Disconnect()
        {
            ReleaseUser();
            disconnected = true;
            if (actions != null)
                actions.Disable();
        }

        private void ReleaseUser()
        {
            // Only let go of the user if it still drives this ship; something else may have taken it since.
            if (user.valid && ReferenceEquals(user.actions, actions))
                user.AssociateActionsWithUser(null);

            user = default;
        }

        private void OnEnable()
        {
            if (disconnected)
                return;

            Actions.FindActionMap(actionMap, throwIfNotFound: true).Enable();
        }

        private void OnDisable()
        {
            if (actions != null)
                actions.Disable();
        }

        private void OnDestroy()
        {
            ReleaseUser();
            if (actions != null)
                Destroy(actions);
        }
    }
}
