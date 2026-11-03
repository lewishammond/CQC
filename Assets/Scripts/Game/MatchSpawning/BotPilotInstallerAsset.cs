using UnityEngine;

namespace CQC.Game.MatchSpawning
{
    /// <summary>
    /// An <see cref="IBotPilotInstaller"/> that lives as an asset, so a game mode can point at one without its assembly
    /// referencing the AI. The AI's concrete installer derives from this.
    /// </summary>
    public abstract class BotPilotInstallerAsset : ScriptableObject, IBotPilotInstaller
    {
        public abstract void Install(GameObject ship, BotRequest bot);
    }
}
