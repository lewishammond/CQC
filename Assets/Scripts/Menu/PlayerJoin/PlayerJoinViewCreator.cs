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
        [SerializeField] private JoinMenuScreenTransition screenTransition;

        private bool m_PlayersChanged;

        private void OnEnable()
        {
            var playerDB = LivePlayerDatabase.GetOrCreate();
            playerDB.PlayerAdded += OnPlayerAdded;
            playerDB.PlayerRemoved += OnPlayerRemoved;
            if (playerDB.PlayerCount > 0)
                screenTransition?.BeginReveal();
            SetupForPlayers(playerDB);
        }

        private void OnDisable()
        {
            var playerDB = LivePlayerDatabase.GetOrCreate();
            playerDB.PlayerAdded -= OnPlayerAdded;
            playerDB.PlayerRemoved -= OnPlayerRemoved;
            m_PlayersChanged = false;
        }

        private void LateUpdate()
        {
            if (!m_PlayersChanged)
                return;

            m_PlayersChanged = false;
            var playerDB = LivePlayerDatabase.GetOrCreate();
            screenTransition?.BeginReveal();
            SetupForPlayers(playerDB);
        }

        private void OnPlayerAdded(IPlayer player)
        {
            m_PlayersChanged = true;
        }

        private void OnPlayerRemoved(IPlayer player)
        {
            m_PlayersChanged = true;
        }

        private void SetupForPlayers(IPlayerDatabase playerDatabase)
        {
            splitscreenController.SetupForPlayers(playerDatabase.Players);
            noPlayerScreen.SetActive(playerDatabase.PlayerCount == 0);
            startsPPVolume.SetActive(playerDatabase.PlayerCount == 0);
        }
    }
}
