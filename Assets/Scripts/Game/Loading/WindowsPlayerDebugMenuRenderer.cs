#if !UNITY_EDITOR && UNITY_STANDALONE_WIN && EXT_DEBUG_ENABLE
using System;
using System.Collections.Generic;
using System.Text;
using extDebug.Menu;
using UnityEngine;

namespace CQC.Game.Loading
{
    /// <summary>
    /// Keeps extDebug's IMGUI menu inside the player viewport.
    ///
    /// The package's default renderer measures the complete multi-line label with
    /// GUIStyle.CalcSize. That measurement is not reliable for a wrapped label in
    /// a Windows player, where the resulting rect can be larger than the window.
    /// </summary>
    internal sealed class WindowsPlayerDebugMenuRenderer : IDMRender, IDMRender_OnGUI
    {
        private const float Margin = 20f;
        private const float Padding = 10f;

        private readonly StringBuilder m_Builder = new();
        private string m_Text = string.Empty;
        private GUIStyle m_LabelStyle;
        private GUIStyle m_BoxStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Install()
        {
            DM.Render = new WindowsPlayerDebugMenuRenderer();
        }

        public void Repaint(IDMBranch itemsContainer, IReadOnlyList<DMItem> items)
        {
            const string prefix = " ";
            const string selectedPrefix = ">";
            const string space = "  ";
            const char horizontalChar = '─';

            CalculateLengths(itemsContainer, items, space.Length,
                out var fullLength,
                out var maxNameLength,
                out var maxValueLength,
                out var maxDescriptionLength);

            var lineLength = fullLength + prefix.Length;
            var pageInfo = string.Empty;
            var hasPage = itemsContainer.PageSize > 0;
            if (hasPage)
            {
                pageInfo = $"{itemsContainer.PageStart}-{itemsContainer.PageEnd} of {itemsContainer.ItemsCount}";
                lineLength = Mathf.Max(pageInfo.Length, lineLength);
            }

            var lineEmpty = new string(horizontalChar, lineLength);
            m_Builder.Clear();
            m_Builder.Append(prefix);
            m_Builder.Append($"<color=#{ColorUtility.ToHtmlStringRGB(itemsContainer.NameColor)}>");
            m_Builder.Append(itemsContainer.Name.PadRight(fullLength));
            m_Builder.Append("</color>\n");
            m_Builder.Append(lineEmpty);
            m_Builder.Append('\n');

            var order = -1;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (order >= 0 && Math.Abs(order - item.Order) > 1)
                {
                    m_Builder.Append(lineEmpty);
                    m_Builder.Append('\n');
                }

                order = item.Order;
                var selected = item == itemsContainer.Current;
                var alpha = item.IsEnabled() ? (selected ? 1f : 0.75f) : 0.5f;
                var name = item.Name + (item is IDMBranch ? "..." : string.Empty);

                if (itemsContainer is DMLogs)
                    maxValueLength = 0;

                m_Builder.Append(selected ? selectedPrefix : prefix);
                AppendField(item.NameColor * alpha, name, maxNameLength, false);
                m_Builder.Append(space);
                AppendField(item.ValueColor * alpha, item.Value, maxValueLength, true);
                m_Builder.Append(space);
                AppendField(item.DescriptionColor * alpha, item.Description, maxDescriptionLength, false);
                m_Builder.Append('\n');
            }

            if (hasPage)
            {
                m_Builder.Append(new string(horizontalChar, Mathf.Max(0, lineLength - pageInfo.Length - 1)));
                m_Builder.Append(' ');
                m_Builder.Append(pageInfo);
            }
            else if (m_Builder.Length > 0)
            {
                m_Builder.Length--;
            }

            m_Text = m_Builder.ToString();
        }

        public void OnGUI(bool isVisible)
        {
            if (!isVisible || string.IsNullOrEmpty(m_Text))
                return;

            EnsureStyles();

            var lines = m_Text.Split('\n');
            var contentWidth = 0f;
            foreach (var line in lines)
                contentWidth = Mathf.Max(contentWidth, m_LabelStyle.CalcSize(new GUIContent(line)).x);

            var lineHeight = m_LabelStyle.CalcHeight(new GUIContent("Ag"), contentWidth);
            var contentHeight = lineHeight * lines.Length;
            var width = contentWidth + Padding * 2f;
            var height = contentHeight + Padding * 2f;
            var scale = Mathf.Min(1f,
                (Screen.width - Margin * 2f) / width,
                (Screen.height - Margin * 2f) / height);

            if (scale <= 0f)
                return;

            var previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(Margin, Margin, 0f), Quaternion.identity, Vector3.one * scale);
            var rect = new Rect(0f, 0f, width, height);
            GUI.Box(rect, GUIContent.none, m_BoxStyle);
            GUI.Label(new Rect(Padding, Padding, contentWidth, contentHeight), m_Text, m_LabelStyle);
            GUI.matrix = previousMatrix;
        }

        private void AppendField(Color color, string value, int width, bool rightAligned)
        {
            var tag = $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>";
            m_Builder.Append(tag);
            m_Builder.Append(rightAligned ? value.PadLeft(width) : value.PadRight(width));
            m_Builder.Append("</color>");
        }

        private void EnsureStyles()
        {
            if (m_LabelStyle != null)
                return;

            var skin = Resources.Load<GUISkin>("extDebug/Skins/Default Skin");
            GUI.skin = skin;
            m_LabelStyle = new GUIStyle(GUI.skin.label)
            {
                wordWrap = false,
                clipping = TextClipping.Clip
            };
            m_BoxStyle = new GUIStyle(GUI.skin.box);
        }

        private static void CalculateLengths(IDMBranch itemsContainer, IReadOnlyList<DMItem> items, int spaceLength,
            out int fullLength, out int maxNameLength, out int maxValueLength, out int maxDescriptionLength)
        {
            maxNameLength = 0;
            maxValueLength = 0;
            maxDescriptionLength = 0;
            fullLength = itemsContainer.Name.Length;

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var nameLength = item.Name.Length + (item is IDMBranch ? 3 : 0);
                maxNameLength = Math.Max(maxNameLength, nameLength);
                maxValueLength = Math.Max(maxValueLength, item.Value.Length);
                maxDescriptionLength = Math.Max(maxDescriptionLength, item.Description.Length);
            }

            fullLength = Math.Max(fullLength,
                maxNameLength + spaceLength + maxValueLength + spaceLength + maxDescriptionLength);
        }
    }
}
#endif
