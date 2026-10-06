using CQC.Game.Menu.Transitions;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>
    /// Wipes to the next menu (Bot Setup) as soon as every joined player is ready, the same way the other menus move on.
    /// Players can't un-ready once everyone is ready, so nothing needs cancelling.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Everyone Ready Transition")]
    public sealed class EveryoneReadyTransition : MonoBehaviour
    {
        [SerializeField] private PlayerReadyManager readyManager;
        [SerializeField, Tooltip("Bot Setup.")] private SceneTransitionTrigger next;

        public PlayerReadyManager ReadyManager { get => readyManager; set => readyManager = value; }
        public SceneTransitionTrigger Next { get => next; set => next = value; }

        private void OnEnable()
        {
            if (readyManager == null)
                readyManager = FindAnyObjectByType<PlayerReadyManager>();
            if (readyManager != null)
                readyManager.OnEveryoneReady.AddListener(OnEveryoneReady);
        }

        private void OnDisable()
        {
            if (readyManager != null)
                readyManager.OnEveryoneReady.RemoveListener(OnEveryoneReady);
        }

        private void OnEveryoneReady()
        {
            if (next != null)
                next.TryTrigger();
        }
    }
}
