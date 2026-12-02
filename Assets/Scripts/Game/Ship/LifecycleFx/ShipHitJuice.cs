using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Every tunable of how a ship reacts when a shot hits its hull: a hot flash, a kick of the sprite, a pop of light,
    /// a physical shove, a jolt of the pilot's view and a tap on the shooter's. Never touches time. Damage-scaled values reach full size at <see cref="fullDamage"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "ShipHitJuice", menuName = "CQC/Ship/Juice/Ship Hit")]
    public sealed class ShipHitJuice : ScriptableObject
    {
        [Min(0.01f), Tooltip("Damage of a hit that gets the full effect; smaller hits scale down towards Min Scale.")]
        public float fullDamage = 10f;
        [Range(0f, 1f), Tooltip("Share of the effect even the weakest hit gets.")] public float minScale = 0.4f;

        [Header("Hull flash")]
        [Tooltip("Colour the hull snaps to on a hit.")] public Superficial35Swatch flashColour = Superficial35Swatch.White;
        [Tooltip("Colour on a critical hit.")] public Superficial35Swatch criticalFlashColour = Superficial35Swatch.Yellow;
        [Min(0f), Tooltip("Seconds the hull holds the flash colour.")] public float flashHold = 0.04f;
        [Min(0.01f), Tooltip("Seconds it fades back.")] public float flashFade = 0.12f;

        [Header("Sprite kick (visual only)")]
        [Min(0f), Tooltip("Metres the hull sprite is knocked along the shot.")] public float kickDistance = 0.18f;
        [Min(0f), Tooltip("Extra size the hull pops by, as a fraction.")] public float kickScale = 0.12f;
        [Min(0.01f)] public float kickTime = 0.18f;

        [Header("Light pop")]
        [Tooltip("Colour of the light where the shot lands.")] public Superficial35Swatch lightColour = Superficial35Swatch.Apricot;
        [Min(0f)] public float lightIntensity = 1.5f;
        [Min(0f)] public float lightRadius = 2.5f;
        [Min(0f)] public float lightRise = 0.02f;
        [Min(0.01f)] public float lightFall = 0.15f;

        [Header("Shove (moves the ship, keep small)")]
        [Min(0f), Tooltip("Speed, in metres per second, a full hit adds along the shot. 0 = off.")] public float shoveSpeed = 0.6f;

        [Header("Camera jolt")]
        [Min(0f), Tooltip("Impulse strength of a full hit on the pilot's own view, along the shot.")] public float shake = 0.35f;
        [Min(0f), Tooltip("Cap per hit so sustained fire stays readable.")] public float maxShake = 0.4f;
        [Min(0f), Tooltip("Seconds between jolts; rapid fire inside this window doesn't stack.")] public float shakeCooldown = 0.06f;
        [Min(0f), Tooltip("Small tap on the shooter's view when their shot lands, as hit confirmation. 0 = off.")]
        public float shooterShake = 0.08f;
    }
}
