#if CQC_DEBUG_ALLOW_SPLITCAM_DEBUG && EXT_DEBUG_ENABLE

using extDebug.Menu;
using extDebug.Notifications;
using UnityEngine;

using Game.Player;

namespace CQC.Game.Splitscreen
{
    public partial class SplitscreenController
    {
        private static readonly Color[] s_PlayerColors =
        {
            new(0.90f, 0.10f, 0.10f), // Red
            new(1.00f, 0.50f, 0.00f), // Orange
            new(0.95f, 0.90f, 0.10f), // Yellow
            new(0.10f, 0.75f, 0.20f), // Green
            new(0.00f, 0.75f, 0.80f), // Cyan
            new(0.10f, 0.30f, 0.95f), // Blue
            new(0.45f, 0.15f, 0.85f), // Purple
            new(0.90f, 0.15f, 0.65f), // Magenta
        };

        private bool m_ShowPlayerColors;

        partial void RegisterSplitScreenDebugMenu()
        {
            DM.Add("Split Screen/Show Player Colours", () => m_ShowPlayerColors, SetShowPlayerColors);
        }

        partial void ApplySplitScreenDebugCameraAppearance(SplitscreenCamera camera, int playerIndex)
        {
            if (m_ShowPlayerColors)
                camera.SetDebugColor(s_PlayerColors[playerIndex]);
            else
                camera.UseSkybox();
        }

        partial void DebugSplitScreenViewsConfigured(int playerCount)
        {
            DN.Notify($"Split-screen: configuring {playerCount} player view(s).", 3f);
        }

        partial void DebugSplitScreenCameraAssociating(SplitscreenCamera camera, IPlayer player)
        {
            DN.Notify($"Split-screen: associating camera '{camera.name}' with player {player.PlayerID}.", 3f);
        }

        partial void DebugSplitScreenCameraFound(SplitscreenCamera camera, IPlayer player)
        {
            DN.Notify($"Split-screen: found camera '{camera.name}' for player {player.PlayerID}.", 3f);
        }

        partial void DebugSplitScreenCameraMissing(IPlayer player)
        {
            DN.Notify($"Split-screen: no camera found for player {player?.PlayerID}.", 3f);
        }

        private void SetShowPlayerColors(bool showPlayerColors)
        {
            m_ShowPlayerColors = showPlayerColors;

            if (cams == null)
                return;

            for (int i = 0; i < cams.Length; i++)
            {
                if (cams[i] != null)
                    ApplySplitScreenDebugCameraAppearance(cams[i], i);
            }
        }
    }
}

#endif
