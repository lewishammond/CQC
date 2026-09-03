using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UI.Extensions;

namespace CQC.Game.Splitscreen.Game.Splitscreen
{
    public class SplitscreenDivider : MonoBehaviour
    {
        [SerializeField] private UIGridRenderer gridRenderer;

        internal void SetupScreenDividers(int playerCount, SplitScreenMode splitMode)
        {
            if (playerCount > 8)
                throw new InvalidOperationException("Cannot split more than 8 players");
            
            switch (playerCount)
            {
                case <= 1:
                    gridRenderer.enabled = false;
                    return;
                case 2 when splitMode == SplitScreenMode.LeftRight:
                    gridRenderer.enabled = true;
                    gridRenderer.GridRows = 1;
                    gridRenderer.GridColumns = 2;
                    break;
                case 2 when splitMode == SplitScreenMode.TopBottom:
                    gridRenderer.enabled = true;
                    gridRenderer.GridRows = 2;
                    gridRenderer.GridColumns = 1;
                    break;
                default:
                    gridRenderer.enabled = true;
                    gridRenderer.GridRows = 2;
                    gridRenderer.GridColumns = Mathf.CeilToInt(playerCount / 2f);
                    break;
            }
        }
        
    }
}