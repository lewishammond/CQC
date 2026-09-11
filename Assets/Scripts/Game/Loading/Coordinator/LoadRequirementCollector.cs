using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.Loading
{
    internal static class LoadRequirementCollector
    {
        public static List<IMustLoadBeforePlay> Collect()
        {
            var loaders = new List<IMustLoadBeforePlay>();
            var behaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
            foreach (var behaviour in behaviours)
            {
                if (behaviour is IMustLoadBeforePlay loader && behaviour.gameObject.scene.isLoaded)
                    loaders.Add(loader);
            }

            return loaders;
        }
    }
}
