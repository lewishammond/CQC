using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace CQC.Game.Localization
{
    /// <summary>
    /// Raised when the selected locale changes, so views that compose text in code can redraw it.
    /// Labels driven by <c>LocalizeStringEvent</c> refresh on their own and don't need this.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class LocaleEvents
    {
        private static event Action changed;

        public static event Action Changed
        {
            add
            {
                changed += value;
                // Remove first so the hook stays single across play sessions without a domain reload.
                LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;
                LocalizationSettings.SelectedLocaleChanged += OnSelectedLocaleChanged;
            }
            remove => changed -= value;
        }

        private static void OnSelectedLocaleChanged(Locale _) => changed?.Invoke();
    }
}
