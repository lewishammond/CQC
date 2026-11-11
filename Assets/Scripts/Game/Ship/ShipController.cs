using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Ship
{
    public class ShipController : MonoBehaviour
    {
        [SerializeField] ShipInput input;

        [Header("Components")]
        [SerializeField] ShipMovement shipMovement;
        [SerializeField] private PhysicsPose pose;

        private IShipControlSource m_Source;
        private ShipControls lastControls;
        // Dash presses arrive in Update; held until the next physics step uses them.
        private bool m_DashQueued;
        private int m_DashSide;

        /// <summary>Who flies the ship. Defaults to the ship's <see cref="ShipInput"/>; an AI pilot sets itself here.</summary>
        public IShipControlSource ControlSource
        {
            get => ShipControlSources.IsAlive(m_Source) ? m_Source : input;
            set
            {
                m_Source = value;
                lastControls = ShipControls.None;
                m_DashQueued = false;
            }
        }

        private void Update()
        {
            IShipControlSource source = ControlSource;
            lastControls = source != null ? source.Read() : ShipControls.None;

            if (lastControls.Dash)
            {
                m_DashQueued = true;
                m_DashSide = lastControls.DashSide;
            }
        }

        private void FixedUpdate()
        {
            if (m_DashQueued)
            {
                m_DashQueued = false;
                shipMovement.RequestDash(lastControls.Move, m_DashSide);
            }
            shipMovement.UpdateMovement(lastControls.Aim, lastControls.Move);
        }
    }
}
