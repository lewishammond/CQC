using System;
using CQC.Game.Splitscreen;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlayerJoinUI : SplitscreenPlayerUI
    {
        internal bool HasValidPlayer => Player != null;
    }
}