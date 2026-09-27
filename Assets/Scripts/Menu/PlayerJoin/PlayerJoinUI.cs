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

        public event Action PlayerChanged;
        public event Action<bool> DeviceConnectionChanged;
        
        internal bool HasValidPlayer => Player != null && Player.InputUser.valid;
        public bool IsDeviceDisconnected => HasValidPlayer && Player.InputUser.lostDevices.Count > 0;

        private void OnEnable()
        {
            InputUser.onChange += OnInputUserChange;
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
                Debug.LogWarning("JoinUI PlayerInput has no valid InputUser to sync with its player.", this);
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
            var layouts = new List<SubJoinUI>();
            foreach (var marker in GetComponentsInChildren<SubJoinUI>(true))
            {
                var existingIndex = layouts.FindIndex(layout => layout.gameObject == marker.gameObject);
                if (existingIndex < 0)
                    layouts.Add(marker);
                else if (marker.PlayerCount > layouts[existingIndex].PlayerCount)
                    layouts[existingIndex] = marker;
            }

            var layoutCount = playerCount == 1 ? 1 : playerCount == 2 ? 2 : 4;
            var selectedLayout = layouts.Find(layout => layout.PlayerCount == layoutCount);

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

        private void RefreshControllerGlyphs()
        {
            foreach (var controllerGlyph in GetComponentsInChildren<PlayerJoinControllerGlyphImage>(true))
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
