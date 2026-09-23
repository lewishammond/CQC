using System;
using CQC.Game.Splitscreen;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlayerJoinUI : SplitscreenPlayerUI, IPlayerJoinUISetup
    {
        [SerializeField] private ShapesCircleCutout cutout;

        public event Action PlayerChanged;
        
        internal bool HasValidPlayer => Player != null && Player.InputUser.valid;

        public void Setup(SplitscreenCamera camera, IPlayer player)
        {
            var cutoutCam = cutout as ISetCamera;
            cutoutCam?.SetCamera(camera.WorldCamera);
            
            SetPlayer(player);
        }

        public void ConfigureJoinUi(SplitscreenCamera camera, IPlayer player, int playerCount,
            float hudScale, SplitScreenPlayerUiManager.HudPadding padding)
        {
            var layouts = GetComponentsInChildren<SubJoinUI>(true);
            SubJoinUI selectedLayout = null;

            foreach (var layout in layouts)
            {
                if (selectedLayout == null ||
                    (layout.PlayerCount >= playerCount &&
                     (selectedLayout.PlayerCount < playerCount || layout.PlayerCount < selectedLayout.PlayerCount)) ||
                    (selectedLayout.PlayerCount < playerCount && layout.PlayerCount > selectedLayout.PlayerCount))
                    selectedLayout = layout;
            }

            if (selectedLayout == null)
            {
                Debug.LogWarning("Join UI needs a child layout with a SubJoinUI component.", this);
                return;
            }

            foreach (var layout in layouts)
                layout.gameObject.SetActive(layout == selectedLayout);

            selectedLayout.Configure(camera.WorldCamera, hudScale, padding);

            if (!ReferenceEquals(Player, player))
                SetPlayer(player);
        }

        protected override void OnPlayerSet(IPlayer player)
        {
            PlayerChanged?.Invoke();
        }
    }
}
