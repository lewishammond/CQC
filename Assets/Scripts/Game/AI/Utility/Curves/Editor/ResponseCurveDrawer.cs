using System.Reflection;
using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace CQC.Game.AI.Utility.Curves.Editor
{
    /// <summary>
    /// Inspector for <see cref="ResponseCurve"/> fields: the field name, a small chart and a summary. Click the chart to
    /// open the curve editor. Edits go through the serialized property, so Undo, prefab overrides and dirty marking
    /// work as for any other field.
    /// </summary>
    [CustomPropertyDrawer(typeof(ResponseCurve))]
    [CustomPropertyDrawer(typeof(ResponseCurveAxisAttribute))]
    public sealed class ResponseCurveDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var host = new SerializedPropertyCurveHost(property, Axis);

            var root = new VisualElement();
            root.AddToClassList(BaseField<int>.alignedFieldUssClassName);
            var label = new Label(property.displayName) { tooltip = property.tooltip };
            label.style.marginLeft = 3f;
            label.style.marginTop = 2f;
            root.Add(label);

            var view = new ResponseCurveView(compact: true) { tooltip = "Click to edit the curve." };
            view.style.height = 72f;
            view.style.marginLeft = 3f;
            root.Add(view);
            var summary = new Label();
            summary.style.marginLeft = 3f;
            summary.style.fontSize = 10f;
            summary.style.color = Superficial35Palette.TextMuted;
            root.Add(summary);

            void Sync()
            {
                IResponseCurve curve = host.Curve;
                view.Curve = curve;
                view.SetAxis(host.AxisLabel, host.Unit);
                summary.text = curve != null ? curve.Describe(host.Unit) : string.Empty;
            }

            Sync();
            root.TrackPropertyValue(property, _ => Sync());
            view.RegisterCallback<ClickEvent>(_ =>
            {
                if (property.hasMultipleDifferentValues)
                    Debug.LogWarning("The selected objects have different curves; edit them one at a time.");
                else
                    ResponseCurveWindow.Open(host);
            });
            return root;
        }

        // IMGUI inspectors: a summary and an Edit button that opens the same editor.
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var host = new SerializedPropertyCurveHost(property, Axis);
            Rect field = EditorGUI.PrefixLabel(position, label);
            const float ButtonWidth = 48f;
            EditorGUI.LabelField(new Rect(field.x, field.y, field.width - ButtonWidth - 2f, field.height),
                host.Curve?.Describe(host.Unit) ?? "0–1 · Linear, rising");
            if (GUI.Button(new Rect(field.xMax - ButtonWidth, field.y, ButtonWidth, field.height), "Edit"))
                ResponseCurveWindow.Open(host);
        }

        private ResponseCurveAxisAttribute Axis =>
            attribute as ResponseCurveAxisAttribute ?? fieldInfo?.GetCustomAttribute<ResponseCurveAxisAttribute>();
    }

    /// <summary>Edits a <see cref="ResponseCurve"/> through its serialized property, with Undo.</summary>
    public sealed class SerializedPropertyCurveHost : IResponseCurveHost
    {
        private readonly SerializedObject m_Object;
        private readonly string m_Path;
        private readonly ResponseCurveAxisAttribute m_Axis;
        private readonly string m_DisplayName;

        public SerializedPropertyCurveHost(SerializedProperty property, ResponseCurveAxisAttribute axis = null)
        {
            m_Object = property.serializedObject;
            m_Path = property.propertyPath;
            m_Axis = axis;
            m_DisplayName = property.displayName;
        }

        private SerializedProperty CurveProperty
        {
            get
            {
                if (!IsAlive)
                    return null;
                m_Object.Update();
                return m_Object.FindProperty(m_Path)?.FindPropertyRelative("curve");
            }
        }

        public bool IsAlive
        {
            get
            {
                try
                {
                    return m_Object != null && m_Object.targetObject != null;
                }
                catch (System.Exception)
                {
                    return false; // Disposed with its inspector.
                }
            }
        }

        // An empty field shows (and edits from) the straight line it evaluates as.
        public IResponseCurve Curve => CurveProperty is SerializedProperty property
            ? property.managedReferenceValue as IResponseCurve ?? ResponseCurves.Default()
            : null;
        public string AxisLabel
        {
            get
            {
                string label = m_Axis?.Label ?? m_DisplayName;
                return string.IsNullOrEmpty(Unit) ? label : $"{label} ({Unit})";
            }
        }
        public string Unit => m_Axis?.Unit;
        public float? Live => null;

        public void SetCurve(IResponseCurve curve, string action)
        {
            SerializedProperty property = CurveProperty;
            if (property == null)
                return;
            property.managedReferenceValue = curve;
            m_Object.ApplyModifiedProperties();
            Undo.SetCurrentGroupName(action);
        }
    }
}
