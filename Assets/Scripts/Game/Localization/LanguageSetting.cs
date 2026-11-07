using System.Collections.Generic;
using CQC.Settings;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace CQC.Game.Localization
{
    /// <summary>
    /// The Language setting: lists the project's locales for the menu (each in its own language) and selects the one
    /// the player picked. Empty means Auto: the locale Unity Localization picks at startup (system language).
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class LanguageSetting
    {
        public const string Provider = "language";

        private static Locale s_StartupLocale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            SettingOptionProviders.Register(Provider, Fill);
            GameSettingsHub.Unsubscribe(Apply);
            GameSettingsHub.Subscribe(Apply);
        }

        private static void Fill(List<SettingOption> into)
        {
            into.Add(new SettingOption("", TextTables.Ui("Settings.Language.Auto")));
            if (!LocalizationSettings.InitializationOperation.IsDone)
                return;
            foreach (var locale in LocalizationSettings.AvailableLocales.Locales) {
                var culture = locale.Identifier.CultureInfo;
                string name = culture != null ? culture.NativeName : locale.LocaleName;
                into.Add(new SettingOption(locale.Identifier.Code, name));
            }
        }

        private static void Apply(GameSettings settings)
        {
            var init = LocalizationSettings.InitializationOperation;
            if (!init.IsDone) {
                init.Completed += _ => Apply(GameSettingsHub.Current);
                return;
            }
            s_StartupLocale ??= LocalizationSettings.SelectedLocale;
            var wanted = string.IsNullOrEmpty(settings.Language)
                ? s_StartupLocale
                : LocalizationSettings.AvailableLocales.GetLocale(settings.Language);
            if (wanted != null && wanted != LocalizationSettings.SelectedLocale)
                LocalizationSettings.SelectedLocale = wanted;
        }
    }
}
