using UnityEngine;

namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        private void CollectLoadRequirements()
        {
            m_Loaders.Clear();

            var behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
            foreach (var behaviour in behaviours)
            {
                if (behaviour is IMustLoadBeforePlay loader &&
                    behaviour.gameObject.scene.isLoaded)
                {
                    m_Loaders.Add(loader);
                }
            }
        }
    }
}
