using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Controls whether a ship is visible and whether its input, physics, and mechanics are active.
    /// Configure the visual root and mechanics in the Inspector on the ship prefab.
    /// </summary>
    public sealed class ShipActivation : MonoBehaviour
    {
        [Header("Visuals")]
        [SerializeField] private GameObject visuals;

        [Header("Controls")]
        [Tooltip("Input-driven behaviours, such as ShipController and ShipShooting.")]
        [SerializeField] private Behaviour[] controls;

        [Header("Mechanics")]
        [Tooltip("Gameplay behaviours that should stop when the ship is inactive, such as ShipMovement.")]
        [SerializeField] private Behaviour[] mechanics;
        [SerializeField] private PhysicsPose shipPose;

        public bool VisualsActive => visuals == null || visuals.activeSelf;
        /// <summary>The visual root, for presentation effects that must not touch the physics transform.</summary>
        public Transform VisualsRoot => visuals != null ? visuals.transform : transform;
        public bool ControlsActive { get; private set; } = true;

        private void Awake()
        {
            if (shipPose == null)
            {
                shipPose = GetComponent<PhysicsPose>();
            }

            ApplyVisuals(VisualsActive);
            ApplyControls(ControlsActive);
        }

        /// <summary>
        /// Adds a behaviour, such as an AI pilot added at runtime, to the controls that start and stop with the ship.
        /// It takes the current state immediately.
        /// </summary>
        public void AddControl(Behaviour control)
        {
            var extended = new Behaviour[controls != null ? controls.Length + 1 : 1];
            controls?.CopyTo(extended, 0);
            extended[^1] = control;
            controls = extended;
            control.enabled = ControlsActive;
        }

        public void ActivateVisuals(bool activate)
        {
            ApplyVisuals(activate);
        }

        public void ActivateControls(bool activate)
        {
            ControlsActive = activate;
            ApplyControls(activate);
        }

        private void ApplyVisuals(bool activate)
        {
            if (visuals != null)
            {
                visuals.SetActive(activate);
            }
        }

        private void ApplyControls(bool activate)
        {
            SetBehavioursEnabled(controls, activate);
            SetBehavioursEnabled(mechanics, activate);

            if (shipPose == null)
            {
                return;
            }

            PhysicsBodyDefinition definition = shipPose.definition;
            definition.enabled = activate;
            shipPose.definition = definition;
            shipPose.ApplyDefinition();
        }

        private static void SetBehavioursEnabled(Behaviour[] behaviours, bool enabled)
        {
            if (behaviours == null)
            {
                return;
            }

            foreach (var behaviour in behaviours)
            {
                if (behaviour != null)
                {
                    behaviour.enabled = enabled;
                }
            }
        }
    }
}
