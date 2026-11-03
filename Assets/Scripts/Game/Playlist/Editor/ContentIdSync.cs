using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Maps;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Playlists.Editor
{
    /// <summary>
    /// Keeps the content IDs of <see cref="GameModeDescription"/>, <see cref="Map"/> and <see cref="MapVariant"/> equal to each asset's
    /// GUID, so saved playlists survive renames and moves and a duplicated asset gets its own ID.
    /// </summary>
    public sealed class ContentIdSync : AssetPostprocessor
    {
        private const string FieldName = "contentId";

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            List<string> pending = null;
            foreach (var path in imported) {
                if (path.EndsWith(".asset")) {
                    pending ??= new List<string>();
                    pending.Add(path);
                }
            }
            if (pending == null)
                return;

            // Deferred: writing to an asset inside its own import pass re-enters the importer.
            EditorApplication.delayCall += () => {
                foreach (var path in pending)
                    Sync(AssetDatabase.LoadMainAssetAtPath(path));
            };
        }

        [MenuItem("CQC/Content/Sync Content IDs", priority = -1)]
        public static void SyncAll()
        {
            int changed = 0;
            foreach (var guid in AssetDatabase.FindAssets($"t:{nameof(GameModeDescription)} t:{nameof(Map)} t:{nameof(MapVariant)}")) {
                if (Sync(AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid))))
                    changed++;
            }
            Debug.Log($"[ContentIdSync] Updated {changed} content ID(s).");
        }

        /// <summary>Returns true when the ID had to be written.</summary>
        public static bool Sync(Object asset)
        {
            if (asset is not (GameModeDescription or Map or MapVariant))
                return false;
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long _))
                return false;

            using var serialized = new SerializedObject(asset);
            var property = serialized.FindProperty(FieldName);
            if (property == null || property.stringValue == guid)
                return false;

            property.stringValue = guid;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(asset);
            return true;
        }
    }
}
