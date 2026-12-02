using CQC.Game.Physics;
using CQC.Game.Weapons;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Sounds for one weapon and the shots it fires: shot, empty click, recharged ping,
    /// and where its bullets land. Put it on the ship (it finds the weapon below it).
    /// </summary>
    public sealed class WeaponAudio : MonoBehaviour
    {
        [SerializeField, Tooltip("Empty: the first Weapon on or under this GameObject.")]
        private Weapon weapon;

        [Header("Firing")]
        [Tooltip("Every shot. Keep it short; it can play 10+ times a second.")]
        [SerializeField] private SoundCue shot;
        [Tooltip("Trigger held with no charge left.")]
        [SerializeField] private SoundCue empty;
        [Tooltip("Charge is back after running dry.")]
        [SerializeField] private SoundCue recharged;

        [Header("Where shots land")]
        [Tooltip("A shot hits a ship's hull or a destructible prop.")]
        [SerializeField] private SoundCue hitDamageable;
        [Tooltip("A shot hits a ship's shield. Empty = Hit Damageable.")]
        [SerializeField] private SoundCue hitShield;
        [Tooltip("A shot hits anything else (rock, wall).")]
        [SerializeField] private SoundCue hitOther;
        [Tooltip("A shot fizzles out at the end of its range.")]
        [SerializeField] private SoundCue fizzle;

        [Header("Hit confirmation")]
        [Tooltip("Plays on the shooter's own ship when their shot lands on another ship (hull or shield), so they know they hit.")]
        [SerializeField] private SoundCue hitConfirm;

        private Transform m_Owner;

        private void Awake()
        {
            if (weapon == null)
                weapon = GetComponentInChildren<Weapon>(true);
            m_Owner = transform.root;
        }

        private void OnEnable()
        {
            if (weapon != null)
            {
                weapon.Fired += OnFired;
                weapon.DryFired += OnDryFired;
                weapon.Recharged += OnRecharged;
            }

            ProjectileEvents.Hit += OnHit;
            ProjectileEvents.Expired += OnExpired;
        }

        private void OnDisable()
        {
            if (weapon != null)
            {
                weapon.Fired -= OnFired;
                weapon.DryFired -= OnDryFired;
                weapon.Recharged -= OnRecharged;
            }

            ProjectileEvents.Hit -= OnHit;
            ProjectileEvents.Expired -= OnExpired;
        }

        private void OnFired() => Sound.Player.Play(shot, weapon.MuzzlePosition, this);
        private void OnDryFired() => Sound.Player.Play(empty, weapon.transform, this);
        private void OnRecharged() => Sound.Player.Play(recharged, weapon.transform, this);

        private bool IsMine(GameObject instigator) =>
            instigator != null && (instigator.transform == m_Owner || instigator.transform.IsChildOf(m_Owner));

        // A bullet prefab's ProjectileSounds wins over this weapon's cue, so each bullet type can sound different.
        private void OnHit(ProjectileHit hit)
        {
            if (!IsMine(hit.Instigator))
                return;
            var own = hit.Projectile != null && hit.Projectile.TryGetComponent(out ProjectileSounds sounds) ? sounds : null;
            Sound.Player.Play(PickHitCue(hit, own), hit.Point, this);

            // Played at the shooter's ship so it is loudest in their own split-screen view.
            if (hit.Surface != ImpactSurface.Solid)
                Sound.Player.Play(hitConfirm, m_Owner, this);
        }

        private SoundCue PickHitCue(in ProjectileHit hit, ProjectileSounds own)
        {
            if (hit.Surface == ImpactSurface.Shield)
            {
                if (own != null && own.HitShield != null)
                    return own.HitShield;
                if (hitShield != null)
                    return hitShield;
            }
            if (hit.StruckDamageable)
                return own != null && own.HitDamageable != null ? own.HitDamageable : hitDamageable;
            return own != null && own.HitOther != null ? own.HitOther : hitOther;
        }

        private void OnExpired(Vector2 position, GameObject instigator, GameObject projectile)
        {
            if (!IsMine(instigator))
                return;
            var own = projectile != null && projectile.TryGetComponent(out ProjectileSounds sounds) ? sounds : null;
            Sound.Player.Play(own != null && own.Fizzle != null ? own.Fizzle : fizzle, position, this);
        }
    }
}
