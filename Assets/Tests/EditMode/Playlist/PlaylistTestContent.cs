using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Maps;
using CQC.Game.Release;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Playlists.Tests
{
    /// <summary>Builds throwaway modes, maps and variants with the player ranges a test needs.</summary>
    public sealed class PlaylistTestContent : System.IDisposable
    {
        private readonly List<Object> m_Created = new();

        public Map Map(int minPlayers, int maxPlayers, int variantCount = 1, ReleaseFlags release = ReleaseFlags.Demo | ReleaseFlags.FullGame)
        {
            var map = Create<Map>($"Map {minPlayers}-{maxPlayers}");
            var variants = new MapVariant[variantCount];
            for (int i = 0; i < variantCount; i++) {
                variants[i] = Create<MapVariant>($"{map.name} v{i}");
                var variantSo = new SerializedObject(variants[i]);
                variantSo.FindProperty("map").objectReferenceValue = map;
                variantSo.FindProperty("contentId").stringValue = $"variant-{map.name}-{m_Created.Count}";
                variantSo.ApplyModifiedPropertiesWithoutUndo();
            }

            var so = new SerializedObject(map);
            so.FindProperty("contentId").stringValue = $"map-{map.name}-{m_Created.Count}";
            so.FindProperty("displayName").stringValue = map.name;
            so.FindProperty("minPlayers").intValue = minPlayers;
            so.FindProperty("maxPlayers").intValue = maxPlayers;
            so.FindProperty("inRelease").intValue = (int)release;
            var array = so.FindProperty("variants");
            array.arraySize = variantCount;
            for (int i = 0; i < variantCount; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = variants[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return map;
        }

        /// <summary>A mode allowing every variant of <paramref name="maps"/>.</summary>
        public GameModeDescription Mode(string name, int minPlayers, int maxPlayers, params Map[] maps)
        {
            var mode = Create<GameModeDescription>(name);
            var so = new SerializedObject(mode);
            so.FindProperty("contentId").stringValue = $"mode-{name}";
            so.FindProperty("<Name>k__BackingField").stringValue = name;
            so.FindProperty("<MinPlayers>k__BackingField").intValue = minPlayers;
            so.FindProperty("<MaxPlayers>k__BackingField").intValue = maxPlayers;
            so.FindProperty("<InRelease>k__BackingField").intValue = (int)(ReleaseFlags.Demo | ReleaseFlags.FullGame);
            var allowed = so.FindProperty("allowedMaps");
            allowed.arraySize = maps.Length;
            for (int i = 0; i < maps.Length; i++) {
                var element = allowed.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("map").objectReferenceValue = maps[i];
                var indices = element.FindPropertyRelative("selectedVariantIndices");
                indices.arraySize = maps[i].Variants.Count;
                for (int v = 0; v < maps[i].Variants.Count; v++)
                    indices.GetArrayElementAtIndex(v).intValue = v;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return mode;
        }

        public void Dispose()
        {
            foreach (var created in m_Created) {
                if (created != null)
                    Object.DestroyImmediate(created);
            }
            m_Created.Clear();
        }

        private T Create<T>(string name) where T : ScriptableObject
        {
            var instance = ScriptableObject.CreateInstance<T>();
            instance.name = name;
            m_Created.Add(instance);
            return instance;
        }
    }
}
