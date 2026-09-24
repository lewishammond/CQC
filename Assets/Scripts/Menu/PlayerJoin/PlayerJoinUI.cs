using System;
using System.Collections.Generic;
using CQC.Game.Splitscreen;
using Game.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlayerJoinUI : SplitscreenPlayerUI, IPlayerJoinUISetup
    {
        [SerializeField] private ShapesCircleCutout cutout;

        public event Action PlayerChanged;
        public event Action<bool> DeviceConnectionChanged;
        
        internal bool HasValidPlayer => Player != null && Player.InputUser.valid;
        public bool IsDeviceDisconnected => HasValidPlayer && Player.InputUser.lostDevices.Count > 0;

        private void OnEnable()
        {
            InputUser.onChange += OnInputUserChange;
        }

        private void OnDisable()
        {
            InputUser.onChange -= OnInputUserChange;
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
            PlayerChanged?.Invoke();
            DeviceConnectionChanged?.Invoke(IsDeviceDisconnected);
        }

        private void OnInputUserChange(InputUser user, InputUserChange change, InputDevice device)
        {
            if ((change == InputUserChange.DeviceLost || change == InputUserChange.DeviceRegained) &&
                HasValidPlayer && Player.InputUser.id == user.id)
                DeviceConnectionChanged?.Invoke(IsDeviceDisconnected);
        }
    }
}
