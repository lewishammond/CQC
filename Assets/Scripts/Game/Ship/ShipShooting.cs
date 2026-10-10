using CQC.Game.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.Ship
{
    public class ShipShooting : MonoBehaviour
    {
        [SerializeField] private ShipInput input;

        [SerializeField] private Weapon[] weapons; 
        
        private void Start()
        {
            input.Actions["PrimaryFire"].performed += OnPrimaryFire;
            input.Actions["PrimaryFire"].started += OnPrimaryFire;
            input.Actions["PrimaryFire"].canceled += OnPrimaryFire;
            //input.Actions["SecondaryFire"].started += OnPrimaryFire;
        }

        private void OnPrimaryFire(InputAction.CallbackContext obj)
        {
            if (obj.started)
            {
                foreach (var weapon in weapons)
                {
                    weapon.PrimaryFireStarted();
                }
            }
            else if (obj.canceled)
            {
                foreach (var weapon in weapons)
                {
                    weapon.PrimaryFireEnded();
                }
            }
            else if(obj.performed)
            {
                foreach (var weapon in weapons)
                {
                    weapon.PrimaryFirePerformed();
                }
            }
        }

        public void PrimaryFire()
        {
            
        }
    }
}
