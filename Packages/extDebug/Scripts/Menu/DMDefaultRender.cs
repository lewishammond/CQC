/* Copyright (c) 2024 dr. ext (Vladimir Sigalkin) */

using UnityEngine;

using System;
using System.Text;
using System.Collections.Generic;

namespace extDebug.Menu
{
	internal class DMDefaultRender : IDMRender, IDMRender_OnGUI
	{
		#region Static Private Vars

		private static GUISkin _skin = Resources.Load<GUISkin>("extDebug/Skins/Default Skin");

		#endregion

		#region Private Vars

		private readonly StringBuilder _builder = new StringBuilder();

		private GUIStyle _labelStyle;

		private string _text;

		#endregion

		#region IDMRender Methods

		void IDMRender.Repaint(IDMBranch itemsContainer, IReadOnlyList<DMItem> items)
		{
			const string kPrefix = " ";
			const string kPrefix_Selected = ">";
			const string kSpace = "  ";
			const char kHorizontalChar = '─';
			
			CalculateLengths(itemsContainer, items, kSpace.Length, 
				out var fullLength, 
				out var maxNameLength, 
				out var maxValueLength, 
				out var maxDescriptionLength);

			var order = -1;
			var lineLength = fullLength + kPrefix.Length;
			
			var pageInfo = string.Empty;
			var hasPage = itemsContainer.PageSize > 0;
			if (hasPage)
			{
				pageInfo = $"{itemsContainer.PageStart}-{itemsContainer.PageEnd} of {itemsContainer.ItemsCount}";
				lineLength = Mathf.Max(pageInfo.Length, lineLength);
				items = itemsContainer.GetPageItems();
			}
			
			var lineEmpty = new string(kHorizontalChar, lineLength);

			// header
			_builder.Clear();
			_builder.AppendFormat($"{kPrefix}<color=#{ColorUtility.ToHtmlStringRGB(itemsContainer.NameColor)}>{{0,{-fullLength}}}</color>\n", itemsContainer.Name);
			_builder.AppendLine(lineEmpty);
			
			// items
			for (var i = 0; i < items.Count; i++)
			{
				var item = items[i];
				var selected = item == itemsContainer.Current;
				var prefix = selected ? kPrefix_Selected : kPrefix;
				var alpha = item.IsEnabled() ? (selected ? 1 : 0.75f) : 0.50f;

				// items separator
				if (order >= 0 && Math.Abs(order - item.Order) > 1)
					_builder.AppendLine(lineEmpty);

				order = item.Order;

				var name = item.Name;
				var value = item.Value;
				var description = item.Description;

				if (item is IDMBranch)
					name += "...";

                // little hack
                if (itemsContainer is DMLogs)
                    maxValueLength = 0;

				_builder.AppendFormat($"{prefix}<color=#{ColorUtility.ToHtmlStringRGB(item.NameColor * alpha)}>{{0,{-maxNameLength}}}</color>", name);
				_builder.AppendFormat($"{kSpace}<color=#{ColorUtility.ToHtmlStringRGB(item.ValueColor * alpha)}>{{0,{maxValueLength}}}</color>", value);
				_builder.AppendFormat($"{kSpace}<color=#{ColorUtility.ToHtmlStringRGB(item.DescriptionColor * alpha)}>{{0,{-maxDescriptionLength}}}</color>", description);
				_builder.Append('\n');
			}

			if (hasPage)
			{
				_builder.AppendFormat( new string(kHorizontalChar, Mathf.Max(0, lineLength - pageInfo.Length - 1)) + " {0}", pageInfo);
			}
			else
			{
				_builder.Remove(_builder.Length - 1, 1);
			}
			
			_text = _builder.ToString();
		}

		void IDMRender_OnGUI.OnGUI(bool isVisible)
		{
			if (!isVisible)
				return;

			if (_skin == null)
				_skin = Resources.Load<GUISkin>("extDebug/Skins/Default Skin");
			
			GUI.skin = _skin;
			_labelStyle ??= new GUIStyle(GUI.skin.label)
			{
				wordWrap = false
			};

			var lines = _text.Split('\n');
			var contentWidth = 0f;
			foreach (var line in lines)
				contentWidth = Mathf.Max(contentWidth, _labelStyle.CalcSize(new GUIContent(line.TrimEnd('\r'))).x);

			var contentHeight = _labelStyle.CalcHeight(new GUIContent("Ag"), contentWidth) * lines.Length;
			var textSize = new Vector2(contentWidth + 10f, contentHeight + 10f);
			var scale = Mathf.Min(1f,
				(Screen.width - 40f) / textSize.x,
				(Screen.height - 40f) / textSize.y);

			if (scale <= 0f)
				return;

			var previousMatrix = GUI.matrix;
			GUI.matrix = Matrix4x4.TRS(new Vector3(20f, 20f, 0f), Quaternion.identity, Vector3.one * scale);
			var rect = new Rect(0f, 0f, textSize.x, textSize.y);

			GUI.Box(rect, GUIContent.none);
			rect.x += 5f;
			rect.width -= 10f;
			rect.y += 5f;
			rect.height -= 10f;
			GUI.Label(rect, _text, _labelStyle);
			GUI.matrix = previousMatrix;
		}

		#endregion

		#region Private Methods

		private void CalculateLengths(IDMBranch itemsContainer, IReadOnlyList<DMItem> items, int spaceLength, out int fullLength, out int maxNameLength, out int maxValueLength, out int maxDescriptionLength)
		{
			maxNameLength = 0;
			maxValueLength = 0;
			maxDescriptionLength = 0;
			fullLength = itemsContainer.Name.Length;

			for (var i = 0; i < items.Count; i++)
			{
				var item = items[i];
				var nameLength = item.Name.Length;
				var valueLength = item.Value.Length;
				var descriptionLength = item.Description.Length;

				if (item is IDMBranch)
					nameLength += 3;

				maxNameLength = Math.Max(maxNameLength, nameLength);
				maxValueLength = Math.Max(maxValueLength, valueLength);
				maxDescriptionLength = Math.Max(maxDescriptionLength, descriptionLength);
			}

			
			fullLength = Math.Max(fullLength, maxNameLength + spaceLength + maxValueLength + spaceLength + maxDescriptionLength);
		}

		#endregion
	}
}
