using System.Collections.Generic;
using System.IO;
using CQC.Game.Ship.Playtest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CQC.Game.Ship.Editor
{
    /// <summary>
    /// Editor-side tuning plumbing: pre-Play snapshots of every movement profile (so Play Mode tweaks can be kept or
    /// reverted), presets, and launching the movement harness with a chosen profile.
    /// </summary>
    [InitializeOnLoad]
    internal static class ShipTuningSession
    {
        public const string HarnessScenePath = "Assets/Scenes/Devs/ShipMovementHarness.unity";
        public const string PresetFolder = "Assets/Data/Ships/ShipMovement/Presets";
        private const string k_SnapshotKey = "CQC.ShipTuning.Snapshot.";
        private const string k_FlyProfileKey = "CQC.ShipTuning.FlyProfile";
        private const string k_RunAllKey = "CQC.ShipTuning.RunAllOnPlay";

        static ShipTuningSession()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static IEnumerable<ShipMovementProfile> AllProfiles(bool includePresets = false)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(ShipMovementProfile)))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!includePresets && path.StartsWith(PresetFolder))
                    continue;
                var profile = AssetDatabase.LoadAssetAtPath<ShipMovementProfile>(path);
                if (profile != null)
                    yield return profile;
            }
        }

        public static IEnumerable<ShipMovementProfile> Presets()
        {
            if (!AssetDatabase.IsValidFolder(PresetFolder))
                yield break;
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(ShipMovementProfile), new[] { PresetFolder }))
            {
                var preset = AssetDatabase.LoadAssetAtPath<ShipMovementProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (preset != null)
                    yield return preset;
            }
        }

        // ---- Play Mode snapshot -------------------------------------------------------------------------

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                foreach (ShipMovementProfile profile in AllProfiles(true))
                    SessionState.SetString(SnapshotKey(profile), EditorJsonUtility.ToJson(profile));
            }
            else if (change == PlayModeStateChange.EnteredPlayMode)
            {
                ApplyPendingFlight();
            }
        }

        private static string SnapshotKey(ShipMovementProfile profile) =>
            k_SnapshotKey + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(profile));

        /// <summary>True when the profile differs from the snapshot taken when Play Mode started.</summary>
        public static bool ChangedSincePlay(ShipMovementProfile profile)
        {
            string snapshot = SessionState.GetString(SnapshotKey(profile), null);
            return !string.IsNullOrEmpty(snapshot) && snapshot != EditorJsonUtility.ToJson(profile);
        }

        public static void RevertToPrePlay(ShipMovementProfile profile)
        {
            string snapshot = SessionState.GetString(SnapshotKey(profile), null);
            if (string.IsNullOrEmpty(snapshot))
                return;
            Undo.RecordObject(profile, "Revert to pre-Play values");
            EditorJsonUtility.FromJsonOverwrite(snapshot, profile);
            EditorUtility.SetDirty(profile);
        }

        // ---- Presets ------------------------------------------------------------------------------------

        /// <summary>Copies a preset's handling onto a profile, keeping the profile's own feel targets.</summary>
        public static void ApplyPreset(ShipMovementProfile profile, ShipMovementProfile preset)
        {
            Undo.RecordObject(profile, $"Apply preset {preset.name}");
            string name = profile.name;
            ShipFeelTargets targets = profile.targets;
            EditorUtility.CopySerialized(preset, profile);
            profile.name = name;
            profile.targets = targets;
            EditorUtility.SetDirty(profile);
        }

        public static ShipMovementProfile SaveCopy(ShipMovementProfile profile, string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;
            string folder = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(folder) && !AssetDatabase.IsValidFolder(folder))
                CreateFolders(folder);

            var copy = Object.Instantiate(profile);
            AssetDatabase.CreateAsset(copy, AssetDatabase.GenerateUniqueAssetPath(path));
            AssetDatabase.SaveAssets();
            return copy;
        }

        private static void CreateFolders(string folder)
        {
            string[] parts = folder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        // ---- Harness ------------------------------------------------------------------------------------

        /// <summary>Opens the movement harness, enters Play Mode and puts <paramref name="profile"/> on the test ship.</summary>
        public static void FlyInHarness(ShipMovementProfile profile, bool runAll = false)
        {
            if (EditorApplication.isPlaying)
            {
                if (profile != null)
                    UseProfile(profile);
                if (runAll)
                    ShipPlaytestDriver.RunAll();
                return;
            }

            if (!File.Exists(HarnessScenePath))
            {
                if (!EditorUtility.DisplayDialog("Movement harness missing",
                        $"{HarnessScenePath} doesn't exist yet. Build it now?", "Build", "Cancel"))
                    return;
                ShipMovementHarnessBuilder.Build();
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EditorSceneManager.OpenScene(HarnessScenePath);
            SessionState.SetString(k_FlyProfileKey, profile != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(profile)) : string.Empty);
            SessionState.SetBool(k_RunAllKey, runAll);
            EditorApplication.EnterPlaymode();
        }

        /// <summary>Agent/designer entry point: flies every scenario in the harness (entering Play Mode if needed).
        /// Results: Console lines tagged [ShipPlaytest] and Temp/ShipPlaytest/summary.txt + one JSON per scenario.</summary>
        [MenuItem("CQC/Ship Tuning/Run All Scenarios", priority = 1)]
        public static void RunAllScenarios()
        {
            if (EditorApplication.isPlaying && ShipPlaytestDriver.Instance != null)
                ShipPlaytestDriver.RunAll();
            else
                FlyInHarness(null, runAll: true);
        }

        [MenuItem("CQC/Ship Tuning/Fly Harness", priority = 2)]
        public static void FlyHarness() => FlyInHarness(Selection.activeObject as ShipMovementProfile);

        private static void ApplyPendingFlight()
        {
            string guid = SessionState.GetString(k_FlyProfileKey, string.Empty);
            bool runAll = SessionState.GetBool(k_RunAllKey, false);
            SessionState.EraseString(k_FlyProfileKey);
            SessionState.EraseBool(k_RunAllKey);

            if (!string.IsNullOrEmpty(guid))
                UseProfile(AssetDatabase.LoadAssetAtPath<ShipMovementProfile>(AssetDatabase.GUIDToAssetPath(guid)));
            if (runAll)
                ShipPlaytestDriver.RunAll();
        }

        private static void UseProfile(ShipMovementProfile profile)
        {
            ShipPlaytestDriver driver = ShipPlaytestDriver.Instance;
            if (driver == null || driver.Ship == null || profile == null)
                return;
            driver.Ship.SetMovementProfile(profile);
        }
    }
}
