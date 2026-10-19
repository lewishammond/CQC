using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.Ship
{
    /// <summary>
    /// A human pilot: turns the ship's <see cref="ShipInput"/> actions into a <see cref="ShipControlFrame"/>. Sticks are
    /// read each frame; buttons follow the actions' started/canceled callbacks, so a tap shorter than a frame still
    /// reaches the mechanic exactly as it did before.
    /// </summary>
    public sealed class PlayerShipControlSource : MonoBehaviour, IShipControlSource
    {
        [Serializable]
        private struct ButtonBinding
        {
            [Tooltip("Action in the ship's input asset that presses the button.")]
            public string actionName;
            [Tooltip("Optional action defined here instead (e.g. for a sample mechanic). Not tied to the pilot's devices.")]
            public InputAction inlineAction;
            public ShipButton button;
        }

        [SerializeField] private ShipInput input;
        [SerializeField] private string moveAction = "Move";
        [SerializeField] private string aimAction = "Rotate";
        [SerializeField] private List<ButtonBinding> buttons = new()
        {
            new ButtonBinding { actionName = "PrimaryFire", button = ShipButtons.PrimaryFire },
            new ButtonBinding { actionName = "FlightAssistToggle", button = ShipButtons.FlightAssistToggle },
        };

        private InputAction move;
        private InputAction aim;
        private InputAction[] boundActions;
        private uint held;
        private uint pressed;
        private uint released;

        private void Awake()
        {
            if (input == null)
                input = GetComponentInParent<ShipInput>();
            move = input.Actions.FindAction(moveAction, throwIfNotFound: true);
            aim = input.Actions.FindAction(aimAction, throwIfNotFound: true);

            boundActions = new InputAction[buttons.Count];
            for (int i = 0; i < buttons.Count; i++) {
                var binding = buttons[i];
                boundActions[i] = !string.IsNullOrEmpty(binding.actionName)
                    ? input.Actions.FindAction(binding.actionName, throwIfNotFound: true)
                    : binding.inlineAction;
            }
        }

        private void OnEnable()
        {
            for (int i = 0; i < boundActions.Length; i++) {
                var action = boundActions[i];
                if (action == null)
                    continue;
                action.started += OnButtonStarted;
                action.canceled += OnButtonCanceled;
                if (string.IsNullOrEmpty(buttons[i].actionName))
                    action.Enable();
            }
        }

        private void OnDisable()
        {
            for (int i = 0; i < boundActions.Length; i++) {
                var action = boundActions[i];
                if (action == null)
                    continue;
                action.started -= OnButtonStarted;
                action.canceled -= OnButtonCanceled;
                if (string.IsNullOrEmpty(buttons[i].actionName))
                    action.Disable();
            }
            held = pressed = released = 0;
        }

        public void Sample(ref ShipControlFrame frame)
        {
            frame.Move = move.ReadValue<Vector2>();
            frame.Aim = aim.ReadValue<Vector2>();
            frame.Held = held;
            frame.Pressed = pressed;
            frame.Released = released;
            pressed = released = 0;
        }

        private void OnButtonStarted(InputAction.CallbackContext context)
        {
            uint mask = MaskOf(context.action);
            held |= mask;
            pressed |= mask;
        }

        private void OnButtonCanceled(InputAction.CallbackContext context)
        {
            uint mask = MaskOf(context.action);
            held &= ~mask;
            released |= mask;
        }

        private uint MaskOf(InputAction action)
        {
            uint mask = 0;
            for (int i = 0; i < boundActions.Length; i++) {
                if (boundActions[i] == action)
                    mask |= buttons[i].button.Mask;
            }
            return mask;
        }
    }
}
