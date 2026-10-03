using System.Collections.Generic;

namespace CQC.Game.GameModes
{
    public static class GameModeUtil
    {
        /// <summary>
        /// Fills <paramref name="results"/> with every game mode, modes available in this build first and
        /// unavailable ones last. Order within each group follows the database order.
        /// </summary>
        public static void GetAllSortedByAvailability(GameModeDatabase db, List<GameModeDescription> results)
        {
            results.Clear();
            if (db == null)
                return;

            foreach (var mode in db.GameModes)
            {
                if (mode != null && mode.IsAvailableInCurrentRelease)
                    results.Add(mode);
            }

            foreach (var mode in db.GameModes)
            {
                if (mode != null && !mode.IsAvailableInCurrentRelease)
                    results.Add(mode);
            }
        }
    }
}
