using System;
using Unity.Profiling;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.Serialization;

namespace CQC.Game.Ship
{
    public class ShipController : MonoBehaviour
    {
        [SerializeField] PlayerInput input;

        [Header("Components")] 
        [SerializeField] ShipMovement shipMovement;
        [SerializeField] private PhysicsPose pose;

        private Input lastInput;
        private struct Input
        {
            public Vector2 rotation;
            public Vector2 move;
        }

        private void OnEnable()
        {
            input.actions["FlightAssistToggle"].started += OnToggleFlightAssist;
            input.actions["PrimaryFire"].started += OnPrimaryFire;
        }

        private void OnDisable()
        {
            if (input == null || input.actions == null)
                return;

            input.actions["FlightAssistToggle"].started -= OnToggleFlightAssist;
            input.actions["PrimaryFire"].started -= OnPrimaryFire;
        }

        private void OnPrimaryFire(InputAction.CallbackContext obj)
        {
            
        }

        private void Update()
        {
            UpdatePlayerInput();
        }
        
        private void FixedUpdate()
        {
            shipMovement.UpdateMovement(lastInput.rotation, lastInput.move);
        }

        private void UpdatePlayerInput()
        {
            lastInput.rotation = input.actions["Rotate"].ReadValue<Vector2>();
            lastInput.move = input.actions["Move"].ReadValue<Vector2>();
        }
        
        private void OnToggleFlightAssist(InputAction.CallbackContext obj)
        {
           shipMovement.SetFlightAssist(!shipMovement.FlightAssistOn);
        }

    }
}
