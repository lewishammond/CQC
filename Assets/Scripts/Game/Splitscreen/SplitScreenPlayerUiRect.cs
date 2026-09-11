using System;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Splitscreen
{
    [DisallowMultipleComponent]
    public sealed class SplitScreenPlayerUiRect : MonoBehaviour
    {
        public IPlayer Player { get; private set; }

        public void SetPlayer(IPlayer player)
        {
            Player = player ?? throw new ArgumentNullException(nameof(player));
            Debug.Log($"Assigned split-screen UI rect '{name}' to player {Player.PlayerID}.", this);
        }
    }
}
