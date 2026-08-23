using System;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.Serialization;

namespace Game.Ship
{
    public class ShipController : MonoBehaviour
    {
        [SerializeField] PlayerInput input;

        [Header("Components")] 
        [SerializeField] ShipMovement shipMovement;
        
        [SerializeField] private Rigidbody2D rb;
        [SerializeField] private Transform[] engine;

        private Input lastInput;
        private struct Input
        {
            public Vector2 rotation;
            public Vector2 move;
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

    }
}
