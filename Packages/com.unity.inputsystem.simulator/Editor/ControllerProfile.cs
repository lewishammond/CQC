using System;
using System.Collections.Generic;
using UnityEngine;

namespace Unity.GamepadSimulator.Editor
{
    public enum WidgetKind
    {
        Button,
        Stick,
        Trigger
    }

    public enum WidgetShape
    {
        Circle,
        Pill,
        RoundedRect
    }

    public enum WidgetGlyph
    {
        None,
        Cross,
        Circle,
        Square,
        Triangle,
        ArrowUp,
        ArrowDown,
        ArrowLeft,
        ArrowRight,
        Plus,
        Minus,
        Menu,
        View,
        Home,
        Capture
    }

    public class WidgetDefinition
    {
        public WidgetKind kind;
        public string path;
        public string pressPath;
        public string label;
        public WidgetShape shape;
        public WidgetGlyph glyph;
        public Vector2 center;
        public Vector2 size;
        public Color color;
        public Color labelColor;
    }

    // Widget centers are fractions of the stage width and height. Sizes are fractions of the stage width.
    public class ControllerProfile
    {
        public const float Aspect = 1.5f;

        public ControllerType type;
        public Color bodyColor;
        public Color bodyAccentColor;
        public Color outlineColor;
        public Vector2 dpadCenter;
        public bool dpadPlate;
        public readonly List<WidgetDefinition> widgets = new List<WidgetDefinition>();

        static readonly Color k_Light = new Color(0.86f, 0.86f, 0.88f);
        static readonly Color k_Mid = new Color(0.55f, 0.56f, 0.6f);
        static readonly Color k_Dark = new Color(0.2f, 0.2f, 0.22f);
        static readonly Color k_Darker = new Color(0.12f, 0.12f, 0.13f);
        static readonly Color k_PsGlyph = new Color(0.25f, 0.25f, 0.28f);

        static readonly Color[] k_SlotColors =
        {
            new Color(0.2f, 0.35f, 0.95f),
            new Color(0.9f, 0.2f, 0.25f),
            new Color(0.2f, 0.75f, 0.3f),
            new Color(0.9f, 0.3f, 0.75f),
            new Color(0.95f, 0.55f, 0.1f),
            new Color(0.1f, 0.8f, 0.85f),
            new Color(0.95f, 0.85f, 0.15f),
            new Color(0.6f, 0.3f, 0.9f),
            new Color(0.65f, 0.9f, 0.2f)
        };

        static readonly Dictionary<ControllerType, ControllerProfile> s_Profiles = new Dictionary<ControllerType, ControllerProfile>();

        public static Color GetSlotColor(int index) => k_SlotColors[index % k_SlotColors.Length];

        public static ControllerProfile Get(ControllerType type)
        {
            if (!s_Profiles.TryGetValue(type, out var profile))
            {
                profile = Create(type);
                s_Profiles[type] = profile;
            }
            return profile;
        }

        static ControllerProfile Create(ControllerType type)
        {
            switch (type)
            {
                case ControllerType.DualSense:
                    return CreateDualSense();
                case ControllerType.Xbox:
                    return CreateXbox();
                case ControllerType.SwitchPro:
                    return CreateSwitchPro();
                default:
                    throw new ArgumentOutOfRangeException(nameof(type), type, null);
            }
        }

        static ControllerProfile CreateDualSense()
        {
            var profile = new ControllerProfile { type = ControllerType.DualSense, bodyColor = k_Light, bodyAccentColor = k_Dark, outlineColor = k_Mid };
            profile.AddShoulders(k_Dark, Color.white, "L1", "R1", "L2", "R2");
            profile.AddDpad(new Vector2(0.21f, 0.42f), k_Light, k_PsGlyph);
            profile.AddFaceButtons(new Vector2(0.79f, 0.42f),
                Glyph("buttonNorth", WidgetGlyph.Triangle),
                Glyph("buttonSouth", WidgetGlyph.Cross),
                Glyph("buttonWest", WidgetGlyph.Square),
                Glyph("buttonEast", WidgetGlyph.Circle));
            profile.AddButton("touchpadButton", "", WidgetShape.RoundedRect, new Vector2(0.5f, 0.35f), new Vector2(0.26f, 0.15f), k_Light, k_PsGlyph);
            profile.AddButton("select", "", WidgetShape.Pill, new Vector2(0.325f, 0.28f), new Vector2(0.022f, 0.04f), k_Light, k_PsGlyph);
            profile.AddButton("start", "", WidgetShape.Pill, new Vector2(0.675f, 0.28f), new Vector2(0.022f, 0.04f), k_Light, k_PsGlyph);
            profile.AddButton("systemButton", "PS", WidgetShape.Circle, new Vector2(0.5f, 0.6f), new Vector2(0.045f, 0.045f), k_Darker, Color.white);
            profile.AddButton("micButton", "", WidgetShape.Pill, new Vector2(0.5f, 0.68f), new Vector2(0.045f, 0.014f), k_Darker, Color.white);
            profile.AddSticks(new Vector2(0.37f, 0.62f), new Vector2(0.63f, 0.62f), k_Darker);
            return profile;
        }

