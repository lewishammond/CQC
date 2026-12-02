using System;
using CQC.Game.ParticleSim;
using CQC.Game.Physics;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.Weapons
{
    /// <summary>
    /// How a bullet's impact looks on each surface: hot sparks off a hull, glancing sparks along a shield, dust and chips
    /// off rock. The bullet's pooled blast (BulletExplosion) still plays where <see cref="ShowsBlast"/> says so; this adds
    /// the per-surface particles on top. Never touches time. Damage-scaled counts reach full size at <see cref="fullDamage"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "BulletImpactJuice", menuName = "CQC/Weapons/Bullet Impact Juice")]
    public sealed class BulletImpactJuice : ScriptableObject
    {
        /// <summary>Which way a set of particles leaves the impact.</summary>
        public enum Spray
        {
            /// <summary>Out of the struck surface, back towards the shooter.</summary>
            Out,
            /// <summary>Along the surface both ways, like a shot glancing off a shield.</summary>
            Along,
            /// <summary>Every direction.</summary>
            Around
        }

        [Serializable]
        public struct Particles
        {
            [Min(0), Tooltip("Particles for a full-damage hit; weaker hits get fewer.")] public int count;
            [Tooltip("Each particle picks one of these.")] public Superficial35Swatch[] colours;
            [Min(0f), Tooltip("HDR boost so they bloom. 1 = flat colour.")] public float glow;
            public Spray spray;
            [Range(0f, 180f), Tooltip("Degrees either side of the spray direction.")] public float spread;
            [Tooltip("Metres per second, min and max.")] public Vector2 speed;
            [Tooltip("Metres, min and max.")] public Vector2 size;
            [Tooltip("Seconds, min and max.")] public Vector2 lifetime;
        }

        [Tooltip("Particle spawner the impact particles use, e.g. the shared ship particle spawner.")]
        public AssetReferenceGameObject particleSpawner;

        [Min(0.01f), Tooltip("Damage of a hit that gets the full effect; smaller hits scale down towards Min Scale.")]
        public float fullDamage = 10f;
        [Range(0f, 1f), Tooltip("Share of the particles even the weakest hit gets.")] public float minScale = 0.5f;

        [Header("Blast (the bullet's BulletExplosion)")]
        [Tooltip("Play the orange blast on shield hits too.")] public bool blastOnShield;
        [Tooltip("Play the orange blast on rocks, walls and props too.")] public bool blastOnSolid;

        [Header("Hull")]
        public Particles hullSparks = new()
        {
            count = 10, colours = new[] { Superficial35Swatch.White, Superficial35Swatch.Gold, Superficial35Swatch.Apricot },
            glow = 6f, spray = Spray.Out, spread = 70f, speed = new Vector2(6f, 14f), size = new Vector2(0.06f, 0.12f),
            lifetime = new Vector2(0.12f, 0.3f)
        };

        [Header("Shield")]
        public Particles shieldSparks = new()
        {
            count = 14, colours = new[] { Superficial35Swatch.Mint, Superficial35Swatch.Ice, Superficial35Swatch.Cyan },
            glow = 5f, spray = Spray.Along, spread = 25f, speed = new Vector2(5f, 11f), size = new Vector2(0.05f, 0.1f),
            lifetime = new Vector2(0.15f, 0.3f)
        };

        [Header("Rock, walls, props")]
        public Particles solidDust = new()
        {
            count = 6, colours = new[] { Superficial35Swatch.Gray, Superficial35Swatch.Charcoal, Superficial35Swatch.Mist },
            glow = 1f, spray = Spray.Out, spread = 80f, speed = new Vector2(0.8f, 2.5f), size = new Vector2(0.25f, 0.45f),
            lifetime = new Vector2(0.4f, 0.8f)
        };
        public Particles solidChips = new()
        {
            count = 4, colours = new[] { Superficial35Swatch.Clay, Superficial35Swatch.Charcoal },
            glow = 1f, spray = Spray.Out, spread = 60f, speed = new Vector2(2f, 4.5f), size = new Vector2(0.08f, 0.14f),
            lifetime = new Vector2(0.5f, 0.9f)
        };
        public Particles solidSparks = new()
        {
            count = 5, colours = new[] { Superficial35Swatch.Apricot, Superficial35Swatch.White },
            glow = 4f, spray = Spray.Out, spread = 50f, speed = new Vector2(6f, 12f), size = new Vector2(0.04f, 0.08f),
            lifetime = new Vector2(0.08f, 0.18f)
        };

        [NonSerialized] private Spawner.ParticleEmission[] m_Buffer = Array.Empty<Spawner.ParticleEmission>();

        /// <summary>Whether the bullet's pooled blast should play on this surface.</summary>
        public bool ShowsBlast(ImpactSurface surface) => surface switch
        {
            ImpactSurface.Shield => blastOnShield,
            ImpactSurface.Solid => blastOnSolid,
            _ => true
        };

        /// <summary>Emits the particles for a hit. <paramref name="outward"/> points out of the struck surface.</summary>
        public void Play(ImpactSurface surface, Vector2 point, Vector2 outward, float damage)
        {
            if (particleSpawner == null || !particleSpawner.RuntimeKeyIsValid())
                return;
            if (outward.sqrMagnitude < 1e-6f)
                outward = UnityEngine.Random.insideUnitCircle.normalized;
            else
                outward.Normalize();
            float scale = Mathf.Lerp(minScale, 1f, Mathf.Clamp01(damage / fullDamage));

            switch (surface)
            {
                case ImpactSurface.Hull:
                    Emit(hullSparks, point, outward, scale);
                    break;
                case ImpactSurface.Shield:
                    Emit(shieldSparks, point, outward, scale);
                    break;
                default:
                    Emit(solidDust, point, outward, scale);
                    Emit(solidChips, point, outward, scale);
                    Emit(solidSparks, point, outward, scale);
                    break;
            }
        }

        private void Emit(in Particles p, Vector2 point, Vector2 outward, float scale)
        {
            int count = Mathf.RoundToInt(p.count * scale);
            if (count <= 0 || p.colours == null || p.colours.Length == 0)
                return;
            if (m_Buffer.Length < count)
                m_Buffer = new Spawner.ParticleEmission[Mathf.NextPowerOfTwo(count)];

            Vector2 along = new(-outward.y, outward.x);
            for (int i = 0; i < count; i++)
            {
                Vector2 axis = p.spray switch
                {
                    Spray.Along => (i & 1) == 0 ? along : -along,
                    Spray.Around => UnityEngine.Random.insideUnitCircle.normalized,
                    _ => outward
                };
                float angle = UnityEngine.Random.Range(-p.spread, p.spread);
                Vector2 direction = Quaternion.Euler(0f, 0f, angle) * axis;
                m_Buffer[i] = new Spawner.ParticleEmission
                {
                    Position = point,
                    Velocity = direction * UnityEngine.Random.Range(p.speed.x, p.speed.y),
                    Lifetime = UnityEngine.Random.Range(p.lifetime.x, p.lifetime.y),
                    Size = UnityEngine.Random.Range(p.size.x, p.size.y),
                    StartColour = Superficial35PaletteUtility.Get(p.colours[UnityEngine.Random.Range(0, p.colours.Length)]) * p.glow,
                };
            }

            GlobalParticleEmitter.Instance.EmitParticles(particleSpawner,
                new ReadOnlySpan<Spawner.ParticleEmission>(m_Buffer, 0, count), useUnmodulatedStartColour: true);
        }
    }
}
