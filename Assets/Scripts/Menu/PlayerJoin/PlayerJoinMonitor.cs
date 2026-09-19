using System;
using System.Linq;
using Unity.PlatformToolkit;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlayerJoinEventParams : EventArgs
    {
        public readonly InputDevice Device;

        public PlayerJoinEventParams(InputDevice device)
        {
            this.Device = device;
        }
    }
    
    public class PlayerJoinMonitor : MonoBehaviour
    {
        [SerializeField] private InputActionReference joinAction;
        private bool m_IsListening = false;

        public event EventHandler<PlayerJoinEventParams> OnNewRegisterAttempt;
        
        private void OnEnable()
        {
            
            
            
            StartListening();
        }
        
        private void OnDisable()
        {
            StopListening();
        }
        
        private void StartListening()
        {
            if (m_IsListening)
                return;
            
            InputUser.listenForUnpairedDeviceActivity += 1;
            InputUser.onUnpairedDeviceUsed += OnUnpairedDeviceUsed;
            m_IsListening = true;
        }

        private void StopListening()
        {
            if (!m_IsListening)
                return;
            
            InputUser.onUnpairedDeviceUsed -= OnUnpairedDeviceUsed;
            InputUser.listenForUnpairedDeviceActivity -= 1;
            m_IsListening = false;
        }

        private void OnUnpairedDeviceUsed(InputControl control, InputEventPtr eventPtr)
        {
            var action = joinAction.action;

            if (!IsDeviceSupported(control.device))
                return;
            
#if CQC_DEBUG_PLAYER_UNPAIRED_DEVICE && EXT_DEBUG_ENABLE
            if (!control.device.noisy && !control.noisy && control.device is not Mouse) //Mouse is too noisy
            {
                extDebug.Notifications.DN.Notify(this, $"Unused Supported Device {control.device.displayName}", 1f);
            }
#endif
            if (action.GetBindingIndexForControl(control) < 0)
                return;
            
            OnNewRegisterAttempt?.Invoke(this, new PlayerJoinEventParams(control.device));
        }
        
        public static bool IsDeviceSupported(InputDevice device)
        {
            var supported = InputSystem.settings.supportedDevices;

            // Empty means "support all recognized devices".
            if (supported.Count == 0)
                return true;

            foreach (var layout in supported)
            {
                // Handles derived layouts too, e.g.
                // XInputControllerWindows -> Gamepad.
                if (InputSystem.IsFirstLayoutBasedOnSecond(device.layout, layout))
                    return true;
            }

            return false;
        }
    }
}
