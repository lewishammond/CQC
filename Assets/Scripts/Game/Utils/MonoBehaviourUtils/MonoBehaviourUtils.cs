using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CQC.Game.Utils
{
    public static class MonoBehaviourUtils
    {
        public static IList<T> FindMonoBehavioursInSceneThatImplements<T>(Action<T> onMatchFound = null) where T : class
        {
            var behaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);

            List<T> matches = new List<T>();
            foreach (var behaviour in behaviours)
            {
                if (behaviour is T match)
                {
                    matches.Add(match);
                    onMatchFound?.Invoke(match);
                }
            }

            return matches;
        }
    }
}
