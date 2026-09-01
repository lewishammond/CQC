using CQC.Game.Maps;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace CQC.Game.GameModes.Editor
{
    [CustomEditor(typeof(GameModeDescription))]
    internal sealed class GameModeDescriptionEditor : UnityEditor.Editor
    {
        private SerializedProperty allowedMapsProperty;
        private ReorderableList mapsList;

        private void OnEnable()
        {
            allowedMapsProperty = serializedObject.FindProperty("allowedMaps");
            mapsList = new ReorderableList(serializedObject, allowedMapsProperty, true, true, true, true)
            {
                drawHeaderCallback = DrawMapsHeader,
                drawElementCallback = DrawMapSelection,
                elementHeightCallback = GetMapSelectionHeight,
                onAddCallback = AddMapSelection
            };
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "allowedMaps");

            EditorGUILayout.Space();
            mapsList.DoLayoutList();

            serializedObject.ApplyModifiedProperties();
        }

        private static void DrawMapsHeader(Rect rect)
        {
            EditorGUI.LabelField(rect, "Maps");
        }

        private void DrawMapSelection(Rect rect, int index, bool isActive, bool isFocused)
        {
            var selectionProperty = allowedMapsProperty.GetArrayElementAtIndex(index);
            var mapProperty = selectionProperty.FindPropertyRelative("map");
            var selectedVariantIndicesProperty = selectionProperty.FindPropertyRelative("selectedVariantIndices");

            rect.y += 2f;
            var lineHeight = EditorGUIUtility.singleLineHeight;
            var mapRect = new Rect(rect.x, rect.y, rect.width, lineHeight);
            EditorGUI.BeginChangeCheck();
            var selectedMap = (Map)EditorGUI.ObjectField(mapRect, "Map", mapProperty.objectReferenceValue, typeof(Map), false);
            if (EditorGUI.EndChangeCheck())
            {
                mapProperty.objectReferenceValue = selectedMap;
                selectedVariantIndicesProperty.ClearArray();
            }

            rect.y += lineHeight + EditorGUIUtility.standardVerticalSpacing;
            if (selectedMap != null)
            {
                var foldoutRect = new Rect(rect.x, rect.y, rect.width, lineHeight);
                selectionProperty.isExpanded = EditorGUI.Foldout(foldoutRect, selectionProperty.isExpanded, "Map Variants", true);
                rect.y += lineHeight + EditorGUIUtility.standardVerticalSpacing;

                if (!selectionProperty.isExpanded)
                    return;

                if (selectedMap.Variants.Count == 0)
                {
                    EditorGUI.LabelField(new Rect(rect.x, rect.y, rect.width, lineHeight), "This map has no variants.", EditorStyles.miniLabel);
                }
                else
                {
                    EditorGUI.LabelField(new Rect(rect.x, rect.y, rect.width, lineHeight), "Supported Variants", EditorStyles.miniBoldLabel);
                    rect.y += lineHeight + EditorGUIUtility.standardVerticalSpacing;
                    for (var variantIndex = 0; variantIndex < selectedMap.Variants.Count; variantIndex++)
                    {
                        var variant = selectedMap.Variants[variantIndex];
                        var variantName = variant == null ? "Missing Map Variant" : variant.name;
                        var isSelected = ContainsIndex(selectedVariantIndicesProperty, variantIndex);
                        var variantRect = new Rect(rect.x + 16f, rect.y, rect.width - 16f, lineHeight);
                        var shouldBeSelected = EditorGUI.ToggleLeft(variantRect, variantName, isSelected);
                        if (shouldBeSelected != isSelected)
                            SetIndexSelected(selectedVariantIndicesProperty, variantIndex, shouldBeSelected);

                        rect.y += lineHeight + EditorGUIUtility.standardVerticalSpacing;
                    }
                }
            }
        }

        private float GetMapSelectionHeight(int index)
        {
            var selectionProperty = allowedMapsProperty.GetArrayElementAtIndex(index);
            var selectedMap = selectionProperty.FindPropertyRelative("map").objectReferenceValue as Map;
            var lineCount = 1;

            if (selectedMap != null)
            {
                lineCount++;
                if (selectionProperty.isExpanded)
                    lineCount += selectedMap.Variants.Count == 0 ? 1 : selectedMap.Variants.Count + 1;
            }

            return 4f + lineCount * (EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing);
        }

        private static void AddMapSelection(ReorderableList list)
        {
            var arrayProperty = list.serializedProperty;
            arrayProperty.InsertArrayElementAtIndex(arrayProperty.arraySize);
            var newSelection = arrayProperty.GetArrayElementAtIndex(arrayProperty.arraySize - 1);
            newSelection.FindPropertyRelative("map").objectReferenceValue = null;
            newSelection.FindPropertyRelative("selectedVariantIndices").ClearArray();
        }

        private static bool ContainsIndex(SerializedProperty indicesProperty, int index)
        {
            for (var i = 0; i < indicesProperty.arraySize; i++)
            {
                if (indicesProperty.GetArrayElementAtIndex(i).intValue == index)
                    return true;
            }

            return false;
        }

        private static void SetIndexSelected(SerializedProperty indicesProperty, int index, bool selected)
        {
            for (var i = 0; i < indicesProperty.arraySize; i++)
            {
                if (indicesProperty.GetArrayElementAtIndex(i).intValue != index)
                    continue;

                if (!selected)
                    indicesProperty.DeleteArrayElementAtIndex(i);

                return;
            }

            if (selected)
            {
                indicesProperty.InsertArrayElementAtIndex(indicesProperty.arraySize);
                indicesProperty.GetArrayElementAtIndex(indicesProperty.arraySize - 1).intValue = index;
            }
        }
    }
}
