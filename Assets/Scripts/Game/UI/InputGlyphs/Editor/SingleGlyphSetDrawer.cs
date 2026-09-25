using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.UI.InputGlyphs.Editor
{
    [CustomPropertyDrawer(typeof(SingleGlyphSetAttribute))]
    public sealed class SingleGlyphSetDrawer : PropertyDrawer
    {
        private static readonly InputGlyphSet[] Options = BuildOptions();
        private static readonly GUIContent[] Labels = BuildLabels();

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.Enum)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            // Ignore flags: a stale multi-flag value shows (and keeps) its first flag.
            var current = Array.IndexOf(Options, FirstFlag((InputGlyphSet)property.intValue));
            EditorGUI.BeginChangeCheck();
            var selected = EditorGUI.Popup(position, label, Mathf.Max(current, 0), Labels);
            if (EditorGUI.EndChangeCheck())
                property.intValue = (int)Options[selected];
        }

        private static InputGlyphSet FirstFlag(InputGlyphSet value)
        {
            foreach (var set in InputGlyphSets.Enumerate(value))
                return set;

            return InputGlyphSet.None;
        }

        private static InputGlyphSet[] BuildOptions()
        {
            var options = new List<InputGlyphSet> { InputGlyphSet.None };
            foreach (InputGlyphSet value in Enum.GetValues(typeof(InputGlyphSet)))
            {
                if (value != InputGlyphSet.None)
                    options.Add(value);
            }

            return options.ToArray();
        }

        private static GUIContent[] BuildLabels()
        {
            var labels = new GUIContent[Options.Length];
            for (var i = 0; i < Options.Length; i++)
                labels[i] = new GUIContent(ObjectNames.NicifyVariableName(Options[i].ToString()));
            return labels;
        }
    }
}
