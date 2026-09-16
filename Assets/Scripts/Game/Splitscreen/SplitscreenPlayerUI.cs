using System;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Splitscreen
{
    [DisallowMultipleComponent]
    public abstract class SplitscreenPlayerUI : MonoBehaviour
    {
        public IPlayer Player { get; private set; }
        
        public virtual void SetPlayer(IPlayer player)
        {
            Player = player ?? throw new ArgumentNullException(nameof(player));
            Debug.Log($"Assigned split-screen UI rect '{name}' to player {Player.PlayerID}.", this);
            OnPlayerSet(player);
        }

        protected virtual void OnPlayerSet(IPlayer player) { }
    }
}
