using System;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Weapons.Editor
{
    [CustomPropertyDrawer(typeof(FirePatternData))]
    public class FirePatternDataDrawer : PropertyDrawer
    {
        private const float Spacing = 2f;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            SerializedProperty pattern =
                property.FindPropertyRelative("pattern");

            SerializedProperty bulletsPerSecond =
                property.FindPropertyRelative("bulletsPerSecond");

            SerializedProperty burstCount =
                property.FindPropertyRelative("burstCount");

            SerializedProperty burstInterval =
                property.FindPropertyRelative("burstInterval");

            float lineHeight = EditorGUIUtility.singleLineHeight;

            // Fire Pattern
            Rect fieldRect = new Rect(
                position.x,
                position.y,
                position.width,
                lineHeight
            );

            EditorGUI.PropertyField(
                fieldRect,
                pattern,
                label
            );

            position.y += lineHeight + Spacing;

            // Pattern-specific fields
            switch ((FirePattern)pattern.enumValueIndex)
            {
                case FirePattern.OneBulletPerClick:
                    break;
                case FirePattern.PulseFire:
                    DrawField(
                        ref position,
                        bulletsPerSecond,
                        "Bullets Per Second"
                    );
                    break;

                case FirePattern.BurstFire:
                    DrawField(
                        ref position,
                        burstCount,
                        "Burst Count"
                    );

                    DrawField(
                        ref position,
                        burstInterval,
                        "Burst Interval"
                    );
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }

            EditorGUI.EndProperty();
        }

        private static void DrawField(
            ref Rect position,
            SerializedProperty property,
            string label)
        {
            float lineHeight = EditorGUIUtility.singleLineHeight;

            Rect fieldRect = new Rect(
                position.x,
                position.y,
                position.width,
                lineHeight
            );

            EditorGUI.PropertyField(
                fieldRect,
                property,
                new GUIContent(label)
            );

            position.y += lineHeight + Spacing;
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            SerializedProperty pattern =
                property.FindPropertyRelative("pattern");

            int fieldCount = 1;

            switch ((FirePattern)pattern.enumValueIndex)
            {
                case FirePattern.PulseFire:
                    fieldCount += 1;
                    break;

                case FirePattern.BurstFire:
                    fieldCount += 2;
                    break;
            }

            return
                fieldCount * EditorGUIUtility.singleLineHeight +
                (fieldCount - 1) * Spacing;
        }
    }
}
