using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Unity.GamepadSimulator.Editor
{
    public class SimulatorWindow : EditorWindow
    {
        const string k_StyleSheetPath = "Packages/com.unity.inputsystem.simulator/Editor/SimulatorWindow.uss";

        readonly List<ControllerThumbnail> m_Thumbnails = new List<ControllerThumbnail>();
        readonly List<WidgetElement> m_Widgets = new List<WidgetElement>();

        PopupField<ControllerType> m_TypeField;
        Button m_ConnectButton;
        Label m_DeviceLabel;
        VisualElement m_StageHost;
        VisualElement m_Stage;
        ControllerBodyElement m_Body;

        static SimulatorState state => SimulatorState.instance;

        [MenuItem("Window/Input Simulator")]
        public static void Open() => GetWindow<SimulatorWindow>("Input Simulator");

        void OnEnable() => InputSystem.onDeviceChange += OnDeviceChange;

        void OnDisable() => InputSystem.onDeviceChange -= OnDeviceChange;

        void CreateGUI()
        {
            var styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(k_StyleSheetPath);
            if (styleSheet != null)
                rootVisualElement.styleSheets.Add(styleSheet);
            rootVisualElement.AddToClassList("sim-root");

            var thumbnails = new ScrollView(ScrollViewMode.Horizontal);
            thumbnails.AddToClassList("sim-thumbnails");
            foreach (var controller in state.controllers)
            {
                var thumbnail = new ControllerThumbnail(controller, Select);
                m_Thumbnails.Add(thumbnail);
                thumbnails.Add(thumbnail);
            }
            rootVisualElement.Add(thumbnails);

            var toolbar = new VisualElement();
            toolbar.AddToClassList("sim-toolbar");
            var types = new List<ControllerType>((ControllerType[])Enum.GetValues(typeof(ControllerType)));
            m_TypeField = new PopupField<ControllerType>("Type", types, 0, t => t.GetDisplayName(), t => t.GetDisplayName());
            m_TypeField.AddToClassList("sim-type-field");
            m_TypeField.RegisterValueChangedCallback(evt => ChangeType(evt.newValue));
            m_ConnectButton = new Button(ToggleConnection);
            m_DeviceLabel = new Label();
            m_DeviceLabel.AddToClassList("sim-device-label");
            toolbar.Add(m_TypeField);
            toolbar.Add(m_ConnectButton);
            toolbar.Add(new Button(() => { state.selected.ReleaseAll(); RebuildStage(); }) { text = "Release All" });
            toolbar.Add(m_DeviceLabel);
            rootVisualElement.Add(toolbar);

            m_StageHost = new VisualElement();
            m_StageHost.AddToClassList("sim-stage-host");
            m_StageHost.RegisterCallback<GeometryChangedEvent>(_ => FitStage());
            m_Stage = new VisualElement();
            m_Stage.AddToClassList("sim-stage");
            m_Body = new ControllerBodyElement(false);
            m_Body.AddToClassList("sim-stage-body");
            m_Stage.Add(m_Body);
            m_StageHost.Add(m_Stage);
            rootVisualElement.Add(m_StageHost);

            RebuildStage();
        }

        void Select(int index)
        {
            state.selectedIndex = index;
            RebuildStage();
        }

        void ChangeType(ControllerType type)
        {
            state.selected.SetType(type);
            RebuildStage();
        }

        void ToggleConnection()
        {
            var controller = state.selected;
            if (controller.device != null)
                controller.Disconnect();
            else
                controller.Connect();
            RebuildStage();
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is ISimulatedDevice && m_Stage != null)
                RebuildStage();
        }

        void RebuildStage()
        {
            var controller = state.selected;
            var device = controller.device;
            var profile = ControllerProfile.Get(controller.type);

            for (var i = 0; i < m_Thumbnails.Count; i++)
                m_Thumbnails[i].Refresh(i == state.selectedIndex);

            m_TypeField.SetValueWithoutNotify(controller.type);
            m_ConnectButton.text = device != null ? "Disconnect" : "Connect";
            m_DeviceLabel.text = device != null
                ? $"{device.name}  (ID {device.deviceId}, layout {device.layout})"
                : $"Controller {controller.index + 1} is not connected";

            foreach (var widget in m_Widgets)
                widget.RemoveFromHierarchy();
            m_Widgets.Clear();

            m_Body.SetProfile(profile, ControllerProfile.GetSlotColor(controller.index));
            foreach (var definition in profile.widgets)
            {
                if (device != null && device.TryGetChildControl(definition.path) == null)
                    continue;

                var widget = CreateWidget(definition, controller);
                m_Widgets.Add(widget);
                m_Stage.Add(widget);
            }
            m_Stage.SetEnabled(device != null);
        }

        static WidgetElement CreateWidget(WidgetDefinition definition, SimulatedController controller)
        {
            switch (definition.kind)
            {
                case WidgetKind.Stick:
                    return new StickWidget(definition, controller);
                case WidgetKind.Trigger:
                    return new TriggerWidget(definition, controller);
                default:
                    return new ButtonWidget(definition, controller);
            }
        }

        void FitStage()
        {
            var available = m_StageHost.contentRect.size;
            var width = Mathf.Min(available.x, available.y * ControllerProfile.Aspect);
            m_Stage.style.width = width;
            m_Stage.style.height = width / ControllerProfile.Aspect;
            m_Stage.style.fontSize = Mathf.Clamp(width * 0.022f, 7f, 16f);
        }
    }
}
