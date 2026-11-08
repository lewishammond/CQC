using CQC.Game.Utils.SteamBranch;
using TMPro;
using UnityEngine;

namespace Game.Utils.GameVersion
{
    public class VersionTMP : MonoBehaviour
    {
        [SerializeField] private TMP_Text display;
        
        private void OnEnable()
        {
            SetCurrentVersion();
        }

        private void SetCurrentVersion()
        {
            display.text = string.IsNullOrWhiteSpace(SteamBranch.Current) ? $"{Application.version}" : $"{Application.version} - {SteamBranch.Current}";
        }
    }
}