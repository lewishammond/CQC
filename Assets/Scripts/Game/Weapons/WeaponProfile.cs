using UnityEngine;

namespace Game.Weapons
{
    [CreateAssetMenu(fileName = "Weapon Profile", menuName = "CQC/Weapon Profile", order = 0)]
    public class WeaponProfile : ScriptableObject
    {
        [SerializeField] float bulletPerSecond = 1f;
    }
}   