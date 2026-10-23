using CQC.Game.Animation;
using CQC.Game.Animation.Editor;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.GameModes.Editor
{
    /// <summary>Creates a SpriteAnimation per game mode from the sprite sheet Assets/Sprites/UI/GameModes/Animated/&lt;mode asset name&gt;.png and assigns it.</summary>
    internal static class GameModeAnimationAssigner
    {
        private const string SheetRoot = "Assets/Sprites/UI/GameModes/Animated";
        private const int CellWidth = 128;
        private const int CellHeight = 40;
        private const string AnimationRoot = "Assets/Data/Animations/GameModes";

        [MenuItem("CQC/Game Mode/Assign All Animations From Sheets", priority = 100)]
        private static void AssignAll()
        {
            var assigned = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:GameModeDescription")) {
                var mode = AssetDatabase.LoadAssetAtPath<GameModeDescription>(AssetDatabase.GUIDToAssetPath(guid));
                if (mode != null && Assign(mode))
                    assigned++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Assigned animations to {assigned} game modes.");
        }

        [MenuItem("CONTEXT/GameModeDescription/Assign Animation From Sheet")]
        private static void AssignOne(MenuCommand command) => Assign((GameModeDescription)command.context);

        internal static bool Assign(GameModeDescription mode)
        {
            var sheet = $"{SheetRoot}/{mode.name}.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(sheet) == null)
                return false;

            if (!AssetDatabase.IsValidFolder("Assets/Data/Animations"))
                AssetDatabase.CreateFolder("Assets/Data", "Animations");
            if (!AssetDatabase.IsValidFolder(AnimationRoot))
                AssetDatabase.CreateFolder("Assets/Data/Animations", "GameModes");

            var path = $"{AnimationRoot}/{mode.name}.asset";
            var animation = AssetDatabase.LoadAssetAtPath<SpriteAnimation>(path);
            if (animation == null) {
                animation = ScriptableObject.CreateInstance<SpriteAnimation>();
                AssetDatabase.CreateAsset(animation, path);
            }
            if (!SpriteAnimationUtility.SliceGrid(sheet, CellWidth, CellHeight) || !SpriteAnimationUtility.FillFromSheet(animation, sheet))
                return false;

            var serialized = new SerializedObject(mode);
            serialized.FindProperty("<Animation>k__BackingField").objectReferenceValue = animation;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(mode);
            return true;
        }
    }
}
