using System;
using System.Collections.Generic;
using CQC.Game.Splitscreen;
using Game.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlayerJoinUI : SplitscreenPlayerUI, IPlayerJoinUISetup
    {
        [SerializeField] private ShapesCircleCutout cutout;
        [SerializeField] private PlayerInput playerInput;

        private readonly List<InputDevice> unpairScratch = new();
        private List<SubJoinUI> layoutCache;
        private List<PlayerJoinControllerGlyphImage> controllerGlyphCache;

        public event Action PlayerChanged;
        public event Action<bool> DeviceConnectionChanged;
        
        internal bool HasValidPlayer => Player != null && Player.InputUser.valid;
        public bool IsDeviceDisconnected => HasValidPlayer && Player.InputUser.lostDevices.Count > 0;

        private void OnEnable()
        {
            InputUser.onChange += OnInputUserChange;
            // PlayerInput may not have acquired its InputUser yet, so the owner re-syncs through
            // SyncInputUser once the whole view is active.
            AssignInputUser();
        }

        /// <summary>
        /// Re-pairs this view's PlayerInput with its player's devices. A pooled view is re-enabled for a
        /// different player, and its own OnEnable can run before PlayerInput has a valid InputUser, so the
        /// owner calls this once the whole view is active.
        /// </summary>
        internal void SyncInputUser()
        {
            AssignInputUser();
        }

        /// <summary>
        /// Keeps this UI's PlayerInput paired to the devices of the player that owns it. The view's PlayerInput
        /// is created already paired to those devices (see PersistentJoinUiManager.CreateView), so this only
        /// needs to re-sync when the player's own devices change later (e.g. a lost device is regained).
        /// </summary>
        private void AssignInputUser()
        {
            if (playerInput == null && !TryGetComponent(out playerInput))
                return;

            if (!HasValidPlayer || !playerInput.isActiveAndEnabled)
                return;

            if (!playerInput.user.valid)
            {
                // Without a user, PlayerInput never restricts its actions to anyone's devices, so every view would
                // react to every player's controller. Each view has its own actions asset (see
                // PersistentJoinUiManager.CreateView), so restrict that asset to this player's devices directly.
                var paired = Player.InputUser.pairedDevices;
                if (playerInput.actions != null && paired.Count > 0)
                    playerInput.actions.devices = paired.ToArray();
                return;
            }

            var user = playerInput.user;
            var playerDevices = Player.InputUser.pairedDevices;

            // Auto-switching would pair devices from other players with this user.

            unpairScratch.Clear();
            foreach (var device in user.pairedDevices)
            {
                if (!ContainsDevice(playerDevices, device))
                    unpairScratch.Add(device);
            }

            foreach (var device in unpairScratch)                                             
                user.UnpairDevice(device);

            foreach (var device in playerDevices)
            {
                if (!ContainsDevice(user.pairedDevices, device))
                    InputUser.PerformPairingWithDevice(device, user);
            }

            var devices = playerDevices.ToArray();
            var scheme = InputControlScheme.FindControlSchemeForDevices(devices, playerInput.actions.controlSchemes);
            if (scheme.HasValue && playerInput.currentControlScheme != scheme.Value.name)
                playerInput.SwitchCurrentControlScheme(scheme.Value.name, devices);
        }

        private void OnDisable()
        {
            InputUser.onChange -= OnInputUserChange;
        }

        private static bool ContainsDevice(ReadOnlyArray<InputDevice> devices, InputDevice device)
        {
            foreach (var candidate in devices)
            {
                if (candidate == device)
                    return true;
            }

            return false;
        }

        public void Setup(SplitscreenCamera camera, IPlayer player)
        {
            var cutoutCam = cutout as ISetCamera;
            cutoutCam?.SetCamera(camera.WorldCamera);
            
            SetPlayer(player);
        }

        public void ConfigureJoinUi(SplitscreenCamera camera, IPlayer player, int playerCount,
            float hudScale, SplitScreenPlayerUiManager.HudPadding padding)
        {
            var layouts = GetLayouts();
            var layoutCount = playerCount == 1 ? 1 : playerCount == 2 ? 2 : 4;

            SubJoinUI selectedLayout = null;
            foreach (var layout in layouts)
            {
                if (layout.PlayerCount == layoutCount)
                {
                    selectedLayout = layout;
                    break;
                }
            }

            if (selectedLayout == null)
            {
                Debug.LogWarning("Join UI needs a child layout with a SubJoinUI component.", this);
                return;
            }

            foreach (var layout in layouts)
            {
                layout.Configure(camera.WorldCamera, hudScale, padding);
                layout.gameObject.SetActive(layout == selectedLayout);
            }

            if (!ReferenceEquals(Player, player))
                SetPlayer(player);

            RefreshControllerGlyphs();
        }

        /// <summary>
        /// The layout markers never change after the view is built, so they are cached: configuring
        /// every view again on each join would otherwise allocate a component array per view per join.
        /// </summary>
        private List<SubJoinUI> GetLayouts()
        {
            if (layoutCache != null)
                return layoutCache;

            layoutCache = new List<SubJoinUI>();
            foreach (var marker in GetComponentsInChildren<SubJoinUI>(true))
            {
                var existingIndex = layoutCache.FindIndex(layout => layout.gameObject == marker.gameObject);
                if (existingIndex < 0)
                    layoutCache.Add(marker);
                else if (marker.PlayerCount > layoutCache[existingIndex].PlayerCount)
                    layoutCache[existingIndex] = marker;
            }

            return layoutCache;
        }

        private void RefreshControllerGlyphs()
        {
            controllerGlyphCache ??= new List<PlayerJoinControllerGlyphImage>(
                GetComponentsInChildren<PlayerJoinControllerGlyphImage>(true));

            foreach (var controllerGlyph in controllerGlyphCache)
                controllerGlyph.Refresh();
        }

        protected override void OnPlayerSet(IPlayer player)
        {
            AssignInputUser();
            PlayerChanged?.Invoke();
            DeviceConnectionChanged?.Invoke(IsDeviceDisconnected);
        }

        private void OnInputUserChange(InputUser user, InputUserChange change, InputDevice device)
        {
            if ((change == InputUserChange.DeviceLost || change == InputUserChange.DeviceRegained) &&
                HasValidPlayer && Player.InputUser.id == user.id)
            {
                if (change == InputUserChange.DeviceRegained)
                    AssignInputUser();
                DeviceConnectionChanged?.Invoke(IsDeviceDisconnected);
            }
        }
    }
}
