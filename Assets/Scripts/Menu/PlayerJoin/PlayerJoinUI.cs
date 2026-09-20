using System;
using CQC.Game.Splitscreen;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlayerJoinUI : SplitscreenPlayerUI, IPlayerJoinUISetup
    {
        [SerializeField] private ShapesCircleCutout cutout;
        
        internal bool HasValidPlayer => Player != null;

        public void Setup(SplitscreenCamera camera, IPlayer player)
        {
            var cutoutCam = cutout as ISetCamera;
            cutoutCam?.SetCamera(camera.WorldCamera);
            
            SetPlayer(player);
        }
    }
}
