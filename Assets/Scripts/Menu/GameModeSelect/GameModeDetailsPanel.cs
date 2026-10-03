using CQC.Game.GameModes;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.GameModeSelect
{
    /// <summary>Shows the highlighted game mode: banner animation, name, objective, info cells and description.</summary>
    [AddComponentMenu("CQC/Menu/Game Mode Details Panel")]
    public sealed class GameModeDetailsPanel : MonoBehaviour
    {
        [Header("Header")]
        [SerializeField] private SpriteFlipbook banner;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text description;

        [Header("Info")]
        [SerializeField] private TMP_Text winCondition;
        [SerializeField] private TMP_Text players;
        [SerializeField] private TMP_Text format;
        [SerializeField, Tooltip("Label/value pairs filled from GameModeDescription.Details, in order.")]
        private TMP_Text[] detailLabels = new TMP_Text[0];
        [SerializeField] private TMP_Text[] detailValues = new TMP_Text[0];

        [Header("Preview")]
        [SerializeField, Tooltip("Shown on enable, before anything is highlighted.")]
        private GameModeDescription initialMode;

        private GameModeDescription m_Shown;

        private void OnEnable()
        {
            if (initialMode != null)
                Show(initialMode);
        }

        public void Show(GameModeDescription mode)
        {
            if (mode == null || mode == m_Shown)
                return;
            m_Shown = mode;

            if (banner != null)
                banner.SetAnimation(mode.Animation);
            if (icon != null) {
                icon.sprite = mode.Icon;
                icon.enabled = mode.Icon != null;
            }
            Set(title, mode.Name);
            Set(description, mode.Description);
            Set(winCondition, mode.WinCondition);
            Set(players, mode.MinPlayers == mode.MaxPlayers ? mode.MinPlayers.ToString() : $"{mode.MinPlayers}-{mode.MaxPlayers}");
            Set(format, FormatOf(mode));

            var details = mode.Details;
            for (int i = 0; i < detailValues.Length; i++) {
                bool has = i < details.Count;
                Set(i < detailLabels.Length ? detailLabels[i] : null, has ? details[i].label : string.Empty);
                Set(detailValues[i], has ? details[i].value : "-");
            }
        }

        private static string FormatOf(GameModeDescription mode)
        {
            if ((mode.ModeFlags & IGameModeDescription.GameModeFlags.TeamBased) != 0)
                return "Teams";
            return mode.MaxPlayers == 1 ? "Solo" : "Free For All";
        }

        private static void Set(TMP_Text text, string value)
        {
            if (text != null)
                text.text = value;
        }
    }
}
