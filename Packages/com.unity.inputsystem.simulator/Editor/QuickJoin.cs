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
                InputSystem.onAfterUpdate += ScheduleRelease;
            return s_Pending.Count;
        }

        // Queuing the release from onAfterUpdate lands it in the same update it was queued in on some runtimes
        // (e.g. the test runtime), losing the release event entirely. Deferring one more step, to the start of the
        // next update, guarantees the release is queued before that update processes its events.
        static void ScheduleRelease()
        {
            InputSystem.onAfterUpdate -= ScheduleRelease;
            InputSystem.onBeforeUpdate += Release;
        }

        static void Release()
        {
            InputSystem.onBeforeUpdate -= Release;

            foreach (var controller in s_Pending)
                controller.SetValue(k_JoinButton, 0f);
            s_Pending.Clear();
        }
    }
}