        static ControllerProfile CreateXbox()
        {
            var profile = new ControllerProfile { type = ControllerType.Xbox, bodyColor = new Color(0.33f, 0.34f, 0.36f), bodyAccentColor = k_Dark, outlineColor = new Color(0.5f, 0.51f, 0.55f), dpadPlate = true };
            profile.AddShoulders(k_Darker, Color.white, "LB", "RB", "LT", "RT");
            profile.AddSticks(new Vector2(0.24f, 0.42f), new Vector2(0.63f, 0.62f), k_Darker);
            profile.AddDpad(new Vector2(0.37f, 0.62f), k_Dark, Color.white);
            profile.AddFaceButtons(new Vector2(0.77f, 0.42f),
                Letter("buttonNorth", "Y", new Color(0.95f, 0.75f, 0.1f)),
                Letter("buttonSouth", "A", new Color(0.3f, 0.75f, 0.2f)),
                Letter("buttonWest", "X", new Color(0.2f, 0.45f, 0.9f)),
                Letter("buttonEast", "B", new Color(0.85f, 0.2f, 0.2f)));
            profile.AddButton("select", WidgetGlyph.View, WidgetShape.Circle, new Vector2(0.42f, 0.42f), new Vector2(0.036f, 0.036f), k_Darker, Color.white);
            profile.AddButton("start", WidgetGlyph.Menu, WidgetShape.Circle, new Vector2(0.58f, 0.42f), new Vector2(0.036f, 0.036f), k_Darker, Color.white);
            return profile;
        }

        static ControllerProfile CreateSwitchPro()
        {
            var profile = new ControllerProfile { type = ControllerType.SwitchPro, bodyColor = new Color(0.29f, 0.29f, 0.32f), bodyAccentColor = k_Dark, outlineColor = new Color(0.48f, 0.48f, 0.52f), dpadPlate = true };
            profile.AddShoulders(k_Darker, Color.white, "L", "R", "ZL", "ZR");
            profile.AddSticks(new Vector2(0.24f, 0.42f), new Vector2(0.63f, 0.62f), k_Darker);
            profile.AddDpad(new Vector2(0.37f, 0.62f), k_Dark, Color.white);
            profile.AddFaceButtons(new Vector2(0.77f, 0.42f),
                Letter("buttonNorth", "X", Color.white),
                Letter("buttonSouth", "B", Color.white),
                Letter("buttonWest", "Y", Color.white),
                Letter("buttonEast", "A", Color.white));
            profile.AddButton("select", WidgetGlyph.Minus, WidgetShape.Circle, new Vector2(0.4f, 0.3f), new Vector2(0.032f, 0.032f), k_Darker, Color.white);
            profile.AddButton("start", WidgetGlyph.Plus, WidgetShape.Circle, new Vector2(0.6f, 0.3f), new Vector2(0.032f, 0.032f), k_Darker, Color.white);
            profile.AddButton("capture", WidgetGlyph.Capture, WidgetShape.RoundedRect, new Vector2(0.44f, 0.41f), new Vector2(0.032f, 0.032f), k_Darker, Color.white);
            profile.AddButton("home", WidgetGlyph.Home, WidgetShape.Circle, new Vector2(0.56f, 0.41f), new Vector2(0.038f, 0.038f), new Color(0.45f, 0.46f, 0.5f), Color.white);
            return profile;
        }

        static WidgetDefinition Glyph(string path, WidgetGlyph glyph) =>
            new WidgetDefinition { path = path, glyph = glyph, label = "", color = k_Light, labelColor = k_PsGlyph };

