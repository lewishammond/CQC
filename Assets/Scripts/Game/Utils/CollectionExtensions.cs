using System;
using System.Collections.Generic;

namespace CQC.Game.Utils
{
    public static class CollectionExtensions
    {
        /// <summary>
        /// Randomises the order of the items in the list in place.
        /// </summary>
        public static void Shuffle<T>(this IList<T> list, Random random = null)
        {
            if (list == null)
            {
                throw new ArgumentNullException(nameof(list));
            }

            random ??= new Random();

            for (int i = list.Count - 1; i > 0; i--)
            {
                int swapIndex = random.Next(i + 1);
                (list[i], list[swapIndex]) = (list[swapIndex], list[i]);
            }
        }
    }
}
