using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Audio.Editor
{
    public static class SplitScreenAudioAudit
    {
        private static readonly string[] s_ExcludedRoots =
        {
            "Assets/3rdParty/",
            "Assets/Samples/"
        };

        public static IReadOnlyList<string> FindViolations(SplitScreenAudioAuditSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            var violations = new List<string>();
            ScanPrefabs(settings, violations);
            ScanScenes(settings, violations);
            return violations;
        }

        public static bool ShouldScanPath(string assetPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath) || !assetPath.StartsWith("Assets/", StringComparison.Ordinal))
                return false;

            return !s_ExcludedRoots.Any(root => assetPath.StartsWith(root, StringComparison.Ordinal));
        }

        public static string GetHierarchyPath(Transform root, Transform target)
        {
            var names = new Stack<string>();
            for (var current = target; current != null; current = current.parent)
            {
                names.Push(current.name);
                if (current == root)
                    return string.Join("/", names);
            }

            return target.name;
        }

        public static bool IsMissingEmitter(AudioSource source, string assetPath, string hierarchyPath,
            SplitScreenAudioAuditSettings settings)
        {
            return source != null && source.GetComponent<SplitScreenAudioEmitter>() == null &&
                   !settings.ContainsException(assetPath, hierarchyPath);
        }

        private static void ScanPrefabs(SplitScreenAudioAuditSettings settings, List<string> violations)
        {
            foreach (var path in FindAssetPaths("t:Prefab"))
            {
                var prefabRoot = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    ScanAudioSources(prefabRoot.transform, path, settings, violations);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(prefabRoot);
                }
            }
        }

        private static void ScanScenes(SplitScreenAudioAuditSettings settings, List<string> violations)
        {
            var sceneSetup = EditorSceneManager.GetSceneManagerSetup();
            var hasOriginalSetup = sceneSetup != null && sceneSetup.Length > 0;
            try
            {
                foreach (var path in FindAssetPaths("t:Scene"))
                {
                    var scene = SceneManager.GetSceneByPath(path);
                    var openedForAudit = !scene.IsValid() || !scene.isLoaded;
                    if (openedForAudit)
                        scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

                    try
                    {
                        foreach (var root in scene.GetRootGameObjects())
                            ScanAudioSources(root.transform, path, settings, violations);
                    }
                    finally
                    {
                        if (openedForAudit)
                            EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }
            finally
            {
                if (hasOriginalSetup)
                    EditorSceneManager.RestoreSceneManagerSetup(sceneSetup);
            }
        }

        private static IEnumerable<string> FindAssetPaths(string filter)
        {
            return AssetDatabase.FindAssets(filter, new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(ShouldScanPath)
                .OrderBy(path => path, StringComparer.Ordinal);
        }

        private static void ScanAudioSources(Transform root, string assetPath, SplitScreenAudioAuditSettings settings,
            List<string> violations)
        {
            foreach (var source in root.GetComponentsInChildren<AudioSource>(true))
            {
                var hierarchyPath = GetHierarchyPath(root, source.transform);
                if (IsMissingEmitter(source, assetPath, hierarchyPath, settings))
                    violations.Add($"{assetPath} :: {hierarchyPath}");
            }
        }
    }
}
