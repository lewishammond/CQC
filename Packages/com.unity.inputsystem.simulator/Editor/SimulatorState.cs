using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Unity.GamepadSimulator.Editor
{
    public class SimulatorState : ScriptableSingleton<SimulatorState>
    {
        public const int SlotCount = 9;

        [SerializeField] SimulatedController[] m_Controllers;
        [SerializeField] int m_SelectedIndex;

        public SimulatedController[] controllers
        {
            get
            {
                if (m_Controllers == null || m_Controllers.Length != SlotCount)
                {
                    // Keep existing slots when the slot count changes so connected devices are not orphaned.
                    var previous = m_Controllers;
                    m_Controllers = Enumerable.Range(0, SlotCount)
                        .Select(i => previous != null && i < previous.Length ? previous[i] : new SimulatedController(i))
                        .ToArray();
                }
                return m_Controllers;
            }
        }

        public int selectedIndex
        {
            get => m_SelectedIndex;
            set => m_SelectedIndex = Mathf.Clamp(value, 0, SlotCount - 1);
        }

        public SimulatedController selected => controllers[m_SelectedIndex];

        public void RestoreDevices()
        {
            foreach (var controller in controllers)
                controller.Restore();

            var orphans = InputSystem.devices
                .Where(d => d is ISimulatedDevice && !controllers.Any(c => c.Owns(d)))
                .ToList();
            foreach (var orphan in orphans)
                InputSystem.RemoveDevice(orphan);
        }

        public void OnDeviceRemoved(InputDevice removed)
        {
            foreach (var controller in controllers)
            {
                if (controller.Owns(removed))
                    controller.Disconnect();
            }
        }
    }
}
