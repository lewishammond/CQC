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
            // Sliders not listed (e.g. Swing, Knockback) keep whatever the preset already has.
            CreatePreset("Interceptor", ("Speed", 0.75f), ("Acceleration", 0.8f), ("Braking", 0.8f), ("Slide", 0.45f),
                ("Turn Agility", 0.85f), ("Strafe Freedom", 0.75f), ("Drift Freedom", 0.75f), ("Carving", 0.8f),
                ("Weight", 0.15f), ("Launch", 0.8f), ("Brake Style", 0.6f), ("Wall Slide", 0.85f));
            CreatePreset("Brawler", ("Speed", 0.4f), ("Acceleration", 0.7f), ("Braking", 0.7f), ("Slide", 0.2f),
                ("Turn Agility", 0.6f), ("Strafe Freedom", 0.55f), ("Drift Freedom", 0.4f), ("Carving", 0.35f),
                ("Weight", 0.65f), ("Launch", 0.9f), ("Brake Style", 0.9f), ("Wall Slide", 0.4f));
            CreatePreset("Tank", ("Speed", 0.2f), ("Acceleration", 0.4f), ("Braking", 0.4f), ("Slide", 0.15f),
                ("Turn Agility", 0.3f), ("Strafe Freedom", 0.3f), ("Drift Freedom", 0.25f), ("Carving", 0.15f),
                ("Weight", 0.95f), ("Launch", 0.15f), ("Brake Style", 0.3f), ("Wall Slide", 0.2f));
            CreatePreset("Drifter", ("Speed", 0.6f), ("Acceleration", 0.55f), ("Braking", 0.55f), ("Slide", 0.75f),
                ("Turn Agility", 0.7f), ("Strafe Freedom", 0.6f), ("Drift Freedom", 1f), ("Carving", 0.9f),
                ("Weight", 0.3f), ("Launch", 0.5f), ("Brake Style", 0.1f), ("Wall Slide", 0.95f));
            AssetDatabase.SaveAssets();
        }

        /// <summary>Gives Aries its own movement profile (created from the default stats if missing) and points the prefab at it.</summary>
        [MenuItem("CQC/Ship Tuning/Assign Aries Movement Profile", priority = 22)]
        public static void AssignAriesProfile()
        {
            const string profilePath = "Assets/Data/Ships/ShipMovement/Aries Movement.asset";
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

        private static void CreatePreset(string name, params (string slider, float value)[] sliders)
        {
            string path = $"{ShipTuningSession.PresetFolder}/{name}.asset";
            var preset = AssetDatabase.LoadAssetAtPath<ShipMovementProfile>(path);
            bool isNew = preset == null;
            if (isNew)
                preset = ScriptableObject.CreateInstance<ShipMovementProfile>();

            // Sliders are matched by name so adding or reordering them never shifts a preset's values onto the wrong one.
            foreach ((string slider, float value) in sliders)
            {
                ShipFeelMacros.Macro macro = null;
                foreach (ShipFeelMacros.Macro candidate in ShipFeelMacros.All)
                {
                    if (candidate.Name == slider)
                        macro = candidate;
                }

                if (macro == null)
                    Debug.LogError($"Preset {name}: no feel slider named '{slider}'.");
                else
                    macro.Write(preset, value);
            }

            if (isNew)
            {
                if (!AssetDatabase.IsValidFolder(ShipTuningSession.PresetFolder))
                    AssetDatabase.CreateFolder("Assets/Data/Ships/ShipMovement", "Presets");
                AssetDatabase.CreateAsset(preset, path);
            }
            else
            {
                EditorUtility.SetDirty(preset);
            }
        }
    }
}
