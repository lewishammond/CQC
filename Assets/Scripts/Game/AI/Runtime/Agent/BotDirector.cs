using CQC.Game.Utils.Singleton;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>
    /// Steps the <see cref="BotWorld"/> every physics step, before ships read their controls. Created automatically
    /// by the first bot; nothing to set up in scenes.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class BotDirector : MonoBehaviourSingleton<BotDirector, SceneScoped>
    {
        /// <summary>Stop all bots from thinking and flying (they keep their last decision).</summary>
        public bool Paused { get; set; }

        /// <summary>When paused, run exactly one step on the next physics update.</summary>
        public void StepOnce() => stepRequested = true;

        private bool stepRequested;

        internal static void EnsureExists() => _ = Instance;

        private void FixedUpdate()
        {
            if (Paused && !stepRequested)
                return;
            stepRequested = false;
            BotWorld.Current.Step(Time.fixedTime, Time.fixedDeltaTime);
        }
    }
}
