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
                splitscreenController.SetupForPlayers(0);
            }
            else
            {
                noPlayerScreen.SetActive(false);
                splitscreenController.SetupForPlayers(playerDB.PlayerCount);
            }
            
            playerDB.PlayerAdded += OnPlayerAdded;
        }

        private void OnPlayerAdded(IPlayer obj)
        {
            var playerDB = LivePlayerDatabase.GetOrCreate();
            noPlayerScreen.SetActive(false);
            splitscreenController.SetupForPlayers(playerDB.PlayerCount);
        }
    }
}
