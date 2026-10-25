using UnityEngine;

namespace CQC.Game.UI.GameModeHud
{
    /// <summary>
    /// Base for anything in a mode's HUD prefab. The same element works in the match-wide and the per-player prefab:
    /// check <see cref="GameModeHudContext.IsPerPlayer"/> to show one player's view or everyone's.
    /// Subscribe to the context's sources in <see cref="OnObserve"/> and unsubscribe in <see cref="OnStopObserving"/>.
    /// </summary>
    public abstract class GameModeHudElement : MonoBehaviour
    {
        protected GameModeHudContext Context { get; private set; }
        protected bool IsObserving => Context != null;

        internal void Observe(GameModeHudContext context)
        {
            StopObserving();
            Context = context;
            OnObserve(context);
        }

        internal void StopObserving()
        {
            if (Context == null)
                return;
            OnStopObserving(Context);
            Context = null;
        }

        protected abstract void OnObserve(GameModeHudContext context);
        protected abstract void OnStopObserving(GameModeHudContext context);

        protected virtual void OnDestroy() => StopObserving();
    }
}
