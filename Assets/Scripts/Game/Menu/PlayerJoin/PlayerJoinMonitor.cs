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
            
            if (action.GetBindingIndexForControl(control) < 0)
                return;

            #if CQC_DEBUG_PLAYER_UNPAIRED_DEVICE && EXT_DEBUG_ENABLE
            extDebug.Notifications.DN.Notify(this, $"Unused Device {control.device.displayName}", 1f);
            #endif
            
            OnNewRegisterAttempt?.Invoke(this, new PlayerJoinEventParams(control.device));
        }
    }
}
