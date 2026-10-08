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

        public static readonly IReadOnlyList<Macro> All = new[]
        {
            new Macro("Speed", "Slow", "Fast",
                "Cruise speed. Dash speed and drift cap scale with it so the ship keeps its character.",
                p => Mathf.InverseLerp(6f, 24f, p.topSpeed),
                (p, v) =>
                {
                    float dashRatio = p.dashSpeed / Mathf.Max(0.1f, p.topSpeed);
                    float driftRatio = p.driftMaxSpeed / Mathf.Max(0.1f, p.topSpeed);
                    p.topSpeed = Mathf.Lerp(6f, 24f, v);
                    p.dashSpeed = p.topSpeed * dashRatio;
                    p.driftMaxSpeed = p.topSpeed * driftRatio;
                }),
            new Macro("Snappiness", "Floaty", "Instant",
                "How quickly the ship gets up to speed and stops.",
                p => InverseLogLerp(0.8f, 0.05f, p.accelTime),
                (p, v) =>
                {
                    p.accelTime = LogLerp(0.8f, 0.05f, v);
                    p.stopTime = p.accelTime * 1.25f;
                }),
            new Macro("Slide", "Grippy", "Slippery",
                "How much the ship skids when you change direction.",
                p => InverseLogLerp(3f, 0.25f, p.grip),
                (p, v) => p.grip = LogLerp(3f, 0.25f, v)),
            new Macro("Turn Agility", "Heavy", "Twitchy",
                "How fast the nose follows the aim stick.",
                p => InverseLogLerp(0.45f, 0.05f, p.turnSettleTime),
                (p, v) =>
                {
                    p.turnSettleTime = LogLerp(0.45f, 0.05f, v);
                    p.maxTurnRate = Mathf.Lerp(360f, 2700f, v);
                }),
            new Macro("Strafe Freedom", "Nose-first", "Omni",
                "How fast the ship moves sideways and backwards compared to forwards.",
                p => Mathf.InverseLerp(0.3f, 1f, p.strafeEfficiency),
                (p, v) =>
                {
                    p.strafeEfficiency = Mathf.Lerp(0.3f, 1f, v);
                    p.reverseEfficiency = Mathf.Lerp(0.15f, 1f, v);
                }),
            new Macro("Boost Punch", "Gentle", "Explosive",
                "Dash speed and held-boost speed.",
                p => Mathf.InverseLerp(1.5f, 4f, p.dashSpeed / Mathf.Max(0.1f, p.topSpeed)),
                (p, v) =>
                {
                    p.dashSpeed = p.topSpeed * Mathf.Lerp(1.5f, 4f, v);
                    p.boostSpeedMultiplier = Mathf.Lerp(1.15f, 2f, v);
                }),
            new Macro("Stamina", "Short bursts", "Endless",
                "How long boost lasts and how fast energy comes back.",
                p => InverseLogLerp(120f, 15f, p.boostDrainPerSecond),
                (p, v) =>
                {
                    p.boostDrainPerSecond = LogLerp(120f, 15f, v);
                    p.energyRegenPerSecond = Mathf.Lerp(12f, 60f, v);
                }),
            new Macro("Drift Freedom", "Draggy", "Newtonian",
                "Flight assist off: how far the ship coasts and how fast it can drift.",
                p => Mathf.InverseLerp(1.5f, 0f, p.driftDrag),
                (p, v) =>
                {
                    p.driftDrag = Mathf.Lerp(1.5f, 0f, v);
                    p.driftMaxSpeed = p.topSpeed * Mathf.Lerp(1f, 2f, v);
                    p.driftThrustAccel = Mathf.Lerp(12f, 45f, v);
                    p.driftSteering = Mathf.Lerp(30f, 2f, v);
                    p.driftAssist = Mathf.Lerp(0.35f, 0f, v);
                }),
            new Macro("Carving", "Scrubs speed", "Keeps speed",
                "How much speed the ship keeps when it changes direction or turns hard.",
                p => p.momentumCarry,
                (p, v) =>
                {
                    p.momentumCarry = v;
                    p.turnSpeedPenalty = Mathf.Lerp(0.45f, 0f, v);
                }),
            new Macro("Weight", "Feather", "Juggernaut",
                "How heavy the ship feels: collision mass, wind-up on the stick, turning at speed and how little it bounces.",
                p => InverseLogLerp(0.4f, 3.5f, p.collisionMassScale),
                (p, v) =>
                {
                    p.collisionMassScale = LogLerp(0.4f, 3.5f, v);
                    p.inputWindUp = Mathf.Lerp(0f, 0.15f, v * v);
                    p.highSpeedTurnMultiplier = Mathf.Lerp(1f, 0.55f, v);
                    p.pivotTurnMultiplier = Mathf.Lerp(1.8f, 1f, v);
                    p.bounciness = Mathf.Lerp(0.6f, 0.05f, v);
                }),
            new Macro("Launch", "Builds up", "Punchy",
                "Shape of the acceleration: a slow build into a surge, or a hard launch that tapers off.",
                p => Mathf.InverseLerp(-1f, 1f, p.accelCurve),
                (p, v) => p.accelCurve = Mathf.Lerp(-1f, 1f, v)),
            new Macro("Brake Style", "Glides", "Slams",
                "Shape of stopping: glide then grab, or slam on the brakes then ease off.",
                p => Mathf.InverseLerp(-1f, 1f, p.brakeCurve),
                (p, v) => p.brakeCurve = Mathf.Lerp(-1f, 1f, v)),
            new Macro("Wall Slide", "Sticky", "Slick",
                "Hitting a wall at an angle: grind to a halt, or slide along it.",
                p => 1f - p.wallFriction,
                (p, v) => p.wallFriction = 1f - v)
        };
    }
}
