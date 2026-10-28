using CQC.Game.GameModes;
using CQC.Game.Loading;
using CQC.Game.Menu.Transitions;
using UnityEngine;

namespace CQC.Game.Menu.GameModeSelect
{
    /// <summary>
    /// Records the submitted game mode in <see cref="GameStartupInfo"/> and moves on to the next menu scene. Cancel goes
    /// back to the playlist screen while the playlist has entries (the player came here to add more).
    /// </summary>
    public class GameModeMenuProgress : MonoBehaviour
    {
        [SerializeField] private GamemodePopulator populator;
        [SerializeField, Tooltip("Where to go once a mode is chosen.")] private SceneTransitionTrigger next;
        [SerializeField, Tooltip("Where Cancel goes while the playlist has entries. Optional.")]
        private SceneTransitionTrigger backToPlaylist;
        [SerializeField, Tooltip("Back hint; shown only while Cancel goes somewhere. Optional.")]
        private GameObject backHint;

        private void OnEnable()
        {
            if (backHint != null)
                backHint.SetActive(backToPlaylist != null && GameStartupInfo.HasPlaylist);
            if (populator != null) {
                populator.GameModeSubmitted += OnGameModeSubmitted;
                populator.Cancelled += OnCancelled;
            }
        }

        private void OnDisable()
        {
            if (populator != null) {
                populator.GameModeSubmitted -= OnGameModeSubmitted;
                populator.Cancelled -= OnCancelled;
            }
        }

        private void OnCancelled()
        {
            if (SceneTransitioner.IsTransitioning || backToPlaylist == null || !GameStartupInfo.HasPlaylist)
                return;

            GameStartupInfo.SetGameMode(null);
            GameStartupInfo.SetMap(null);
            backToPlaylist.TryTrigger();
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
