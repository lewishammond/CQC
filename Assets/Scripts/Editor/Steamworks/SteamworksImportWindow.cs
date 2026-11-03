using Unity.Scripting.LifecycleManagement;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CQC.Editor.Steamworks
{
    [NoAutoStaticsCleanup] // Immutable lookup data only.
    public sealed class SteamworksImportWindow : EditorWindow
    {
        private const string DefaultDestination = "Assets/Plugins/Steamworks";
        private string sdkPath = string.Empty;
        private string destination = DefaultDestination;
        private string status;
        private MessageType statusType = MessageType.Info;
        private Vector2 scroll;

        private readonly struct NativeLibrary
        {
            public NativeLibrary(string label, string[] sourceCandidates, string asset, string destination)
            {
                Label = label;
                SourceCandidates = sourceCandidates;
                Asset = asset;
                Destination = destination;
            }

            public string Label { get; }
            public string[] SourceCandidates { get; }
            public string Asset { get; }
            public string Destination { get; }
            public string AssetOrDestination => string.IsNullOrEmpty(Asset) ? Destination : Asset;
        }

        private static readonly NativeLibrary[] Libraries =
        {
            new NativeLibrary("Windows 64-bit", new[] { "redistributable_bin/win64/steam_api64.dll", "bin/win64/steam_api64.dll" }, "steam_api64.dll", "Windows/x86_64/steam_api64.dll"),
            new NativeLibrary("Windows 32-bit", new[] { "redistributable_bin/steam_api.dll", "bin/steam_api.dll" }, "steam_api.dll", "Windows/x86/steam_api.dll"),
            new NativeLibrary("Linux 64-bit", new[] { "redistributable_bin/linux64/libsteam_api.so", "bin/linux64/libsteam_api.so" }, "libsteam_api.so", "Linux/x86_64/libsteam_api.so"),
            new NativeLibrary("macOS", new[] { "redistributable_bin/osx/libsteam_api.dylib", "bin/osx/libsteam_api.dylib" }, "libsteam_api.bundle", "macOS/libsteam_api.dylib")
        };

        [MenuItem("CQC/Windows/Steamworks SDK Import", priority = 520)]
        public static void Open()
        {
            var window = GetWindow<SteamworksImportWindow>("Steamworks Import");
            window.minSize = new Vector2(560f, 420f);
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Steamworks SDK Import", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Copy the native Steamworks libraries into the project and apply platform import settings.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(10);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("SDK source", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    sdkPath = EditorGUILayout.TextField(sdkPath);
                    if (GUILayout.Button("Browse…", GUILayout.Width(82)))
                    {
                        var selected = EditorUtility.OpenFolderPanel("Select unpacked Steamworks SDK", string.IsNullOrEmpty(sdkPath) ? Application.dataPath : sdkPath, string.Empty);
                        if (!string.IsNullOrEmpty(selected)) sdkPath = selected;
                    }
                }
                EditorGUILayout.LabelField("Accepts the folder containing public/steam/steam_api.h or its parent folder.", EditorStyles.wordWrappedMiniLabel);
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Import destination", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    destination = EditorGUILayout.TextField(destination);
                    if (GUILayout.Button("Reset", GUILayout.Width(62))) destination = DefaultDestination;
                }
                EditorGUILayout.LabelField("Project-relative folder. Native libraries will be copied into platform subfolders.", EditorStyles.wordWrappedMiniLabel);
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Expected libraries", EditorStyles.boldLabel);
            foreach (var library in Libraries) EditorGUILayout.LabelField("• " + library.Label, library.SourceCandidates[0]);

            EditorGUILayout.Space(8);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(sdkPath) || string.IsNullOrWhiteSpace(destination)))
            {
                if (GUILayout.Button("Import Steamworks SDK", GUILayout.Height(32))) ImportFromWindow();
            }

            if (!string.IsNullOrEmpty(status))
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.HelpBox(status, statusType);
            }
            EditorGUILayout.EndScrollView();
        }

        private void ImportFromWindow()
        {
            try
            {
                Import(sdkPath, destination);
                statusType = MessageType.Info;
                status = "Steamworks SDK imported successfully.";
                ShowNotification(new GUIContent("Steamworks SDK imported"));
            }
            catch (Exception exception)
            {
                statusType = MessageType.Error;
                status = exception.Message;
                Debug.LogException(exception);
            }
        }

        /// <summary>Copies the native libraries out of an unpacked SDK and applies their import settings.</summary>
        public static void Import(string sdkPath, string destination = DefaultDestination)
        {
            var root = ResolveSdkRoot(sdkPath);
            if (root == null) throw new ArgumentException($"'{sdkPath}' is not a Steamworks SDK: no public/steam/steam_api.h in it or its 'sdk' subfolder.", nameof(sdkPath));
            if (!destination.StartsWith("Assets", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("The destination must be inside the project's Assets folder.", nameof(destination));

            Directory.CreateDirectory(destination);
            var missing = new List<string>();
            foreach (var library in Libraries)
            {
                string source = null;
                foreach (var candidate in library.SourceCandidates)
                {
                    var candidatePath = Path.Combine(root, candidate.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(candidatePath)) { source = candidatePath; break; }
                }
                if (source == null) { missing.Add($"{library.Label} (looked for: {string.Join(", ", library.SourceCandidates)})"); continue; }
                var target = Path.Combine(destination, library.Destination.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(source, target, true);
            }
            if (missing.Count > 0) throw new ArgumentException($"'{root}' is missing {missing.Count} required native libraries:" + Environment.NewLine + "  " + string.Join(Environment.NewLine + "  ", missing), nameof(sdkPath));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (var library in Libraries) ApplyImportSettings($"{destination}/{library.AssetOrDestination}", library);
            AssetDatabase.Refresh();
            Debug.Log($"[Steamworks] Imported {Libraries.Length} native libraries from '{root}' into '{destination}'.");
        }

        private static string ResolveSdkRoot(string sdkPath)
        {
            if (string.IsNullOrWhiteSpace(sdkPath)) return null;
            var candidate = Path.GetFullPath(sdkPath);
            foreach (var root in new[] { candidate, Path.Combine(candidate, "sdk") })
                if (File.Exists(Path.Combine(root, "public", "steam", "steam_api.h"))) return root;
            return null;
        }

        private static void ApplyImportSettings(string assetPath, NativeLibrary library)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as PluginImporter;
            if (importer == null) return;
            importer.SetCompatibleWithAnyPlatform(false);
            importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64, library.Label == "Windows 64-bit");
            importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows, library.Label == "Windows 32-bit");
            importer.SetCompatibleWithPlatform(BuildTarget.StandaloneLinux64, library.Label == "Linux 64-bit");
            importer.SetCompatibleWithPlatform(BuildTarget.StandaloneOSX, library.Label == "macOS");
            importer.SaveAndReimport();
        }
    }
}
