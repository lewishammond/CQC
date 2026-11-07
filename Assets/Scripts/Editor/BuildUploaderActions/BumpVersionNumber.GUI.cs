using UnityEditor;
using UnityEngine;

namespace Wireframe
{
    public partial class BumpVersionNumber
    {
        public override void OnGUICollapsed(ref bool isDirty, float maxWidth)
        {
            DrawPart(ref isDirty, GUILayout.MaxWidth(maxWidth));
            EditorGUILayout.LabelField("Next version", NextVersionLabel(), GUILayout.MaxWidth(maxWidth));
        }

        public override void OnGUIExpanded(ref bool isDirty)
        {
            DrawPart(ref isDirty);
            EditorGUILayout.LabelField("Current version", PlayerSettings.bundleVersion);
            EditorGUILayout.LabelField("Next version", NextVersionLabel());
        }

        private string NextVersionLabel()
        {
            return TryBump(PlayerSettings.bundleVersion, m_part, out string next) ? next : "Invalid current version";
        }

        private void DrawPart(ref bool isDirty, params GUILayoutOption[] options)
        {
            var next = (VersionPart)EditorGUILayout.EnumPopup("Part", m_part, options);
            if (next != m_part)
            {
                m_part = next;
                isDirty = true;
            }
        }
    }
}
