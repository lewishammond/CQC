using System;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.Ship;
using CQC.Game.Teams;
using UnityEngine;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// The AI's version of a player's off-screen arrow: roughly which way another ship is, and roughly how near. Never a
    /// position, so it can't be aimed or shot at; it only says which way to go to find the fight. Kept apart from
    /// <see cref="ShipContact"/>s (an arrow is not a sighting).
    /// </summary>
    public readonly struct ShipBearing
    {
        public ShipBearing(UnityEngine.Object source, ITrackable trackable, Vector2 direction, float strength, TeamId team,
            bool isTeammate)
        {
            Source = source;
            Trackable = trackable;
            Direction = direction;
            Strength = strength;
            Team = team;
            IsTeammate = isTeammate;
        }

        /// <summary>The ship the arrow points at.</summary>
        public UnityEngine.Object Source { get; }

        /// <summary>The live object behind <see cref="Source"/>.</summary>
        public ITrackable Trackable { get; }

        /// <summary>Unit vector from this AI towards the ship, misjudged by the bearing error.</summary>
        public Vector2 Direction { get; }

        /// <summary>How near it feels, in coarse steps: 1 = near, 0 = far.</summary>
        public float Strength { get; }

        /// <summary>Its team in team modes; <see cref="TeamId.None"/> otherwise.</summary>
        public TeamId Team { get; }

        /// <summary>True when it is on this AI's team (never in free-for-all).</summary>
        public bool IsTeammate { get; }
    }

    /// <summary>Tuning for how vague a pilot's bearings are. Set on <see cref="ShipPerception"/> (or the bot installer).</summary>
    [Serializable]
    public sealed class ShipBearingSettings
    {
        [Tooltip("Sense other ships' rough direction while no enemy is in sight, like a player's off-screen arrows.")]
        public bool Enabled = true;

        [Tooltip("Most degrees a bearing can be off by (far away). The error drifts slowly and averages out, so the ship still gets there.")]
        public ByDifficulty<float> ErrorDegrees = new(25f);

        [Tooltip("Seconds for the error to wander from one side to the other. Larger = steadier misjudgement.")]
        public ByDifficulty<float> DriftSeconds = new(4f);

        [Tooltip("Share of the error left when the ship is near (Strength 1). Lower = homes in more accurately as it closes.")]
        [Range(0f, 1f)] public float NearErrorScale = 0.3f;

        [Tooltip("Metres at or under which a ship feels near (Strength 1).")]
        [Min(0f)] public float NearDistance = 15f;

        [Tooltip("Metres at or over which a ship feels far (Strength 0).")]
        [Min(0f)] public float FarDistance = 80f;

        [Tooltip("How many levels of nearness can be told apart (3 = near / middling / far). 0 or 1 = exact.")]
        [Range(0, 8)] public int StrengthSteps = 3;
    }

    /// <summary>The maths that turns a true direction and distance into a vague bearing. Pure, so it can be tested.</summary>
    public static class ShipBearings
    {
        /// <summary>
        /// How near a ship at <paramref name="distance"/> feels: 1 at <paramref name="near"/> or closer, 0 at
        /// <paramref name="far"/> or beyond, snapped to <paramref name="steps"/> levels (0 or 1 = not snapped).
        /// </summary>
        public static float Strength(float distance, float near, float far, int steps)
        {
            float strength = 1f - Mathf.InverseLerp(near, Mathf.Max(far, near + 0.01f), distance);
            if (steps <= 1)
                return strength;
            float levels = steps - 1;
            return Mathf.Round(strength * levels) / levels;
        }

        /// <summary>
        /// Degrees a bearing is off by at <paramref name="time"/>: smooth noise in ±<paramref name="maxError"/>, centred on
        /// zero, wandering once per <paramref name="driftSeconds"/>, and shrunk towards
        /// <paramref name="nearErrorScale"/> as <paramref name="strength"/> rises. <paramref name="seed"/> makes each
        /// observer/target pair misjudge differently.
        /// </summary>
        public static float ErrorDegrees(float seed, float time, float maxError, float driftSeconds, float strength,
            float nearErrorScale)
        {
            if (maxError <= 0f)
                return 0f;
            float noise = Mathf.Clamp(Mathf.PerlinNoise(seed, time / Mathf.Max(0.01f, driftSeconds)) * 2f - 1f, -1f, 1f);
            return noise * maxError * Mathf.Lerp(1f, nearErrorScale, Mathf.Clamp01(strength));
        }

        /// <summary>A noise seed for one observer looking at one target: stable for the pair, small enough for Perlin.</summary>
        public static float Seed(int observer, int target)
        {
            unchecked
            {
                uint hash = (uint)(observer * 73856093) ^ (uint)(target * 19349663);
                return (hash % 10007u) * 0.0731f;
            }
        }

        /// <summary><paramref name="trueDirection"/> (unit) turned by <paramref name="errorDegrees"/>.</summary>
        public static Vector2 Misjudge(Vector2 trueDirection, float errorDegrees)
        {
            float radians = errorDegrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians);
            float cos = Mathf.Cos(radians);
            return new Vector2(trueDirection.x * cos - trueDirection.y * sin, trueDirection.x * sin + trueDirection.y * cos);
        }
    }
}
