using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Maps;

namespace CQC.Game.Menu.MapSelect
{
    public static class RandomMapPicker
    {
        /// <summary>
        /// Picks a map uniformly, then one of its allowed variants. Maps with no variants, and maps locked in this
        /// build (Demo or Full Game), are skipped. Returns null when nothing can be picked.
        /// </summary>
        public static MapVariant Pick(IReadOnlyList<MapChoice> choices, Random random)
            => Pick(choices, random, IsUnlocked);

        /// <param name="isAvailable">Whether a map can be picked; the other overload uses the current release.</param>
        public static MapVariant Pick(IReadOnlyList<MapChoice> choices, Random random, Func<Map, bool> isAvailable)
        {
            if (choices == null || random == null)
                return null;
            int playable = CountPickable(choices, isAvailable);
            if (playable == 0)
                return null;
            int pick = random.Next(playable);
            for (int i = 0; i < choices.Count; i++) {
                var choice = choices[i];
                if (!IsPickable(choice, isAvailable))
                    continue;
                if (pick-- == 0)
                    return choice.Variants[random.Next(choice.Variants.Count)];
            }
            return null;
        }

        /// <summary>How many of the choices Random can land on in this build.</summary>
        public static int CountPickable(IReadOnlyList<MapChoice> choices) => CountPickable(choices, IsUnlocked);

        /// <param name="isAvailable">Whether a map can be picked; the other overload uses the current release.</param>
        public static int CountPickable(IReadOnlyList<MapChoice> choices, Func<Map, bool> isAvailable)
        {
            int count = 0;
            if (choices == null)
                return count;
            for (int i = 0; i < choices.Count; i++) {
                if (IsPickable(choices[i], isAvailable))
                    count++;
            }
            return count;
        }

        private static bool IsPickable(MapChoice choice, Func<Map, bool> isAvailable)
            => choice != null && choice.Variants.Count > 0 && (isAvailable == null || isAvailable(choice.Map));

        private static bool IsUnlocked(Map map) => map != null && map.IsAvailableInCurrentRelease;
    }
}
