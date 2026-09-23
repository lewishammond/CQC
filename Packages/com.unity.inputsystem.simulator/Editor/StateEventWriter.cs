using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace Unity.GamepadSimulator.Editor
{
    public static class StateEventWriter
    {
        const int k_HatNull = 8;

        public static void Send(InputDevice device, IReadOnlyList<ControlValue> values)
        {
            using (StateEvent.From(device, out var eventPtr))
            {
                DpadControl hatDpad = null;
                foreach (var entry in values)
                {
                    var control = device.TryGetChildControl(entry.path);
                    switch (control)
                    {
                        case DiscreteButtonControl discrete when discrete.parent is DpadControl dpad:
                            hatDpad = dpad;
                            break;
                        case Vector2Control vector:
                            vector.WriteValueIntoEvent(entry.value, eventPtr);
                            break;
                        case InputControl<float> scalar:
                            scalar.WriteValueIntoEvent(entry.value.x, eventPtr);
                            break;
                    }
                }

                if (hatDpad != null)
                    WriteHat(hatDpad, values, eventPtr);

                InputSystem.QueueEvent(eventPtr);
            }
        }

        public static int GetHatValue(bool up, bool right, bool down, bool left)
        {
            var x = (right ? 1 : 0) - (left ? 1 : 0);
            var y = (up ? 1 : 0) - (down ? 1 : 0);
            switch ((x, y))
            {
                case (0, 1): return 0;
                case (1, 1): return 1;
                case (1, 0): return 2;
                case (1, -1): return 3;
                case (0, -1): return 4;
                case (-1, -1): return 5;
                case (-1, 0): return 6;
                case (-1, 1): return 7;
                default: return k_HatNull;
            }
        }

        static unsafe void WriteHat(DpadControl dpad, IReadOnlyList<ControlValue> values, InputEventPtr eventPtr)
        {
            var hat = GetHatValue(
                IsPressed(dpad.up, values),
                IsPressed(dpad.right, values),
                IsPressed(dpad.down, values),
                IsPressed(dpad.left, values));

            var block = dpad.stateBlock;
            var bytePtr = (byte*)dpad.GetStatePtrFromStateEvent(eventPtr) + block.byteOffset;
            var mask = ((1 << (int)block.sizeInBits) - 1) << (int)block.bitOffset;
            *bytePtr = (byte)((*bytePtr & ~mask) | ((hat << (int)block.bitOffset) & mask));
        }

        static bool IsPressed(InputControl control, IReadOnlyList<ControlValue> values)
        {
            foreach (var entry in values)
            {
                if (entry.value.x > 0.5f && control.device.TryGetChildControl(entry.path) == control)
                    return true;
            }
            return false;
        }
    }
}
