using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Put this on a bullet prefab to give that bullet its own impact and fizzle sounds. It only holds
    /// cues; <see cref="WeaponAudio"/> reads it when the bullet lands. A slot left empty falls back to
    /// the firing ship's <see cref="WeaponAudio"/> cue, so only bullets that sound different need it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProjectileSounds : MonoBehaviour
    {
        [Tooltip("This bullet hits a ship or a destructible prop. Empty = the weapon's own.")]
        [SerializeField] private SoundCue hitDamageable;
        [Tooltip("This bullet hits a ship's shield. Empty = the weapon's own.")]
        [SerializeField] private SoundCue hitShield;
        [Tooltip("This bullet hits a rock or wall. Empty = the weapon's own.")]
        [SerializeField] private SoundCue hitOther;
        [Tooltip("This bullet fizzles out at the end of its range. Empty = the weapon's own.")]
        [SerializeField] private SoundCue fizzle;

        public SoundCue HitDamageable => hitDamageable;
        public SoundCue HitShield => hitShield;
        public SoundCue HitOther => hitOther;
        public SoundCue Fizzle => fizzle;
    }
}
