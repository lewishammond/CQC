using CQC.Game.Ship.Tuning;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Ship.Editor
{
    /// <summary>Creates the starter archetype presets (Interceptor / Brawler / Tank) from feel-slider positions.</summary>
    internal static class ShipTuningSetup
    {
        [MenuItem("CQC/Ship Tuning/Create Starter Presets", priority = 21)]
        public static void CreateStarterPresets()
        {
            // Slider order: Speed, Snappiness, Slide, Turn Agility, Strafe Freedom, Boost Punch, Stamina, Drift Freedom,
            //               Carving, Weight, Launch, Brake Style, Wall Slide.
            CreatePreset("Interceptor", 0.75f, 0.8f, 0.45f, 0.85f, 0.75f, 0.55f, 0.3f, 0.75f, 0.8f, 0.15f, 0.8f, 0.6f, 0.85f);
            CreatePreset("Brawler", 0.4f, 0.7f, 0.2f, 0.6f, 0.55f, 0.8f, 0.5f, 0.4f, 0.35f, 0.65f, 0.9f, 0.9f, 0.4f);
            CreatePreset("Tank", 0.2f, 0.4f, 0.15f, 0.3f, 0.3f, 0.35f, 0.8f, 0.25f, 0.15f, 0.95f, 0.15f, 0.3f, 0.2f);
            CreatePreset("Drifter", 0.6f, 0.55f, 0.75f, 0.7f, 0.6f, 0.5f, 0.55f, 1f, 0.9f, 0.3f, 0.5f, 0.1f, 0.95f);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Gives Aries its own movement profile (created from the default stats if missing) and points the prefab at it.</summary>
        [MenuItem("CQC/Ship Tuning/Assign Aries Movement Profile", priority = 22)]
        public static void AssignAriesProfile()
        {
            const string profilePath = "Assets/Data/ShipMovement/Aries Movement.asset";
            const string prefabPath = "Assets/Prefabs/Ships/Ship-Aries.prefab";

            var profile = AssetDatabase.LoadAssetAtPath<ShipMovementProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<ShipMovementProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var serialized = new SerializedObject(root.GetComponent<ShipMovement>());
                serialized.FindProperty("movementProfile").objectReferenceValue = profile;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }

        private static void CreatePreset(string name, params float[] sliders)
        {
            string path = $"{ShipTuningSession.PresetFolder}/{name}.asset";
            var preset = AssetDatabase.LoadAssetAtPath<ShipMovementProfile>(path);
            bool isNew = preset == null;
            if (isNew)
                preset = ScriptableObject.CreateInstance<ShipMovementProfile>();

            for (int i = 0; i < sliders.Length && i < ShipFeelMacros.All.Count; i++)
                ShipFeelMacros.All[i].Write(preset, sliders[i]);

            if (isNew)
            {
                if (!AssetDatabase.IsValidFolder(ShipTuningSession.PresetFolder))
                    AssetDatabase.CreateFolder("Assets/Data/ShipMovement", "Presets");
                AssetDatabase.CreateAsset(preset, path);
            }
            else
            {
                EditorUtility.SetDirty(preset);
            }
        }
    }
}
