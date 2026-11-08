using System.Collections.Generic;
using CQC.Settings;
using Unity.Scripting.LifecycleManagement;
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
    [AutoStaticsCleanup]
    public sealed partial class ShipInput : MonoBehaviour, IShipControlSource
    {
        // Action assets currently driven by a pilot flying a live ship.
        private static readonly HashSet<InputActionAsset> s_PilotActions = new();

        /// <summary>True when <paramref name="user"/> is flying a ship right now (as opposed to sitting in a menu).</summary>
        public static bool IsPiloting(InputUser user) =>
            user.valid && user.actions is InputActionAsset asset && s_PilotActions.Contains(asset);

        [SerializeField] private InputActionAsset actionsTemplate;
        [SerializeField] private string actionMap = "Player";

        private InputActionAsset actions;
        private InputUser user;
        private bool disconnected;
        private InputAction m_Move, m_Rotate, m_PrimaryFire, m_FlightAssistToggle;

        // Controls tab: the profile for this pilot's pad (its override, else the default controls).
        private string m_PadKey;
        private PlayerControlSettings m_Controls = new();
        private bool m_FireLatched;
        private Gamepad m_RumblePad;
        private float m_RumbleUntil;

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

            // A pilot whose only device was lost has no paired devices, and an empty device list makes the actions
            // listen to every device, so an unassigned pad would fly this ship. Read nothing until it comes back.
            if (user.valid && user.pairedDevices.Count == 0)
                return ShipControls.None;

            if (m_Move == null)
            {
                m_Move = Actions["Move"];
                m_Rotate = Actions["Rotate"];
                m_PrimaryFire = Actions["PrimaryFire"];
                m_FlightAssistToggle = Actions["FlightAssistToggle"];
            }

            // Toggle fire: each press flips firing on or off instead of holding.
            bool fire;
            if (m_Controls.ToggleFire) {
                if (m_PrimaryFire.WasPressedThisFrame())
                    m_FireLatched = !m_FireLatched;
                fire = m_FireLatched;
            } else {
                fire = m_PrimaryFire.IsPressed();
            }

            return new ShipControls
            {
                Move = ControlPads.ApplyDeadZone(m_Move.ReadValue<Vector2>(), m_Controls.MoveDeadZone),
                Aim = ControlPads.ApplyDeadZone(m_Rotate.ReadValue<Vector2>(), m_Controls.AimDeadZone),
                PrimaryFire = fire,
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
            s_PilotActions.Add(Actions);

            // A pilot can join with only part of a scheme (a keyboard without its mouse), so take the closest
            // scheme and pair whatever else it requires; otherwise those bindings (e.g. mouse fire) stay dead.
            var devices = user.pairedDevices.ToArray();
            var scheme = InputControlScheme.FindControlSchemeForDevices(devices, Actions.controlSchemes,
                allowUnsuccesfulMatch: true);
            if (scheme.HasValue)
                user.ActivateControlScheme(scheme.Value).AndPairRemainingDevices();

            var primary = ControlPads.Primary(devices);
            m_PadKey = primary != null ? ControlPads.KeyFor(primary) : null;
            m_RumblePad = primary as Gamepad;
            m_FireLatched = false;
            ApplyControls();
        }

        /// <summary>
        /// Rumbles this pilot's pad for <paramref name="seconds"/>, scaled by their Rumble setting. Call it from the
        /// system that owns the moment (hits, deaths); nothing calls it yet.
        /// </summary>
        public void Rumble(float low, float high, float seconds)
        {
            float scale = Mathf.Clamp01(m_Controls.Rumble);
            if (m_RumblePad == null || scale <= 0f || disconnected)
                return;
            m_RumblePad.SetMotorSpeeds(Mathf.Clamp01(low * scale), Mathf.Clamp01(high * scale));
            m_RumbleUntil = Mathf.Max(m_RumbleUntil, Time.unscaledTime + seconds);
        }

        private void Update()
        {
            if (m_RumbleUntil > 0f && Time.unscaledTime >= m_RumbleUntil)
                StopRumble();
        }

        private void StopRumble()
        {
            m_RumbleUntil = 0f;
            if (m_RumblePad != null && m_RumblePad.added)
                m_RumblePad.SetMotorSpeeds(0f, 0f);
        }

        private void ApplyControls()
        {
            m_Controls = ControlProfiles.Resolve(m_PadKey);
            ControlPads.ApplyBindings(Actions, m_Controls);
            if (!m_Controls.ToggleFire)
                m_FireLatched = false;
        }

        /// <summary>
        /// For ships no person flies (bots): the actions stop listening to any device and <see cref="Read"/> returns
        /// no controls, so the ship isn't flown by whoever touches a controller.
        /// </summary>
        public void Disconnect()
        {
            ReleaseUser();
            disconnected = true;
            m_FireLatched = false;
            if (actions != null)
                actions.Disable();
        }

        private void ReleaseUser()
        {
            if (actions != null)
                s_PilotActions.Remove(actions);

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
            m_FireLatched = false;
            ControlProfiles.Changed += ApplyControls;
            _ = ControlProfiles.LoadAsync();
        }

        private void OnDisable()
        {
            ControlProfiles.Changed -= ApplyControls;
            m_FireLatched = false;
            StopRumble();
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
