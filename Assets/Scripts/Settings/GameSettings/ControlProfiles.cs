using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Settings
{
    /// <summary>What Controls.xml holds: the default controls and the pads that keep their own.</summary>
    public sealed class ControlProfilesFile
    {
        public PlayerControlSettings Default = new();
        public List<PadControls> Pads = new();
    }

    /// <summary>One pad's own controls. <see cref="Key"/> is the game's pad key (layout plus serial or slot).</summary>
    public sealed class PadControls
    {
        public string Key;
        public PlayerControlSettings Controls = new();
    }

    /// <summary>
    /// The controls for every pad: one default set, plus a copy for each pad that overrides it. Systems read
    /// <see cref="Resolve"/> for a pad and listen to <see cref="Changed"/>. The menu edits <see cref="Default"/> or
    /// <see cref="GetOrCreateOverride"/>, then calls <see cref="NotifyChanged"/>. <see cref="SaveAsync"/> writes
    /// Controls.xml and <see cref="Revert"/> drops unsaved edits.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class ControlProfiles
    {
        public const string FileName = "Controls.xml";

        private static ISettingsStorage s_Storage;
        private static ControlProfilesFile s_File;
        private static string s_SavedXml;
        private static Task s_Loading = null;

        /// <summary>Raised after loading and after every change.</summary>
        public static event Action Changed;

        public static bool IsLoaded => s_File != null;

        /// <summary>The default controls (C# defaults until loaded).</summary>
        public static PlayerControlSettings Default => s_File != null ? s_File.Default : new PlayerControlSettings();

        public static bool IsDirty => IsLoaded && Serialize(s_File) != s_SavedXml;

        private static int Version => ((SettingsDefinitionAttribute)Attribute.GetCustomAttribute(typeof(PlayerControlSettings), typeof(SettingsDefinitionAttribute)))?.Version ?? 1;

        private static ISettingsStorage Storage => s_Storage ??= new PersistentDataSettingsStorage();

        /// <summary>Uses another storage (tests). Forgets anything loaded.</summary>
        public static void UseStorage(ISettingsStorage storage)
        {
            s_Storage = storage;
            s_File = null;
            s_Loading = null;
            s_SavedXml = null;
        }

        /// <summary>Starts loading once; safe to call often.</summary>
        public static Task LoadAsync() => s_Loading ??= LoadInternal();

        /// <summary>Calls <paramref name="apply"/> now if loaded, and after every change.</summary>
        public static void Subscribe(Action apply)
        {
            Changed += apply;
            _ = LoadAsync();
            if (IsLoaded)
                apply();
        }

        public static void Unsubscribe(Action apply) => Changed -= apply;

        /// <summary>The controls <paramref name="padKey"/> uses: its own copy, or the default.</summary>
        public static PlayerControlSettings Resolve(string padKey) => Find(padKey)?.Controls ?? Default;

        public static bool HasOverride(string padKey) => Find(padKey) != null;

        /// <summary>The pad's own copy, made from the default on first use.</summary>
        public static PlayerControlSettings GetOrCreateOverride(string padKey)
        {
            var found = Find(padKey);
            if (found != null)
                return found.Controls;
            if (s_File == null || string.IsNullOrEmpty(padKey))
                return Default;
            var pad = new PadControls { Key = padKey, Controls = Clone(s_File.Default) };
            s_File.Pads.Add(pad);
            return pad.Controls;
        }

        /// <summary>Drops the pad's own copy so it uses the default again. Applies live.</summary>
        public static void RemoveOverride(string padKey)
        {
            if (s_File != null && s_File.Pads.RemoveAll(p => p.Key == padKey) > 0)
                NotifyChanged();
        }

        /// <summary>Resets the default controls to the C# defaults. Applies live.</summary>
        public static void ResetDefault()
        {
            if (s_File == null)
                return;
            s_File.Default = new PlayerControlSettings();
            NotifyChanged();
        }

        /// <summary>Call after editing values so every system re-applies them.</summary>
        public static void NotifyChanged() => Changed?.Invoke();

        public static async Task SaveAsync()
        {
            if (!IsLoaded)
                return;
            s_SavedXml = Serialize(s_File);
            await Storage.WriteAsync(FileName, s_SavedXml);
        }

        /// <summary>Restores the last saved controls and applies them.</summary>
        public static void Revert()
        {
            if (!IsLoaded || s_SavedXml == null)
                return;
            s_File = Deserialize(s_SavedXml);
            NotifyChanged();
        }

        private static PadControls Find(string padKey)
        {
            if (s_File == null || string.IsNullOrEmpty(padKey))
                return null;
            foreach (var pad in s_File.Pads)
                if (pad.Key == padKey)
                    return pad;
            return null;
        }

        private static PlayerControlSettings Clone(PlayerControlSettings source) =>
            SettingsSerializer.Deserialize(SettingsSerializer.Serialize(source, Version), new PlayerControlSettings(), Version);

        private static string Serialize(ControlProfilesFile file) => SettingsSerializer.Serialize(file, Version);

        private static ControlProfilesFile Deserialize(string xml)
        {
            var file = SettingsSerializer.Deserialize(xml, new ControlProfilesFile(), Version) ?? new ControlProfilesFile();
            file.Default ??= new PlayerControlSettings();
            file.Pads ??= new List<PadControls>();
            file.Pads.RemoveAll(p => p == null || string.IsNullOrEmpty(p.Key) || p.Controls == null);
            return file;
        }

        private static async Task LoadInternal()
        {
            string xml = null;
            try {
                xml = await Storage.ReadAsync(FileName);
            } catch (Exception e) {
                UnityEngine.Debug.LogWarning($"Could not read {FileName}, using default controls: {e.Message}");
            }
            try {
                s_File = string.IsNullOrWhiteSpace(xml) ? new ControlProfilesFile() : Deserialize(xml);
            } catch (Exception e) {
                UnityEngine.Debug.LogWarning($"{FileName} is damaged, using default controls: {e.Message}");
                s_File = new ControlProfilesFile();
            }
            s_SavedXml = Serialize(s_File);
            NotifyChanged();
        }
    }
}
