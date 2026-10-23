using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CQC.Game.GameModes;
using CQC.Game.Release;
using CQC.Game.ShipDefinition;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CQC.Editor.DemoBuild
{
    /// <summary>
    /// Strips non-demo content before a Demo (CQC_DEMO) build and restores it afterwards:
    /// non-demo ships are removed from every ShipDatabase/ShipRoster along with their Addressable entries,
    /// and non-demo game modes keep their name/description but lose their maps and their implementation registry entry.
    /// A backup lives in Library so an interrupted build is restored on the next domain reload.
    /// </summary>
    [InitializeOnLoad]
    public static class DemoContentStripper
    {
        public const string DemoDefine = "CQC_DEMO";
        private const string BackupPath = "Library/CQC/DemoStripBackup.json";

        [Serializable]
        private sealed class Backup
        {
            public List<AssetBackup> assets = new();
            public List<EntryBackup> entries = new();
        }

        [Serializable]
        private sealed class AssetBackup
        {
            public string path;
            public string contents;
        }

        [Serializable]
        private sealed class EntryBackup
        {
            public string guid;
            public string groupGuid;
            public string address;
            public List<string> labels = new();
        }

        static DemoContentStripper()
        {
            if (File.Exists(BackupPath))
                EditorApplication.delayCall += Restore;
        }

        public static bool IsStripped => File.Exists(BackupPath);

        public static bool IsDemoBuild(BuildPlayerOptions options) =>
            (options.extraScriptingDefines != null && options.extraScriptingDefines.Contains(DemoDefine))
            || EditorUserBuildSettings.activeScriptCompilationDefines.Contains(DemoDefine);

        [MenuItem("CQC/Build/Restore Demo-Stripped Content", priority = 400)]
        private static void RestoreMenu() => Restore();

        public static void Strip()
        {
            if (File.Exists(BackupPath))
            {
                Debug.LogWarning("Demo content is already stripped; restoring first.");
                Restore();
            }

            // Backups are the asset files' exact bytes, so flush pending edits to disk first.
            AssetDatabase.SaveAssets();

            var backup = new Backup();
            var demoShips = new HashSet<ShipDefinition>();
            var strippedShips = new HashSet<ShipDefinition>();

            foreach (var ship in LoadAll<ShipDefinition>())
                (ship.IncludeInDemo ? demoShips : strippedShips).Add(ship);

            foreach (var database in LoadAll<ShipDatabase>())
                StripShips(database, strippedShips, backup);
            foreach (var roster in LoadAll<ShipRoster>())
                StripShips(roster, strippedShips, backup);

            var registries = LoadAll<GameModeImplementationRegistry>().ToList();
            foreach (var registry in registries)
                BackupAsset(registry, backup);

            foreach (var mode in LoadAll<GameModeDescription>())
            {
                if ((mode.InRelease & ReleaseFlags.Demo) != 0)
                    continue;

                BackupAsset(mode, backup);
                var so = new SerializedObject(mode);
                so.FindProperty("allowedMaps").ClearArray();
                so.ApplyModifiedPropertiesWithoutUndo();

                foreach (var registry in registries)
                {
                    registry.SetImplementation(mode, null);
                    EditorUtility.SetDirty(registry);
                }
            }

            StripAddressables(demoShips, strippedShips, backup);

            Directory.CreateDirectory(Path.GetDirectoryName(BackupPath)!);
            File.WriteAllText(BackupPath, JsonUtility.ToJson(backup, true));
            AssetDatabase.SaveAssets();
            Debug.Log($"Stripped demo content: {strippedShips.Count} ship(s), {backup.entries.Count} Addressable entries.");
        }

        public static void Restore()
        {
            if (!File.Exists(BackupPath))
                return;

            var backup = JsonUtility.FromJson<Backup>(File.ReadAllText(BackupPath));

            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings != null && backup.entries.Count > 0)
            {
                foreach (var entry in backup.entries)
                {
                    var group = settings.FindGroup(g => g != null && g.Guid == entry.groupGuid) ?? settings.DefaultGroup;
                    var restored = settings.CreateOrMoveEntry(entry.guid, group, false, false);
                    restored.address = entry.address;
                    foreach (var label in entry.labels)
                        restored.SetLabel(label, true, false, false);
                }

                settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, null, true, true);
            }

            AssetDatabase.SaveAssets();

            // Write the original files back verbatim (a serialization round-trip can alter data), then reimport.
            foreach (var asset in backup.assets)
            {
                File.WriteAllText(asset.path, asset.contents);
                AssetDatabase.ImportAsset(asset.path, ImportAssetOptions.ForceUpdate);
            }

            File.Delete(BackupPath);
            Debug.Log("Restored demo-stripped content.");
        }

        private static void StripShips(ScriptableObject owner, HashSet<ShipDefinition> strip, Backup backup)
        {
            var so = new SerializedObject(owner);
            var list = so.FindProperty("ships");
            var changed = false;

            for (var i = list.arraySize - 1; i >= 0; i--)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue is not ShipDefinition ship || !strip.Contains(ship))
                    continue;

                if (!changed)
                    BackupAsset(owner, backup);

                list.GetArrayElementAtIndex(i).objectReferenceValue = null;
                list.DeleteArrayElementAtIndex(i);
                changed = true;
            }

            if (changed)
                so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void StripAddressables(HashSet<ShipDefinition> demoShips, HashSet<ShipDefinition> strippedShips,
            Backup backup)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
                return;

            // Assets still used by a demo ship (e.g. a shared prefab) must stay in the build.
            var keep = new HashSet<string>(demoShips.SelectMany(ContentGuids));

            foreach (var guid in strippedShips.SelectMany(ContentGuids).Distinct())
            {
                if (keep.Contains(guid))
                    continue;

                var entry = settings.FindAssetEntry(guid);
                if (entry == null)
                    continue;

                backup.entries.Add(new EntryBackup
                {
                    guid = guid,
                    groupGuid = entry.parentGroup.Guid,
                    address = entry.address,
                    labels = entry.labels.ToList()
                });
                settings.RemoveAssetEntry(guid, false);
            }

            if (backup.entries.Count > 0)
                settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryRemoved, null, true, true);
        }

        /// <summary>Addressable asset GUIDs a ship owns (prefab and preview sprite).</summary>
        public static IEnumerable<string> ContentGuids(ShipDefinition ship)
        {
            var so = new SerializedObject(ship);
            foreach (var propertyName in new[] { "shipGameObject", "previewSpriteRef" })
            {
                var guid = so.FindProperty(propertyName)?.FindPropertyRelative("m_AssetGUID")?.stringValue;
                if (!string.IsNullOrEmpty(guid))
                    yield return guid;
            }
        }

        private static void BackupAsset(ScriptableObject asset, Backup backup)
        {
            backup.assets.Add(new AssetBackup
            {
                path = AssetDatabase.GetAssetPath(asset),
                contents = File.ReadAllText(AssetDatabase.GetAssetPath(asset))
            });
        }

        private static IEnumerable<T> LoadAll<T>() where T : ScriptableObject =>
            AssetDatabase.FindAssets($"t:{typeof(T).Name}")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<T>)
                .Where(asset => asset != null);

        /// <summary>
        /// Strips at the very start of a Demo player build, before Addressables builds its content with the player
        /// (AddressablesPlayerBuildProcessor uses callbackOrder 1), and restores after the player is written.
        /// The delayCall restore covers failed builds, which skip the postprocess callback.
        /// </summary>
        private sealed class DemoBuildProcessor : BuildPlayerProcessor, IPostprocessBuildWithReport
        {
            public override int callbackOrder => -1000;

            public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
            {
                if (!IsDemoBuild(buildPlayerContext.BuildPlayerOptions))
                    return;

                Strip();
                EditorApplication.delayCall += Restore;
            }

            public void OnPostprocessBuild(BuildReport report) => Restore();
        }
    }
}
