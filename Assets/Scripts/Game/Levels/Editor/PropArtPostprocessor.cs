using System.Collections.Generic;
using System.IO;
using CQC.Game.Props;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Levels.Editor
{
    /// <summary>
    /// Keeps prop art and prefabs baked without manual steps:
    /// <list type="bullet">
    /// <item>A PNG saved under <c>Assets/Art/Props/&lt;Category&gt;/</c> gets pixel-art sprite settings and becomes a prop
    /// prefab, a new look of the prop it is named after, or that prop's real art in place of its placeholder.</item>
    /// <item>Saving art again (or a hand-made <c>&lt;art&gt;_Height.png</c> next to it) re-bakes the prefabs showing it.</item>
    /// <item>A prop prefab saved with different art or bake settings is re-baked.</item>
    /// </list>
    /// </summary>
    [NoAutoStaticsCleanup]
    internal sealed class PropArtPostprocessor : AssetPostprocessor
    {
        private static readonly HashSet<string> s_PendingArt = new();
        private static readonly HashSet<string> s_PendingPrefabs = new();

        private void OnPreprocessTexture()
        {
            if (IsUnderArtRoot(assetPath) && !IsHelperMap(assetPath) && assetImporter is TextureImporter importer)
                PropBaker.ApplyArtSettings(importer);
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (HasPrefab(imported) || HasPrefab(deleted) || HasPrefab(moved))
                LevelEditorApi.InvalidatePropCache();
            if (PropBaker.IsBaking)
                return;

            bool queued = false;
            foreach (string path in imported)
            {
                string art = ArtFor(path);
                if (art != null)
                    queued |= s_PendingArt.Add(art);
                else if (path.EndsWith(".prefab"))
                    queued |= s_PendingPrefabs.Add(path);
            }

            foreach (string path in moved)
            {
                if (IsPropArt(path))
                    queued |= s_PendingArt.Add(path);
            }

            if (queued)
            {
                EditorApplication.delayCall -= ProcessPending;
                EditorApplication.delayCall += ProcessPending;
            }
        }

        private static bool HasPrefab(string[] paths)
        {
            foreach (string path in paths)
            {
                if (path.EndsWith(".prefab"))
                    return true;
            }

            return false;
        }

        private static void ProcessPending()
        {
            var art = new List<string>(s_PendingArt);
            var prefabs = new List<string>(s_PendingPrefabs);
            s_PendingArt.Clear();
            s_PendingPrefabs.Clear();

            foreach (string path in art)
            {
                if (File.Exists(path))
                    LevelEditorApi.ImportArt(path);
            }

            foreach (string path in prefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null && prefab.TryGetComponent(out LevelProp prop) && PropBaker.IsStale(prop))
                    LevelEditorApi.Bake(prop);
            }
        }

        /// <summary>The art file a changed file belongs to: itself, or the art beside a custom height map.</summary>
        private static string ArtFor(string path)
        {
            if (IsPropArt(path))
                return path;

            string name = Path.GetFileNameWithoutExtension(path);
            if (!IsUnderArtRoot(path) || !name.EndsWith(PropBaker.CustomHeightSuffix))
                return null;

            string art = $"{Path.GetDirectoryName(path)}/{name.Substring(0, name.Length - PropBaker.CustomHeightSuffix.Length)}.png"
                .Replace('\\', '/');
            return File.Exists(art) && IsPropArt(art) ? art : null;
        }

        /// <summary>A PNG under a category folder that is real art, not a bake output, helper map or placeholder.</summary>
        public static bool IsPropArt(string path)
        {
            return IsUnderArtRoot(path) &&
                   !path.StartsWith(PropBaker.PlaceholderRoot + "/") &&
                   !PropBaker.IsGeneratedOrHelperName(Path.GetFileNameWithoutExtension(path)) &&
                   path.Substring(PropBaker.ArtRoot.Length + 1).Contains("/");
        }

        private static bool IsUnderArtRoot(string path) =>
            path.StartsWith(PropBaker.ArtRoot + "/") && path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase);

        private static bool IsHelperMap(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            return name.EndsWith(PropBaker.CustomHeightSuffix) || name.EndsWith(PropBaker.BakedHeightSuffix) ||
                   name.EndsWith(PropBaker.DestructionMapSuffix);
        }
    }
}
