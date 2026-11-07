using CQC.Settings;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.ParticleSim
{
    /// <summary>
    /// The Particles setting (Video tab): every <see cref="Spawner"/> emits this fraction of its particles. Thinning
    /// carries the remainder per spawner, so a low density still emits the right average instead of nothing.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class ParticleDensity
    {
        /// <summary>0.25-1. 1 emits everything.</summary>
        public static float Value { get; private set; } = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            GameSettingsHub.Unsubscribe(Apply);
            GameSettingsHub.Subscribe(Apply);
        }

        private static void Apply(GameSettings settings) => Value = Mathf.Clamp(settings.ParticleDensity, 0.05f, 1f);

        /// <summary>How many of <paramref name="count"/> particles to emit at the current density.</summary>
        public static int Thin(int count, ref float carry)
        {
            if (Value >= 1f || count <= 0)
                return count;
            carry += count * Value;
            int emit = Mathf.Min(count, (int)carry);
            carry -= emit;
            return emit;
        }
    }
}
