using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Dev-only: drives every <see cref="Engine"/> in the scene to a fixed throttle so a test
    /// scene shows the full flame without a ship controller wiring up input. Not for gameplay use.
    /// </summary>
    public class EngineFlameTestDriver : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float throttle = 1f;
        [SerializeField] private bool findEnginesInChildrenOnly;

        private Engine[] m_Engines;

        private void OnEnable()
        {
            m_Engines = findEnginesInChildrenOnly
                ? GetComponentsInChildren<Engine>(true)
                : FindObjectsByType<Engine>(FindObjectsSortMode.None);
        }

        private void Update()
        {
            if (m_Engines == null)
                return;

            foreach (var engine in m_Engines)
            {
                if (engine != null)
                    engine.SetThrottle(throttle);
            }
        }
    }
}
