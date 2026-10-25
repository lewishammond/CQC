using CQC.Game.UI.GameModeHud;

namespace CQC.Game.UI.Player
{
    /// <summary>
    /// The death screen in each player's split-screen HUD. Lives on DeathScreenPlayerHud.prefab, which the mode spawns
    /// per player. <see cref="PlayerDeathScreenBase"/> works out when to call these; build the visuals here.
    /// </summary>
    public class PlayerDeathScreen : PlayerDeathScreenBase
    {
        protected override void OnShowDeathScreen(in DeathScreenInfo info)
        {
            // Show the death screen. info.WillRespawn is false when this player is out for the rest of the match.
        }

        protected override void OnCountdownSecond(int secondsLeft)
        {
            // Update the countdown (3, 2, 1). RemainingSeconds gives the exact time for smooth bars.
        }

        protected override void OnHideDeathScreen()
        {
            // Hide the death screen: the player is back in play.
        }
    }
}
