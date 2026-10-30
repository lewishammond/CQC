using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Ship.Tuning
{
    /// <summary>
    /// Plain-language 0–1 sliders for <see cref="ShipDamageProfile"/>, like <see cref="ShipFeelMacros"/>. Each is read
    /// back from its primary stat, so editing raw numbers moves the slider; moving a slider rewrites every stat it owns.
    /// </summary>
    [NoAutoStaticsCleanup]
    internal static class ShipDamageMacros
    {
        internal sealed class Macro
        {
            public string Name { get; }
            public string Low { get; }
            public string High { get; }
            public string Tooltip { get; }
            private readonly Func<ShipDamageProfile, float> m_Read;
            private readonly Action<ShipDamageProfile, float> m_Write;

            public Macro(string name, string low, string high, string tooltip, Func<ShipDamageProfile, float> read, Action<ShipDamageProfile, float> write)
            {
                Name = name;
                Low = low;
                High = high;
                Tooltip = tooltip;
                m_Read = read;
                m_Write = write;
            }

            public float Read(ShipDamageProfile profile) => Mathf.Clamp01(m_Read(profile));
            public void Write(ShipDamageProfile profile, float value) => m_Write(profile, Mathf.Clamp01(value));
        }

        // Health and damage feel multiplicative: doubling feels like the same step at any value.
        private static float LogMidLerp(float low, float mid, float high, float t) =>
            Mathf.Exp(t < 0.5f ? Mathf.Lerp(Mathf.Log(low), Mathf.Log(mid), t * 2f) : Mathf.Lerp(Mathf.Log(mid), Mathf.Log(high), (t - 0.5f) * 2f));

        private static float InverseLogMidLerp(float low, float mid, float high, float v)
        {
            float a = Mathf.Log(low), m = Mathf.Log(mid), b = Mathf.Log(high), x = Mathf.Log(Mathf.Max(0.0001f, v));
            bool lowerHalf = a < b ? x < m : x > m;
            return lowerHalf ? Mathf.InverseLerp(a, m, x) * 0.5f : 0.5f + Mathf.InverseLerp(m, b, x) * 0.5f;
        }

        // Critical threshold as a share of starting health: 0% on the slider turns instant explosions off.
        private const float k_CritRatioLow = 2.5f;
        private const float k_CritRatioHigh = 0.25f;
        private const float k_MaxRegen = 25f;
        private const float k_MaxShield = 60f;

        public static readonly IReadOnlyList<Macro> All = new[]
        {
            new Macro("Toughness", "Fragile", "Tank",
                "Starting health, plus a little damage resistance towards the tanky end.",
                p => InverseLogMidLerp(40f, 100f, 300f, p.startingHealth),
                (p, t) =>
                {
                    p.startingHealth = Mathf.Round(LogMidLerp(40f, 100f, 300f, t));
                    p.damageResistance = Mathf.Lerp(0f, 0.3f, Mathf.InverseLerp(0.5f, 1f, t));
                }),
            new Macro("Wall Danger", "Forgiving", "Brutal",
                "How much crashing hurts: damage per unit of impact speed, and how fast a bump has to be before it hurts at all.",
                p => InverseLogMidLerp(1f, 4f, 15f, p.wallDamagePerSpeed),
                (p, t) =>
                {
                    p.wallDamagePerSpeed = LogMidLerp(1f, 4f, 15f, t);
                    p.safeImpactSpeed = Mathf.Lerp(6f, 1f, t);
                }),
            new Macro("Crash Lethality", "Never one-shot", "One-shot",
                "How hard a single crash must be to explode the ship outright. 0% turns instant explosions off.",
                p => p.criticalWallDamage <= 0f ? 0f : Mathf.InverseLerp(Mathf.Log(k_CritRatioLow), Mathf.Log(k_CritRatioHigh), Mathf.Log(p.criticalWallDamage / p.startingHealth)),
                (p, t) => p.criticalWallDamage = t <= 0.001f ? 0f : Mathf.Round(p.startingHealth * Mathf.Exp(Mathf.Lerp(Mathf.Log(k_CritRatioLow), Mathf.Log(k_CritRatioHigh), t)))),
            new Macro("Recovery", "None", "Fast",
                "Health regeneration: how quickly it starts after the last hit and how fast it refills.",
                p => p.regenPerSecond / k_MaxRegen,
                (p, t) =>
                {
                    p.regenPerSecond = t * k_MaxRegen;
                    p.regenDelay = Mathf.Lerp(8f, 1.5f, t);
                }),
            new Macro("Grace", "None", "Long",
                "Seconds a crash protects against further crash damage. Bullets always land.",
                p => p.hitInvulnerability,
                (p, t) => p.hitInvulnerability = t),
            new Macro("Shields", "None", "Strong",
                "Shield charge that soaks bullets and explosions before the hull, plus how quickly it refills and reboots after breaking.",
                p => p.shieldCapacity / k_MaxShield,
                (p, t) =>
                {
                    p.shieldCapacity = Mathf.Round(t * k_MaxShield);
                    p.shieldRechargeDelay = Mathf.Lerp(4f, 1.5f, t);
                    p.shieldRechargePerSecond = Mathf.Lerp(5f, 20f, t);
                    p.shieldRebootTime = Mathf.Lerp(9f, 4f, t);
                })
        };
    }
}
