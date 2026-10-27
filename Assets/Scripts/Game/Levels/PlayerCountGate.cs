using UnityEngine;

namespace CQC.Game.Levels
{
    /// <summary>
    /// Keeps this object (spawners, props, markers under it) only in matches with enough combatants, so one layout
    /// can serve 2 to 8 ships. <see cref="LevelRoot"/> applies it when the level loads.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("CQC/Level/Player Count Gate")]
    public class PlayerCountGate : MonoBehaviour
    {
        [SerializeField, Range(1, 8), Tooltip("Active only when the match has at least this many ships.")]
        private int minimumPlayers = 5;

        public int MinimumPlayers
        {
            get => minimumPlayers;
            set => minimumPlayers = Mathf.Clamp(value, 1, 8);
        }

        public bool IsActiveFor(int playerCount) => playerCount >= minimumPlayers;

        public void Apply(int playerCount) => gameObject.SetActive(IsActiveFor(playerCount));
    }
}
