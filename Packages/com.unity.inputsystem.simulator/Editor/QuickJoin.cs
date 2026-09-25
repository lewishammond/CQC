using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace Unity.GamepadSimulator.Editor
{
    public static class QuickJoin
    {
        const string k_JoinButton = "buttonSouth";

        static readonly List<SimulatedController> s_Pending = new List<SimulatedController>();

        // Presses the south button (A, Cross) on every connected controller, then releases it after the Input System
        // has processed the presses. Returns the number of controllers pressed.
        public static int Press(IEnumerable<SimulatedController> controllers)
        {
            if (s_Pending.Count > 0)
                return 0;

            foreach (var controller in controllers)
            {
                if (controller.device == null)
                    continue;

                controller.SetValue(k_JoinButton, 1f);
                s_Pending.Add(controller);
            }

            if (s_Pending.Count > 0)
                InputSystem.onAfterUpdate += Release;
            return s_Pending.Count;
        }

        static void Release()
        {
            InputSystem.onAfterUpdate -= Release;

            foreach (var controller in s_Pending)
                controller.SetValue(k_JoinButton, 0f);
            s_Pending.Clear();
        }
    }
}
