using System;
using CQC.Game.Menu.PlayerJoin;
using Game.Player;
using TMPro;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin.NameSelection
{
    public class NameUpdater : MonoBehaviour
    {
        private const string k_NamePreText = "Callsign";
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private NameSelectionFlow nameSelection;

        private PlayerJoinUI m_PlayerJoinUI; 

        private void OnEnable()
        {
            m_PlayerJoinUI = GetComponentInParent<PlayerJoinUI>();
            nameSelection.onConfirmed.AddListener(OnNameUpdated);

            m_PlayerJoinUI.PlayerChanged += OnPlayerChanged;
            OnPlayerChanged();
        }

        private void OnPlayerChanged()
        {
            UpdateNameText(m_PlayerJoinUI?.Player != null ? m_PlayerJoinUI.Player.PilotName : "???");
        }

        private void OnDisable()
        {
            nameSelection.onConfirmed.RemoveListener(OnNameUpdated);
        }

        private void OnNameUpdated(string pilotName)
        {
            if (m_PlayerJoinUI?.Player != null)
                m_PlayerJoinUI.Player.PilotName = pilotName;

            UpdateNameText(pilotName);
        }

        private void UpdateNameText(string name)
        {
            if (nameText != null)
                nameText.text = $"{k_NamePreText} <b>{name}</b>";
        }
    }
}