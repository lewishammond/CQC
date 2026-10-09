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

        public static readonly IReadOnlyList<Macro> All = new[]
        {
            new Macro("Speed", "Slow", "Fast",
                "Cruise speed. Dash speed and drift cap scale with it so the ship keeps its character.",
                p => InverseLogLerp(6f, 24f, p.topSpeed),
                (p, v) =>
                {
                    float dashRatio = p.dashSpeed / Mathf.Max(0.1f, p.topSpeed);
                    float driftRatio = p.driftMaxSpeed / Mathf.Max(0.1f, p.topSpeed);
                    p.topSpeed = LogLerp(6f, 24f, v);
                    p.dashSpeed = p.topSpeed * dashRatio;
                    p.driftMaxSpeed = p.topSpeed * driftRatio;
                }),
            new Macro("Snappiness", "Floaty", "Instant",
                "How quickly the ship gets up to speed and glides to a stop.",
                p => InverseLogLerp(4.5f, 0.5f, p.accelTime),
                (p, v) =>
                {
                    p.accelTime = LogLerp(4.5f, 0.5f, v);
                    p.stopTime = p.accelTime * 1.27f;
                    p.thrustAuthority = 3.5f * p.topSpeed * Mathf.Log(10f) / p.accelTime;
                }),
            new Macro("Slide", "Grippy", "Slippery",
                "How much momentum the ship keeps sliding with when you change direction.",
                p => InverseLogLerp(1.5f, 0.06f, p.grip),
                (p, v) => p.grip = LogLerp(1.5f, 0.06f, v)),
            new Macro("Turn Agility", "Heavy", "Twitchy",
                "How fast the nose follows the aim stick.",
                p => InverseLogLerp(0.75f, 0.1f, p.turnSettleTime),
                (p, v) =>
                {
                    p.turnSettleTime = LogLerp(0.75f, 0.1f, v);
                    p.maxTurnRate = LogLerp(150f, 970f, v);
                    p.turnAuthority = LogLerp(500f, 3400f, v);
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
            new Macro("Boost Punch", "Gentle", "Explosive",
                "Dash speed and held-boost speed.",
                p => Mathf.InverseLerp(1.5f, 3.5f, p.dashSpeed / Mathf.Max(0.1f, p.topSpeed)),
                (p, v) =>
                {
                    p.dashSpeed = p.topSpeed * Mathf.Lerp(1.5f, 3.5f, v);
                    p.boostSpeedMultiplier = Mathf.Lerp(1.1f, 1.9f, v);
                }),
            new Macro("Stamina", "Short bursts", "Endless",
                "How long boost lasts and how fast energy comes back.",
                p => InverseLogLerp(100f, 16f, p.boostDrainPerSecond),
                (p, v) =>
                {
                    p.boostDrainPerSecond = LogLerp(100f, 16f, v);
                    p.energyRegenPerSecond = Mathf.Lerp(10f, 50f, v);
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
