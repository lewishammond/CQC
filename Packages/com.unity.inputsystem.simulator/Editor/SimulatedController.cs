using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Unity.GamepadSimulator.Editor
{
    [Serializable]
    public class SimulatedController
    {
        [SerializeField] int m_Index;
        [SerializeField] ControllerType m_Type;
        [SerializeField] bool m_Connected;
        [SerializeField] int m_DeviceId = InputDevice.InvalidDeviceId;
        [SerializeField] List<ControlValue> m_Values = new List<ControlValue>();

        public SimulatedController(int index, ControllerType type = ControllerType.DualSense)
        {
            m_Index = index;
            m_Type = type;
        }

        public int index => m_Index;
        public ControllerType type => m_Type;
        public bool connected => m_Connected;
        public IReadOnlyList<ControlValue> values => m_Values;

        public InputDevice device
        {
            get
            {
                var found = InputSystem.GetDeviceById(m_DeviceId);
                return found is ISimulatedDevice && found.added ? found : null;
            }
        }

        public string deviceName => $"Simulated {m_Type.GetDisplayName()} {m_Index + 1}";

        public void Connect()
        {
            if (device != null)
                return;

            var added = InputSystem.AddDevice(m_Type.GetDeviceType().Name, deviceName);
            m_DeviceId = added.deviceId;
            m_Connected = true;
            SendState();
        }

        public void Disconnect()
        {
            var current = device;
            if (current != null)
                InputSystem.RemoveDevice(current);

            m_DeviceId = InputDevice.InvalidDeviceId;
            m_Connected = false;
        }

        public void SetType(ControllerType newType)
        {
            if (newType == m_Type)
                return;

            var reconnect = m_Connected;
            Disconnect();
            m_Type = newType;
            m_Values.Clear();
            if (reconnect)
                Connect();
        }

        public Vector2 GetValue(string path)
        {
            foreach (var entry in m_Values)
            {
                if (entry.path == path)
                    return entry.value;
            }
            return Vector2.zero;
        }

        public void SetValue(string path, float value) => SetValue(path, new Vector2(value, 0f));

        public void SetValue(string path, Vector2 value)
        {
            var i = m_Values.FindIndex(entry => entry.path == path);
            if (i >= 0)
                m_Values[i] = new ControlValue { path = path, value = value };
            else
                m_Values.Add(new ControlValue { path = path, value = value });

            SendState();
        }

        public void ReleaseAll()
        {
            m_Values.Clear();
            SendState();
        }

        // After a domain reload the Input System can restore, drop, or replace the device, so match it again by ID.
        public void Restore()
        {
            if (!m_Connected || device != null)
                return;

            m_Connected = false;
            Connect();
        }

        public bool Owns(InputDevice candidate) => candidate != null && candidate.deviceId == m_DeviceId;

        void SendState()
        {
            var current = device;
            if (current != null)
                StateEventWriter.Send(current, m_Values);
        }
    }
}
