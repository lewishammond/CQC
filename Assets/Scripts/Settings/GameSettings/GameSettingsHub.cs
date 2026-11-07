using System;
using System.Threading.Tasks;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Settings
{
    /// <summary>
    /// The one shared <see cref="GameSettings"/> instance. Systems apply settings by subscribing to <see cref="Changed"/>
    /// (it fires after loading, on every menu edit and from the Editor window). The menu edits <see cref="Current"/> and
    /// calls <see cref="Apply"/>; <see cref="SaveAsync"/> writes GameSettings.xml, <see cref="Revert"/> drops unsaved edits.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class GameSettingsHub
    {
        private static SettingsService<GameSettings> s_Service;
        private static Task s_Loading = null;
        private static string s_SavedXml;

        /// <summary>Raised with the current values whenever they load or change.</summary>
        public static event Action<GameSettings> Changed;

        public static bool IsLoaded => s_Service != null && s_Service.IsLoaded;

        /// <summary>The live values (C# defaults until loading finishes).</summary>
        public static GameSettings Current => IsLoaded ? s_Service.GetSettings() : new GameSettings();

        /// <summary>True when the live values differ from what is on disk.</summary>
        public static bool IsDirty => IsLoaded && Serialize(Current) != s_SavedXml;

        /// <summary>Starts loading once; safe to call from every system that needs settings.</summary>
        public static Task LoadAsync()
        {
            if (s_Loading != null)
                return s_Loading;
            s_Service = new SettingsService<GameSettings>();
            s_Service.Changed += values => Changed?.Invoke(values);
            s_Loading = LoadInternal();
            return s_Loading;
        }

        /// <summary>Calls <paramref name="apply"/> now if loaded, and on every later change.</summary>
        public static void Subscribe(Action<GameSettings> apply)
        {
            Changed += apply;
            _ = LoadAsync();
            if (IsLoaded)
                apply(Current);
        }

        public static void Unsubscribe(Action<GameSettings> apply) => Changed -= apply;

        /// <summary>Applies edited values live (not saved).</summary>
        public static void Apply(GameSettings values)
        {
            if (s_Service == null)
                _ = LoadAsync();
            s_Service.Set(values);
        }

        /// <summary>Writes the live values to GameSettings.xml.</summary>
        public static async Task SaveAsync()
        {
            if (!IsLoaded)
                return;
            s_SavedXml = Serialize(Current);
            await s_Service.SaveToDiskAsync();
        }

        /// <summary>Restores the last saved values and applies them.</summary>
        public static void Revert()
        {
            if (!IsLoaded || s_SavedXml == null)
                return;
            Apply(SettingsSerializer.Deserialize(s_SavedXml, new GameSettings(), Version));
        }

        /// <summary>Fresh C# defaults (for Reset).</summary>
        public static GameSettings Defaults() => new();

        private static int Version => ((SettingsDefinitionAttribute)Attribute.GetCustomAttribute(typeof(GameSettings), typeof(SettingsDefinitionAttribute)))?.Version ?? 1;

        private static string Serialize(GameSettings values) => SettingsSerializer.Serialize(values, Version);

        private static async Task LoadInternal()
        {
            await s_Service.LoadAsync();
            s_SavedXml = Serialize(Current);
        }
    }
}
