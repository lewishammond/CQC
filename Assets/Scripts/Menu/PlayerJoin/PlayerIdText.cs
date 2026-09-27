using Game.Player;
using TMPro;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlayerIdText : MonoBehaviour
    {
        [SerializeField] private string beforeLetter = "P";
        [SerializeField] private TMP_Text idText;

        private PlayerJoinUI m_PlayerJoinUI;
        private IPlayer m_SubscribedPlayer;

        private void OnEnable()
        {
            m_PlayerJoinUI = GetComponentInParent<PlayerJoinUI>();
            m_PlayerJoinUI.PlayerChanged += OnPlayerChanged;
            OnPlayerChanged();
        }

        private void OnPlayerChanged()
        {
            if (m_SubscribedPlayer != null)
                m_SubscribedPlayer.PlayerInfoUpdated -= UpdateText;

            m_SubscribedPlayer = m_PlayerJoinUI?.Player;
            if (m_SubscribedPlayer != null)
                m_SubscribedPlayer.PlayerInfoUpdated += UpdateText;

            UpdateText();
        }

        private void UpdateText()
        {
            if (idText == null)
                return;

            idText.text = m_SubscribedPlayer != null
                ? $"{beforeLetter}{m_SubscribedPlayer.PlayerID.ToString()}"
                : $"{beforeLetter}?";
        }

        private void OnDisable()
        {
            if (m_PlayerJoinUI != null)
                m_PlayerJoinUI.PlayerChanged -= OnPlayerChanged;

            if (m_SubscribedPlayer != null)
                m_SubscribedPlayer.PlayerInfoUpdated -= UpdateText;
        }
    }
}
