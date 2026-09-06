
using CQC.Game.GameModes;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.Player
{
    public class PositionUI : MonoBehaviour, IRequiresUIFlagsSetup
    {
        [SerializeField] private GameObject[] uiElements;
        
        public void SetupForUIFlags(IGameModeDescription.UIFlags flags)
        {
            var enabled = flags.HasFlag(IGameModeDescription.UIFlags.PlayerPosUI);  
            this.enabled = enabled;

            foreach (var element in uiElements)
            {
                element.SetActive(enabled);
            }
        }
    }
}
