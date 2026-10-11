using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.GameModes
{
    /// <summary>
    /// Every game mode in the game. Modes not available in the current release are still listed so menus can
    /// show them locked ("Not available in Demo"); Demo builds strip their maps and their entry in the GameModeImplementationRegistry.
    /// </summary>
    [CreateAssetMenu(fileName = "GameModeDB", menuName = "CQC/Game Mode/Game Mode DB", order = 1999)]
    public class GameModeDatabase : ScriptableObject
    {
        [SerializeField] private List<GameModeDescription> gameModes = new();

        /// <summary>All modes, including locked ones. Check <see cref="GameModeDescription.IsAvailableInCurrentRelease"/>.</summary>
        public IReadOnlyList<GameModeDescription> GameModes => gameModes;

        /// <summary>Fills <paramref name="results"/> with only the modes playable in this build.</summary>
        public void GetAvailable(List<GameModeDescription> results)
        {
            results.Clear();
            foreach (var mode in gameModes)
            {
                if (mode != null && mode.IsAvailableInCurrentRelease)
                    results.Add(mode);
            }
        }

        private void OnValidate()
        {
            var seen = new HashSet<GameModeDescription>();
            gameModes.RemoveAll(mode => mode == null || !seen.Add(mode));
        }
    }
}