        static WidgetDefinition Letter(string path, string label, Color labelColor) =>
            new WidgetDefinition { path = path, label = label, color = k_Darker, labelColor = labelColor };

        void AddButton(string path, WidgetGlyph glyph, WidgetShape shape, Vector2 center, Vector2 size, Color color, Color labelColor)
        {
            AddButton(path, "", shape, center, size, color, labelColor);
            widgets[widgets.Count - 1].glyph = glyph;
        }

        void AddButton(string path, string label, WidgetShape shape, Vector2 center, Vector2 size, Color color, Color labelColor)
        {
            widgets.Add(new WidgetDefinition
            {
                kind = WidgetKind.Button,
                path = path,
                label = label,
                shape = shape,
                center = center,
                size = size,
                color = color,
                labelColor = labelColor
            });
        }

        void AddShoulders(Color color, Color labelColor, string leftShoulder, string rightShoulder, string leftTrigger, string rightTrigger)
        {
            AddButton("leftShoulder", leftShoulder, WidgetShape.Pill, new Vector2(0.21f, 0.2f), new Vector2(0.13f, 0.04f), color, labelColor);
            AddButton("rightShoulder", rightShoulder, WidgetShape.Pill, new Vector2(0.79f, 0.2f), new Vector2(0.13f, 0.04f), color, labelColor);
            AddTrigger("leftTrigger", leftTrigger, new Vector2(0.21f, 0.075f), color, labelColor);
            AddTrigger("rightTrigger", rightTrigger, new Vector2(0.79f, 0.075f), color, labelColor);
        }

        void AddTrigger(string path, string label, Vector2 center, Color color, Color labelColor)
        {
            widgets.Add(new WidgetDefinition
            {
                kind = WidgetKind.Trigger,
                path = path,
                label = label,
                shape = WidgetShape.RoundedRect,
                center = center,
                size = new Vector2(0.08f, 0.07f),
                color = color,
                labelColor = labelColor
            });
        }

        void AddDpad(Vector2 center, Color color, Color labelColor)
        {
            const float offset = 0.045f;
            var size = new Vector2(0.045f, 0.045f);
            dpadCenter = center;
            AddButton("dpad/up", WidgetGlyph.ArrowUp, WidgetShape.RoundedRect, center + new Vector2(0f, -offset * Aspect), size, color, labelColor);
            AddButton("dpad/down", WidgetGlyph.ArrowDown, WidgetShape.RoundedRect, center + new Vector2(0f, offset * Aspect), size, color, labelColor);
            AddButton("dpad/left", WidgetGlyph.ArrowLeft, WidgetShape.RoundedRect, center + new Vector2(-offset, 0f), size, color, labelColor);
            AddButton("dpad/right", WidgetGlyph.ArrowRight, WidgetShape.RoundedRect, center + new Vector2(offset, 0f), size, color, labelColor);
        }

        void AddFaceButtons(Vector2 center, WidgetDefinition north, WidgetDefinition south, WidgetDefinition west, WidgetDefinition east)
        {
            const float offset = 0.055f;
            Place(north, center + new Vector2(0f, -offset * Aspect));
            Place(south, center + new Vector2(0f, offset * Aspect));
            Place(west, center + new Vector2(-offset, 0f));
            Place(east, center + new Vector2(offset, 0f));
        }

        void Place(WidgetDefinition definition, Vector2 center)
        {
            definition.kind = WidgetKind.Button;
            definition.shape = WidgetShape.Circle;
            definition.center = center;
            definition.size = new Vector2(0.05f, 0.05f);
            widgets.Add(definition);
        }

        void AddSticks(Vector2 left, Vector2 right, Color color)
        {
            widgets.Add(Stick("leftStick", "leftStickPress", left, color));
            widgets.Add(Stick("rightStick", "rightStickPress", right, color));
        }

        static WidgetDefinition Stick(string path, string pressPath, Vector2 center, Color color) =>
            new WidgetDefinition
            {
                kind = WidgetKind.Stick,
                path = path,
                pressPath = pressPath,
                label = "",
                shape = WidgetShape.Circle,
                center = center,
                size = new Vector2(0.12f, 0.12f),
                color = color,
                labelColor = Color.white
            };
    }
}
