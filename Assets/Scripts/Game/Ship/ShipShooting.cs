using CQC.Game.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.Ship
{
    public class ShipShooting : MonoBehaviour
    {
        [SerializeField] private PlayerInput input;

        [SerializeField] private Weapon[] weapons; 
        
        private void Start()
        {
            input.actions["PrimaryFire"].performed += OnPrimaryFire;
            input.actions["PrimaryFire"].started += OnPrimaryFire;
            input.actions["PrimaryFire"].canceled += OnPrimaryFire;
            //input.actions["SecondaryFire"].started += OnPrimaryFire;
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
