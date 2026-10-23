using UnityEngine;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// A pilot's own random stream. Use it instead of <see cref="UnityEngine.Random"/> so every AI ship behaves
    /// differently but reproducibly from its seed.
    /// </summary>
    public sealed class PilotRandom
    {
        private Unity.Mathematics.Random m_Random;

        public PilotRandom(uint seed) => Reseed(seed);

        /// <summary>The seed this stream started from; also handy as a per-pilot offset into noise functions.</summary>
        public uint Seed { get; private set; }

        public void Reseed(uint seed)
        {
            Seed = seed == 0 ? 1u : seed;
            m_Random = new Unity.Mathematics.Random(Seed);
        }

        /// <summary>0 (inclusive) to 1 (exclusive).</summary>
        public float Value() => m_Random.NextFloat();

        public float Range(float min, float max) => m_Random.NextFloat(min, max);

        public int Range(int min, int maxExclusive) => m_Random.NextInt(min, maxExclusive);

        /// <summary>True with probability <paramref name="chance"/> (0..1).</summary>
        public bool Chance(float chance) => m_Random.NextFloat() < chance;

        /// <summary>-1 or +1.</summary>
        public float Sign() => m_Random.NextBool() ? 1f : -1f;

        public Vector2 OnUnitCircle()
        {
            float radians = m_Random.NextFloat(0f, Mathf.PI * 2f);
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        public Vector2 InsideUnitCircle() => OnUnitCircle() * Mathf.Sqrt(m_Random.NextFloat());
    }
}
