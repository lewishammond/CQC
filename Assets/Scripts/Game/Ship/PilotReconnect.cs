using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Gives a pilot their ship back when their pad reconnects. The Input System only "regains" a lost device when
    /// the reconnected pad matches the lost one's description; on Windows a pad that comes back on another XInput
    /// slot (or a Bluetooth pad that re-enumerates) arrives as a brand-new device, so the pilot stays without
    /// controls. Here any new, unpaired gamepad is paired to the first flying pilot still missing a gamepad.
    /// </summary>
    [AddComponentMenu("")]
    [AutoStaticsCleanup]
    public sealed partial class PilotReconnect : MonoBehaviour
    {
        private static PilotReconnect s_Instance;

        // Handled next Update so InputUser's own regain (also on device Added) has run first.
        private readonly List<InputDevice> m_Added = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (s_Instance != null)
                return;
            var root = new GameObject("Pilot Reconnect");
            DontDestroyOnLoad(root);
            s_Instance = root.AddComponent<PilotReconnect>();
        }

        private void OnEnable() => InputSystem.onDeviceChange += OnDeviceChange;

        private void OnDisable()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            m_Added.Clear();
        }

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if ((change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected) && device is Gamepad)
                m_Added.Add(device);
        }

        private void Update()
        {
            if (m_Added.Count == 0)
                return;
            for (int i = 0; i < m_Added.Count; i++)
                TryGiveToPilot(m_Added[i]);
            m_Added.Clear();
        }

        private static void TryGiveToPilot(InputDevice device)
        {
            if (!device.added || InputUser.FindUserPairedToDevice(device).HasValue)
                return;

            var users = InputUser.all;
            for (int i = 0; i < users.Count; i++) {
                var user = users[i];
                if (!ShipInput.IsPiloting(user) || !LostGamepad(user))
                    continue;

                InputUser.PerformPairingWithDevice(device, user);
                // Re-activating the scheme flushes lostDevices once the scheme is satisfied again.
                if (user.controlScheme.HasValue)
                    user.ActivateControlScheme(user.controlScheme.Value);
                return;
            }
        }

        private static bool LostGamepad(InputUser user)
        {
            var lost = user.lostDevices;
            for (int i = 0; i < lost.Count; i++)
                if (lost[i] is Gamepad)
                    return true;
            return false;
        }
    }
}
