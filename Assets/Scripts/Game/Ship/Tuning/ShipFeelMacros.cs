using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Ship.Tuning
{
    /// <summary>
    /// Plain-language 0–1 sliders that each drive a handful of raw stats. A macro's position is read back from its
    /// primary stat, so editing raw numbers moves the slider; moving a slider rewrites every stat it owns.
    /// </summary>
    [NoAutoStaticsCleanup]
    internal static class ShipFeelMacros
    {
        internal sealed class Macro
        {
            public string Name { get; }
            public string Low { get; }
            public string High { get; }
            public string Tooltip { get; }
            private readonly Func<ShipMovementProfile, float> m_Read;
            private readonly Action<ShipMovementProfile, float> m_Write;

            public Macro(string name, string low, string high, string tooltip, Func<ShipMovementProfile, float> read, Action<ShipMovementProfile, float> write)
            {
                Name = name;
                Low = low;
                High = high;
                Tooltip = tooltip;
                m_Read = read;
                m_Write = write;
            }

            public float Read(ShipMovementProfile profile) => Mathf.Clamp01(m_Read(profile));
            public void Write(ShipMovementProfile profile, float value) => m_Write(profile, Mathf.Clamp01(value));
        }

        // Time-like stats feel linear on a log scale: halving a time feels like the same step at any value.
        private static float LogLerp(float a, float b, float t) => Mathf.Exp(Mathf.Lerp(Mathf.Log(a), Mathf.Log(b), t));
        private static float InverseLogLerp(float a, float b, float v) => Mathf.InverseLerp(Mathf.Log(a), Mathf.Log(b), Mathf.Log(Mathf.Max(0.0001f, v)));

        // Piecewise lerp through a midpoint: every slider sits at 50% on the reference ship (Aries) and spreads
        // either side of it, so the presets read as "more" or "less" than the baseline.
        private static float MidLerp(float low, float mid, float high, float t) =>
            t < 0.5f ? Mathf.Lerp(low, mid, t * 2f) : Mathf.Lerp(mid, high, (t - 0.5f) * 2f);
        private static float InverseMidLerp(float low, float mid, float high, float v)
        {
            bool lowerHalf = low < high ? v < mid : v > mid;
            return lowerHalf ? Mathf.InverseLerp(low, mid, v) * 0.5f : 0.5f + Mathf.InverseLerp(mid, high, v) * 0.5f;
        }

        // Log-scale lerp through a pivot value placed at slider position pivotT, so a play-tested value can sit wherever
        // the slider should read it (50% for most, leaving even room either side).
        private static float LogPivotLerp(float low, float pivot, float high, float pivotT, float t)
        {
            float a = Mathf.Log(low), m = Mathf.Log(pivot), b = Mathf.Log(high);
            return Mathf.Exp(t < pivotT ? Mathf.Lerp(a, m, t / pivotT) : Mathf.Lerp(m, b, (t - pivotT) / (1f - pivotT)));
        }

        private static float InverseLogPivotLerp(float low, float pivot, float high, float pivotT, float v)
        {
            float a = Mathf.Log(low), m = Mathf.Log(pivot), b = Mathf.Log(high), x = Mathf.Log(Mathf.Max(0.0001f, v));
            bool lowerHalf = a < b ? x < m : x > m;
            return lowerHalf ? Mathf.InverseLerp(a, m, x) * pivotT : pivotT + Mathf.InverseLerp(m, b, x) * (1f - pivotT);
        }

        private static float LogMidLerp(float low, float mid, float high, float t) => LogPivotLerp(low, mid, high, 0.5f, t);
        private static float InverseLogMidLerp(float low, float mid, float high, float v) => InverseLogPivotLerp(low, mid, high, 0.5f, v);

        // Play-tested sweet spots. Acceleration/Braking: the old Snappiness slider's 35%. Turn Agility: the old slider's 10%.
        // Speed: Aries' cruise speed, read as 80% so most of the range explores slower ships.
        internal const float AccelTimeMid = 2.1f;
        internal const float StopTimeMid = 2.65f;
        internal const float TurnSettleTimeMid = 0.613f;
        internal const float MaxTurnRateMid = 181f;
        internal const float TurnAuthorityMid = 605f;
        private const float k_TopSpeedPivot = 12f;
        private const float k_TopSpeedPivotT = 0.8f;

        public static readonly IReadOnlyList<Macro> All = new[]
        {
            new Macro("Speed", "Slow", "Fast",
                "Cruise speed. The drift cap scales with it so the ship keeps its character.",
                p => InverseLogPivotLerp(3f, k_TopSpeedPivot, 24f, k_TopSpeedPivotT, p.topSpeed),
                (p, v) =>
                {
                    float driftRatio = p.driftMaxSpeed / Mathf.Max(0.1f, p.topSpeed);
                    p.topSpeed = LogPivotLerp(3f, k_TopSpeedPivot, 24f, k_TopSpeedPivotT, v);
                    p.driftMaxSpeed = p.topSpeed * driftRatio;
                }),
            new Macro("Acceleration", "Floaty", "Instant",
                "How quickly the ship gets up to speed.",
                p => InverseLogMidLerp(6f, AccelTimeMid, 0.5f, p.accelTime),
                (p, v) =>
                {
                    p.accelTime = LogMidLerp(6f, AccelTimeMid, 0.5f, v);
                    p.thrustAuthority = 3.5f * p.topSpeed * Mathf.Log(10f) / p.accelTime;
                }),
            new Macro("Braking", "Coasts", "Stops dead",
                "How quickly the ship stops when you let go of the stick.",
                p => InverseLogMidLerp(7.6f, StopTimeMid, 0.64f, p.stopTime),
                (p, v) => p.stopTime = LogMidLerp(7.6f, StopTimeMid, 0.64f, v)),
            new Macro("Slide", "Grippy", "Slippery",
                "How much momentum the ship keeps sliding with when you change direction.",
                p => InverseLogLerp(1.5f, 0.06f, p.grip),
                (p, v) => p.grip = LogLerp(1.5f, 0.06f, v)),
            new Macro("Turn Agility", "Heavy", "Twitchy",
                "How fast the nose follows the aim stick.",
                p => InverseLogMidLerp(2f, TurnSettleTimeMid, 0.1f, p.turnSettleTime),
                (p, v) =>
                {
                    p.turnSettleTime = LogMidLerp(2f, TurnSettleTimeMid, 0.1f, v);
                    p.maxTurnRate = LogMidLerp(45f, MaxTurnRateMid, 970f, v);
                    p.turnAuthority = LogMidLerp(120f, TurnAuthorityMid, 3400f, v);
                }),
            new Macro("Swing", "Locked", "Loose",
                "How far the nose swings past the aim before settling, like a heavy hull carrying its spin.",
                p => Mathf.InverseLerp(1f, 0.2f, p.turnDamping),
                (p, v) => p.turnDamping = Mathf.Lerp(1f, 0.2f, v)),
            new Macro("Knockback", "Shrugs off", "Rocked",
                "How hard hits throw and spin the ship, and how long before the engines win back control.",
                p => p.impactStagger,
                (p, v) =>
                {
                    p.impactStagger = v;
                    p.staggerAuthority = Mathf.Lerp(0.3f, 0f, v);
                    p.impactSpin = Mathf.Lerp(1f, 2f, v);
                }),
            new Macro("Strafe Freedom", "Nose-first", "Omni",
                "How fast the ship moves sideways and backwards compared to forwards.",
                p => Mathf.InverseLerp(0.3f, 1f, p.strafeEfficiency),
                (p, v) =>
                {
                    p.strafeEfficiency = Mathf.Lerp(0.3f, 1f, v);
                    p.reverseEfficiency = Mathf.Lerp(0.1f, 0.9f, v);
                }),
            new Macro("Drift Freedom", "Draggy", "Newtonian",
                "Flight assist off: how far the ship coasts and how fast it can drift.",
                p => Mathf.InverseLerp(0.3f, 0f, p.driftDrag),
                (p, v) =>
                {
                    p.driftDrag = Mathf.Lerp(0.3f, 0f, v);
                    p.driftMaxSpeed = p.topSpeed * Mathf.Lerp(1f, 2f, v);
                    p.driftThrustAccel = Mathf.Lerp(12f, 45f, v);
                    p.driftSteering = Mathf.Lerp(14f, 2f, v);
                    p.driftAssist = Mathf.Max(0f, 0.3f * (1f - 2f * v));
                }),
            new Macro("Carving", "Scrubs speed", "Keeps speed",
                "How much speed the ship keeps when it changes direction or turns hard.",
                p => Mathf.InverseLerp(0.4f, 1f, p.momentumCarry),
                (p, v) =>
                {
                    p.momentumCarry = Mathf.Lerp(0.4f, 1f, v);
                    p.turnSpeedPenalty = Mathf.Lerp(0.2f, 0f, v);
                }),
            new Macro("Weight", "Feather", "Juggernaut",
                "How heavy the ship feels: mass (slower engines, harder shoves), wind-up on the stick, turning at speed and how little it bounces.",
                p => InverseLogLerp(0.33f, 3f, p.collisionMassScale),
                (p, v) =>
                {
                    p.collisionMassScale = LogLerp(0.33f, 3f, v);
                    p.inputWindUp = Mathf.Max(0f, v - 0.5f) * 0.3f;
                    p.highSpeedTurnMultiplier = Mathf.Lerp(1f, 0.8f, v);
                    p.pivotTurnMultiplier = Mathf.Lerp(1.5f, 1f, v);
                    p.bounciness = Mathf.Lerp(0.85f, 0.35f, v);
                    p.massInfluence = Mathf.Lerp(0.3f, 0.7f, v);
                }),
            new Macro("Launch", "Builds up", "Punchy",
                "Shape of the acceleration: a slow build into a surge, or a hard launch that tapers off.",
                p => InverseMidLerp(-1f, 0.3f, 1f, p.accelCurve),
                (p, v) => p.accelCurve = MidLerp(-1f, 0.3f, 1f, v)),
            new Macro("Brake Style", "Glides", "Slams",
                "Shape of stopping: glide then grab, or slam on the brakes then ease off.",
                p => Mathf.InverseLerp(-1f, 1f, p.brakeCurve),
                (p, v) => p.brakeCurve = Mathf.Lerp(-1f, 1f, v)),
            new Macro("Wall Slide", "Sticky", "Slick",
                "Hitting a wall at an angle: grind to a halt, or slide along it.",
                p => InverseMidLerp(1f, 0.2f, 0f, p.wallFriction),
                (p, v) => p.wallFriction = MidLerp(1f, 0.2f, 0f, v))
        };
    }
}
