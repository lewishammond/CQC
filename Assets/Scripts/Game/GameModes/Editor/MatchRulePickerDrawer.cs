using System;
using System.Collections.Generic;
using System.Linq;
using CQC.Game.GameModes.Modes.Rules;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace CQC.Game.GameModes.Editor
{
    [CustomPropertyDrawer(typeof(MatchRulePickerAttribute))]
    [NoAutoStaticsCleanup] // Editor-only type cache.
    public class MatchRulePickerDrawer : PropertyDrawer
    {
        private const string NoneLabel = "None";

        private static List<Type> s_RuleTypes;

        private static List<Type> RuleTypes => s_RuleTypes ??= TypeCache.GetTypesDerivedFrom<IMatchRule>()
            .Where(t => !t.IsAbstract && !t.IsGenericType && t.GetConstructor(Type.EmptyTypes) != null
                        && !typeof(UnityEngine.Object).IsAssignableFrom(t))
            .OrderBy(t => t.Name)
            .ToList();

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            if (property.propertyType != SerializedPropertyType.ManagedReference)
                return new HelpBox($"{nameof(MatchRulePickerAttribute)} requires [SerializeReference].", HelpBoxMessageType.Error);

            List<Type> ruleTypes = RuleTypes;
            List<string> choices = new List<string> { NoneLabel };
            choices.AddRange(ruleTypes.Select(t => ObjectNames.NicifyVariableName(t.Name)));

            var container = new VisualElement();
            var dropdown = new DropdownField(property.displayName, choices, CurrentIndex(property, ruleTypes));
            var body = new VisualElement { style = { paddingLeft = 15 } };
            BuildChildren(body, property);

            dropdown.RegisterValueChangedCallback(evt =>
            {
                int index = choices.IndexOf(evt.newValue);
                property.serializedObject.Update();
                property.managedReferenceValue = index <= 0 ? null : Activator.CreateInstance(ruleTypes[index - 1]);
                property.serializedObject.ApplyModifiedProperties();
                BuildChildren(body, property);
            });

            container.Add(dropdown);
            container.Add(body);
            return container;
        }

        // Draw the rule's own fields; a PropertyField on the property itself would recurse into this drawer.
        private static void BuildChildren(VisualElement body, SerializedProperty property)
        {
            body.Clear();
            SerializedProperty child = property.Copy();
            SerializedProperty end = property.GetEndProperty();
            for (bool enter = true; child.NextVisible(enter) && !SerializedProperty.EqualContents(child, end); enter = false)
            {
                var field = new PropertyField(child.Copy());
                field.BindProperty(child.Copy());
                body.Add(field);
            }
        }

        private static int CurrentIndex(SerializedProperty property, List<Type> ruleTypes)
        {
            object value = property.managedReferenceValue;
            if (value == null)
                return 0;

            int index = ruleTypes.IndexOf(value.GetType());
            return index < 0 ? 0 : index + 1;
        }
    }
}
