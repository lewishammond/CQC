using UnityEditor;
using UnityEngine;

namespace CQC.Game.Destruction.Editor
{
    [CustomEditor(typeof(DestructionObject))]
    [CanEditMultipleObjects]
    public sealed class DestructionObjectEditor : UnityEditor.Editor
    {
        private const float k_PreviewSize = 128f;

        private SerializedProperty destructionMapTexture;

        private void OnEnable()
        {
            destructionMapTexture = serializedObject.FindProperty("destructionMapTexture");
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Edge Depth Map", EditorStyles.boldLabel);

            if (!serializedObject.isEditingMultipleObjects)
                DrawPreview((DestructionObject)target);

            if (GUILayout.Button("Bake Destruction Map From Sprite"))
                BakeTargets();
        }

        private void DrawPreview(DestructionObject destructionObject)
        {
            var map = destructionMapTexture.objectReferenceValue as Texture2D;
            if (EdgeDepthMapBaker.IsStale(destructionObject, map))
            {
                EditorGUILayout.HelpBox(
                    map == null
                        ? "No destruction map. Bake one from the sprite's distance field."
                        : "The map doesn't match the current falloff/core settings (or was painted by hand). Bake to update it.",
                    MessageType.Info);
            }

            Sprite sprite = destructionObject.SpriteRenderer != null ? destructionObject.SpriteRenderer.sprite : null;
            if (map == null || sprite == null || map.width != sprite.texture.width || map.height != sprite.texture.height)
                return;

            Rect textureRect = sprite.textureRect;
            float aspect = textureRect.width / Mathf.Max(1f, textureRect.height);
            Rect previewRect = GUILayoutUtility.GetRect(k_PreviewSize * aspect, k_PreviewSize, GUILayout.ExpandWidth(false));
            var uv = new Rect(
                textureRect.x / map.width,
                textureRect.y / map.height,
                textureRect.width / map.width,
                textureRect.height / map.height);
            GUI.DrawTextureWithTexCoords(previewRect, map, uv);
        }

        private void BakeTargets()
        {
            foreach (Object inspected in targets)
            {
                var destructionObject = (DestructionObject)inspected;
                Texture2D map = EdgeDepthMapBaker.Bake(destructionObject);
                if (map == null)
                    continue;

                var targetObject = new SerializedObject(destructionObject);
                targetObject.FindProperty("destructionMapTexture").objectReferenceValue = map;
                targetObject.ApplyModifiedProperties();
            }

            serializedObject.Update();
        }
    }
}
