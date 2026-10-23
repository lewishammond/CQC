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

        /// <summary>Who flies the ship. Defaults to the ship's <see cref="ShipInput"/>; an AI pilot sets itself here.</summary>
        public IShipControlSource ControlSource
        {
            get => ShipControlSources.IsAlive(m_Source) ? m_Source : input;
            set
            {
                m_Source = value;
                lastControls = ShipControls.None;
            }
        }

        private void Update()
        {
            IShipControlSource source = ControlSource;
            lastControls = source != null ? source.Read() : ShipControls.None;

            if (lastControls.ToggleFlightAssist)
                shipMovement.SetFlightAssist(!shipMovement.FlightAssistOn);
        }

        private void FixedUpdate()
        {
            shipMovement.UpdateMovement(lastControls.Aim, lastControls.Move);
        }
    }
}
