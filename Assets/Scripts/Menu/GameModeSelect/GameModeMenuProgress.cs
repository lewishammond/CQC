using CQC.Game.GameModes;
using CQC.Game.Loading;
using CQC.Game.Menu.Transitions;
using UnityEngine;

namespace CQC.Game.Menu.GameModeSelect
{
    /// <summary>Records the submitted game mode in <see cref="GameStartupInfo"/> and moves on to the next menu scene.</summary>
    public class GameModeMenuProgress : MonoBehaviour
    {
        [SerializeField] private GamemodePopulator populator;
        [SerializeField, Tooltip("Where to go once a mode is chosen.")] private SceneTransitionTrigger next;

        private void OnEnable()
        {
            if (populator != null)
                populator.GameModeSubmitted += OnGameModeSubmitted;
        }

        private void OnDisable()
        {
            if (populator != null)
                populator.GameModeSubmitted -= OnGameModeSubmitted;
        }

        private void OnGameModeSubmitted(GameModeDescription mode)
        {
            if (SceneTransitioner.IsTransitioning)
                return;

            GameStartupInfo.SetGameMode(mode);
            next.TryTrigger();
        }

#if UNITY_EDITOR
        private void Reset()
        {
            populator = FindAnyObjectByType<GamemodePopulator>();
            next = GetComponent<SceneTransitionTrigger>();
        }
#endif
    }
}
