using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Maps;

namespace CQC.Game.Menu.MapSelect
{
    public static class RandomMapPicker
    {
        /// <summary>
        /// Picks a map uniformly, then one of its allowed variants. Maps with no variants are skipped.
        /// Returns null when nothing can be picked.
        /// </summary>
        public static MapVariant Pick(IReadOnlyList<MapChoice> choices, System.Random random)
        {
            if (choices == null || random == null)
                return null;
            int playable = 0;
            for (int i = 0; i < choices.Count; i++) {
                if (choices[i] != null && choices[i].Variants.Count > 0)
                    playable++;
            }
            if (playable == 0)
                return null;
            int pick = random.Next(playable);
            for (int i = 0; i < choices.Count; i++) {
                var choice = choices[i];
                if (choice == null || choice.Variants.Count == 0)
                    continue;
                if (pick-- == 0)
                    return choice.Variants[random.Next(choice.Variants.Count)];
            }
            return null;
        }
    }
}
