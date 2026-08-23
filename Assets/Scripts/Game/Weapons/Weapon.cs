using UnityEngine;

namespace Game.Weapons
{
    public abstract class Weapon : MonoBehaviour
    {
        public abstract void PrimaryFireStarted();
        public abstract void PrimaryFireEnded();
    }
}