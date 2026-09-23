using System;
using UnityEngine;

namespace Unity.GamepadSimulator.Editor
{
    [Serializable]
    public struct ControlValue
    {
        public string path;
        public Vector2 value;
    }
}
