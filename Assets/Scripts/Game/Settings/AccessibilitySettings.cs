using System;
using CQC.Settings;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Settings
{
    /// <summary>
    /// The Accessibility and HUD settings, clamped and ready to read. Each owning system reads the value it needs
    /// (shake at the impulse, flash at the overlay, HUD scale at the HUD root) and, if it caches anything, listens to
    /// <see cref="Changed"/>.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class AccessibilitySettings
    {
        /// <summary>Multiplies every camera shake impulse. 0 turns shake off.</summary>
        public static float Shake { get; private set; } = 1f;

        /// <summary>Multiplies the alpha of full-screen flashes. 0 turns them off.</summary>
        public static float Flash { get; private set; } = 1f;

        /// <summary>Scales down UI motion (menu juice, slides, bounces) and camera drift.</summary>
        public static bool ReduceMotion { get; private set; }

        /// <summary>Use this to scale motion amounts: 1 normally, small when Reduce motion is on.</summary>
        public static float MotionScale => ReduceMotion ? 0.2f : 1f;

        public static ColourBlindSetting ColourBlind { get; private set; }

        public static float HudScale { get; private set; } = 1f;

        public static float HudOpacity { get; private set; } = 1f;

        public static bool DamageNumbers { get; private set; } = true;

        /// <summary>Raised after any of these values change.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            GameSettingsHub.Unsubscribe(Apply);
            GameSettingsHub.Subscribe(Apply);
        }

        private static void Apply(GameSettings s)
        {
            Shake = Mathf.Clamp01(s.ScreenShake);
            Flash = Mathf.Clamp01(s.ScreenFlash);
            ReduceMotion = s.ReduceMotion;
            ColourBlind = s.ColourBlind;
            HudScale = Mathf.Clamp(s.HudScale, 0.5f, 2f);
            HudOpacity = Mathf.Clamp(s.HudOpacity, 0.1f, 1f);
            DamageNumbers = s.DamageNumbers;
            Changed?.Invoke();
        }
    }
}
