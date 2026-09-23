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
        [SerializeField] private GameObject startsPPVolume;
        
        private void OnEnable()
        {
            var playerDB = LivePlayerDatabase.GetOrCreate();
            playerDB.PlayerAdded += OnPlayerAdded;
            playerDB.PlayerRemoved += OnPlayerRemoved;
            SetupForPlayers(playerDB);
        }

        private void OnDisable()
        {
            var playerDB = LivePlayerDatabase.GetOrCreate();
            playerDB.PlayerAdded -= OnPlayerAdded;
            playerDB.PlayerRemoved -= OnPlayerRemoved;
        }

        private void OnPlayerAdded(IPlayer player)
        {
            var playerDB = LivePlayerDatabase.GetOrCreate();
            SetupForPlayers(playerDB);
        }

        private void OnPlayerRemoved(IPlayer player)
        {
            splitscreenController.RemovePlayerAtIndex(player.PlayerID - 1);
            noPlayerScreen.SetActive(splitscreenController.PlayerCount == 0);
        }

        private void SetupForPlayers(IPlayerDatabase playerDatabase)
        {
            splitscreenController.SetupForPlayers(playerDatabase.Players);
            noPlayerScreen.SetActive(playerDatabase.PlayerCount == 0);
            startsPPVolume.SetActive(playerDatabase.PlayerCount == 0);
        }
    }
}
