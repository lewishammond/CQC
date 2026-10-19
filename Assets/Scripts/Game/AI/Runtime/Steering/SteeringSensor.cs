using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>
    /// A ring of <see cref="Directions"/> whiskers around the ship: how far it can fly each way before touching a wall.
    /// Refreshed a few times a second while flying; steering and the Nearest Obstacle input read it.
    /// </summary>
    public sealed class SteeringSensor
    {
        public const int Directions = 16;

        private readonly float[] freeDistance = new float[Directions];
        private float lastRefresh = float.NegativeInfinity;

        public float Range { get; private set; }
        /// <summary>Distance to the closest wall in any direction (Range when none is near).</summary>
        public float NearestDistance { get; private set; } = float.PositiveInfinity;
        /// <summary>Unit direction towards the closest wall.</summary>
        public Vector2 NearestDirection { get; private set; }

        public static Vector2 Direction(int index)
        {
            float angle = index * (2f * Mathf.PI / Directions);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        public float FreeDistance(int index) => freeDistance[index];

        public bool IsDue(float time, float interval) => time - lastRefresh >= interval;

        /// <summary>Casts the whiskers from <paramref name="position"/> for a ship of <paramref name="radius"/>.</summary>
        public void Refresh(Vector2 position, float radius, float range, float time)
        {
            lastRefresh = time;
            Range = range;
            NearestDistance = range;
            NearestDirection = Vector2.zero;
            for (int i = 0; i < Directions; i++) {
                var direction = Direction(i);
                float free = BotPhysics.SweepFraction(position, direction * range, radius) * range;
                freeDistance[i] = free;
                if (free < NearestDistance) {
                    NearestDistance = free;
                    NearestDirection = direction;
                }
            }
        }

        /// <summary>Marks every direction clear (no physics, e.g. in tests).</summary>
        public void SetClear(float range)
        {
            Range = range;
            NearestDistance = range;
            NearestDirection = Vector2.zero;
            for (int i = 0; i < Directions; i++)
                freeDistance[i] = range;
        }
    }
}
