using UnityEngine;

namespace Game.Weapons
{
    public abstract class Weapon : MonoBehaviour
    {
        public virtual void PrimaryFireStarted() { }

        public virtual void PrimaryFirePerformed() { }

        public virtual void PrimaryFireEnded() { }
    }
}