using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace CQC.Game.Audio.Editor
{
    /// <summary>
    /// Every Sound Cue and every clip it uses must be Addressable so <see cref="SoundLibrary"/> loads it at startup.
    /// This does that automatically whenever a cue is created or changed: anything not yet Addressable goes into the
    /// <c>Audio</c> group; anything already in a group stays where it is.
    /// </summary>
    public sealed class SoundAddressablesSync : AssetPostprocessor
    {
        public const string GroupName = "Audio";
        public const string CueLabel = "SoundCue";

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            List<string> pending = null;
            foreach (var path in imported)
            {
                if (path.EndsWith(".asset") && AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(SoundCue))
                    (pending ??= new List<string>()).Add(path);
            }

            if (pending == null)
                return;

            // Deferred: changing Addressables settings inside an import pass re-enters the importer.
            EditorApplication.delayCall += () =>
            {
                foreach (var path in pending)
                    Sync(AssetDatabase.LoadAssetAtPath<SoundCue>(path));
            };
        }

        /// <summary>Makes the cue and its clips Addressable. Returns true when anything changed.</summary>
        public static bool Sync(SoundCue cue)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (cue == null || settings == null)
                return false;

            var changed = false;
            var cueEntry = EnsureEntry(settings, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(cue)), ref changed);
            if (cueEntry != null && !cueEntry.labels.Contains(CueLabel))
            {
                settings.AddLabel(CueLabel);
                cueEntry.SetLabel(CueLabel, true, true);
                AssetDatabase.SaveAssetIfDirty(cueEntry.parentGroup);
                changed = true;
            }

            using (var serialized = new SerializedObject(cue))
            {
                var list = serialized.FindProperty("clipReferences");
                for (var index = 0; index < list.arraySize; index++)
                {
                    var guid = list.GetArrayElementAtIndex(index).FindPropertyRelative("m_AssetGUID").stringValue;
                    if (!string.IsNullOrEmpty(guid) && !string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid)))
                        EnsureEntry(settings, guid, ref changed);
                }
            }

            if (changed)
                AssetDatabase.SaveAssetIfDirty(settings);
            return changed;
        }

        private static AddressableAssetEntry EnsureEntry(AddressableAssetSettings settings, string guid, ref bool changed)
        {
            if (string.IsNullOrEmpty(guid))
                return null;
            var entry = settings.FindAssetEntry(guid);
            if (entry != null)
                return entry;

            entry = settings.CreateOrMoveEntry(guid, AudioGroup(settings), false, true);
            AssetDatabase.SaveAssetIfDirty(entry.parentGroup);
            changed = true;
            return entry;
        }

        private static AddressableAssetGroup AudioGroup(AddressableAssetSettings settings)
        {
            var group = settings.FindGroup(GroupName);
            if (group != null)
                return group;
            group = settings.CreateGroup(GroupName, false, false, true, null,
                typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
            group.GetSchema<BundledAssetGroupSchema>().BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogether;
            return group;
        }
    }
}
