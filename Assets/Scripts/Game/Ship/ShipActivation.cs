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

        public void ActivateVisuals(bool activate)
        {
            ApplyVisuals(activate);
        }

        public void ActivateControls(bool activate)
        {
            ControlsActive = activate;
            ApplyControls(activate);
        }

        /// <summary>
        /// Adds a behaviour that should follow the ship's controls lock (e.g. a bot pilot added at spawn). It takes the
        /// current state straight away.
        /// </summary>
        public void AddControl(Behaviour behaviour)
        {
            if (behaviour == null || System.Array.IndexOf(controls ?? System.Array.Empty<Behaviour>(), behaviour) >= 0)
                return;
            controls = controls == null ? new[] { behaviour } : Append(controls, behaviour);
            behaviour.enabled = ControlsActive;
        }

        /// <summary>Stops <paramref name="behaviour"/> following the controls lock (e.g. a player input being replaced).</summary>
        public void RemoveControl(Behaviour behaviour)
        {
            if (controls == null)
                return;
            int index = System.Array.IndexOf(controls, behaviour);
            if (index < 0)
                return;
            var trimmed = new Behaviour[controls.Length - 1];
            System.Array.Copy(controls, 0, trimmed, 0, index);
            System.Array.Copy(controls, index + 1, trimmed, index, controls.Length - index - 1);
            controls = trimmed;
        }

        private static Behaviour[] Append(Behaviour[] behaviours, Behaviour behaviour)
        {
            var grown = new Behaviour[behaviours.Length + 1];
            System.Array.Copy(behaviours, grown, behaviours.Length);
            grown[^1] = behaviour;
            return grown;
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
