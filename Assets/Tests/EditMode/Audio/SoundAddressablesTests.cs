using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets;

namespace CQC.Game.Audio.Tests
{
    /// <summary>SoundLibrary only loads Addressable cues, and a cue only plays clips that are Addressable.</summary>
    public sealed class SoundAddressablesTests
    {
        private static IEnumerable<string> CuePaths()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(SoundCue), new[] { "Assets" }))
                yield return AssetDatabase.GUIDToAssetPath(guid);
        }

        [Test]
        public void EverySoundCueIsAddressable()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            Assert.IsNotNull(settings);
            var missing = new List<string>();
            foreach (var path in CuePaths())
            {
                if (settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(path), true) == null)
                    missing.Add(path);
            }

            Assert.IsEmpty(missing, "Not Addressable, so never loaded:\n" + string.Join("\n", missing));
        }

        [Test]
        public void EveryCueClipIsAValidAddressableAsset()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var problems = new List<string>();
            foreach (var path in CuePaths())
            {
                using var serialized = new SerializedObject(AssetDatabase.LoadAssetAtPath<SoundCue>(path));
                var list = serialized.FindProperty("clipReferences");
                for (var index = 0; index < list.arraySize; index++)
                {
                    var guid = list.GetArrayElementAtIndex(index).FindPropertyRelative("m_AssetGUID").stringValue;
                    if (string.IsNullOrEmpty(guid) || string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid)))
                        problems.Add($"{path}: clip {index} is empty or missing");
                    else if (settings.FindAssetEntry(guid, true) == null)
                        problems.Add($"{path}: clip {index} ({AssetDatabase.GUIDToAssetPath(guid)}) is not Addressable");
                }
            }

            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void NoCueKeepsHardClipReferences()
        {
            var hard = new List<string>();
            foreach (var path in CuePaths())
            {
                // The pre-Addressables field was "clips"; a cue still carrying it would pull clips in directly.
                var text = System.IO.File.ReadAllText(path);
                if (text.Contains("\n  clips:") || text.Contains("\n  legacyClips:"))
                    hard.Add(path);
            }

            Assert.IsEmpty(hard, "Hard clip references bypass Addressables:\n" + string.Join("\n", hard));
        }
    }
}
