using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace CQC.Game.Ship.Editor
{
    /// <summary>
    /// Shows a <see cref="ShipButton"/> as a dropdown of every <see cref="ShipButtonIdAttribute"/> constant in the
    /// project, so a new mechanic's button appears without editing this drawer.
    /// </summary>
    [CustomPropertyDrawer(typeof(ShipButton))]
    internal sealed class ShipButtonDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var indexProperty = property.FindPropertyRelative("index");
            var names = ShipButtonNames.Get();
            var choices = new List<string>(ShipButton.Count);
            for (int i = 0; i < ShipButton.Count; i++)
                choices.Add(names[i]);

            var field = new PopupField<string>(property.displayName, choices, indexProperty.intValue) {
                tooltip = property.tooltip
            };
            field.AddToClassList(BaseField<string>.alignedFieldUssClassName);
            field.RegisterValueChangedCallback(evt => {
                indexProperty.intValue = choices.IndexOf(evt.newValue);
                property.serializedObject.ApplyModifiedProperties();
            });
            field.TrackPropertyValue(indexProperty, p => field.SetValueWithoutNotify(choices[p.intValue]));
            return field;
        }
    }

    /// <summary>Display names for all 32 button indices, from <see cref="ShipButtonIdAttribute"/> constants.</summary>
    public static class ShipButtonNames
    {
        public static string[] Get()
        {
            var names = new string[ShipButton.Count];
            foreach (var field in TypeCache.GetFieldsWithAttribute<ShipButtonIdAttribute>()) {
                if (!field.IsLiteral || field.FieldType != typeof(int))
                    continue;
                int index = (int)field.GetRawConstantValue();
                if (index < 0 || index >= ShipButton.Count)
                    continue;
                var attribute = (ShipButtonIdAttribute)System.Attribute.GetCustomAttribute(field, typeof(ShipButtonIdAttribute));
                names[index] = names[index] == null ? attribute.DisplayName : names[index] + " / " + attribute.DisplayName;
            }
            for (int i = 0; i < names.Length; i++)
                names[i] = names[i] == null ? $"{i}: (unused)" : $"{i}: {names[i]}";
            return names;
        }

        /// <summary>The label <see cref="Get"/> shows for <paramref name="button"/>, e.g. "2: Secondary Fire".</summary>
        public static string NameOf(ShipButton button) => Get()[button.Index];

        /// <summary>Reads a button back from a label (or just its leading number, or a name after the colon).</summary>
        public static bool TryParse(string text, out ShipButton button)
        {
            button = default;
            if (string.IsNullOrWhiteSpace(text))
                return false;
            text = text.Trim();
            int colon = text.IndexOf(':');
            string number = colon >= 0 ? text.Substring(0, colon) : text;
            if (int.TryParse(number, out int index) && index >= 0 && index < ShipButton.Count) {
                button = new ShipButton(index);
                return true;
            }
            var names = Get();
            for (int i = 0; i < names.Length; i++) {
                string name = names[i].Substring(names[i].IndexOf(':') + 1).Trim();
                if (string.Equals(name, text, System.StringComparison.OrdinalIgnoreCase)) {
                    button = new ShipButton(i);
                    return true;
                }
            }
            return false;
        }
    }
}
