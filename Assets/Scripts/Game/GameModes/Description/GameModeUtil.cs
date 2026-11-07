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

        /// <summary>
        /// The modes mode select lists: <see cref="GetAllSortedByAvailability"/> minus every mode that is another listed
        /// mode's <see cref="GameModeDescription.TeamVariant"/> (those are reached through the Solo / Teams switch).
        /// </summary>
        public static void GetListedModes(GameModeDatabase db, List<GameModeDescription> results)
        {
            GetAllSortedByAvailability(db, results);
            for (int i = results.Count - 1; i >= 0; i--)
            {
                if (IsSomeonesTeamVariant(results[i], results))
                    results.RemoveAt(i);
            }
        }

        private static bool IsSomeonesTeamVariant(GameModeDescription mode, List<GameModeDescription> modes)
        {
            foreach (var other in modes)
            {
                if (mode.IsTeamVariantOf(other))
                    return true;
            }
            return false;
        }
    }
}
