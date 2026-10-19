using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Flies the ship from its <see cref="ShipControls"/>: the sticks steer and thrust every physics step, and the
    /// Flight Assist button toggles assist. Whoever pilots (player or bot) goes through here.
    /// </summary>
    public class ShipController : MonoBehaviour
    {
        [SerializeField] private ShipControls controls;

        [Header("Components")]
        [SerializeField] ShipMovement shipMovement;

        private void Awake()
        {
            if (controls == null)
                controls = GetComponentInParent<ShipControls>();
        }

        private void Update()
        {
            if (controls != null && controls.WasPressed(ShipButtons.FlightAssistToggle))
                shipMovement.SetFlightAssist(!shipMovement.FlightAssistOn);
        }

        private void FixedUpdate()
        {
            if (controls != null)
                shipMovement.UpdateMovement(controls.Aim, controls.Move);
        }
    }
}
