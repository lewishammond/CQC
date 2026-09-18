using System;
using CQC.Game.Splitscreen;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlayerJoinViewCreator : MonoBehaviour
    {
        [SerializeField] private SplitscreenController splitscreenController;
        [SerializeField] private GameObject noPlayerScreen;
        
        
        private void OnEnable()
        {
            var playerDB = LivePlayerDatabase.GetOrCreate();
            if (playerDB.PlayerCount == 0)
            {
                noPlayerScreen.SetActive(true);
                splitscreenController.SetupForPlayers(1);
            }
        }
    }
}