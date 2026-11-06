using CQC.Game.Simulation.Analysis;
using UnityEngine;

namespace CQC.Game.Simulation
{
    /// <summary>Tunable limits for the simulation's red flags and healthy bands (dev-only, CQC_SIM_HARNESS).</summary>
    [CreateAssetMenu(fileName = "SimThresholds", menuName = "CQC/Simulation/Sim Thresholds")]
    public sealed class SimThresholds : ScriptableObject
    {
        [SerializeField] private SimThresholdValues values = new();

        public SimThresholdValues Values => values;
    }
}
