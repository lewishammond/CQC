using CQC.Settings;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Fracture
{
    /// <summary>
    /// The Debris setting (Video tab). Fragment counts are baked per breakable, so lower density makes fragments
    /// despawn sooner instead: fewer live physics bodies at once.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class DebrisDensity
    {
        /// <summary>0.25-1: the fraction of each fragment's authored lifetime it is kept for.</summary>
        public static float Value { get; private set; } = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            GameSettingsHub.Unsubscribe(Apply);
            GameSettingsHub.Subscribe(Apply);
        }

        private static void Apply(GameSettings settings) => Value = Mathf.Clamp(settings.DebrisDensity, 0.05f, 1f);
    }
}
