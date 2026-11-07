using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Loading;
using CQC.Game.Maps;
using CQC.Game.Teams;
using ShipAsset = CQC.Game.ShipDefinition.ShipDefinition;
using UnityEngine;

namespace CQC.Game.Simulation
{
    public enum SimShipSelection
    {
        /// <summary>Slot n flies Ship Pool[n] (wrapping).</summary>
        Fixed,
        /// <summary>Every slot gets a random ship from the pool each run (seeded).</summary>
        RandomFromPool,
        /// <summary>Ships rotate one slot per run, so every ship plays from every slot.</summary>
        RoundRobin
    }

    /// <summary>
    /// Changes one serialized field on an asset for a variant, e.g. a weapon's damage. <see cref="Field"/> is the
    /// serialized field path as shown by the inspector's debug mode (e.g. <c>damage</c>, <c>charge.maxCharge</c>,
    /// <c>stats[2].value</c>). The asset is put back afterwards and never saved.
    /// </summary>
    [Serializable]
    public sealed class SimOverride
    {
        public ScriptableObject Target;
        public string Field;
        public string Value;
    }

    [Serializable]
    public sealed class SimVariant
    {
        public string Name = "Variant";
        [Tooltip("Optional: play this map instead of the batch's.")]
        public MapVariant Map;
        [Tooltip("Optional: play this mode instead of the batch's.")]
        public GameModeDescription Mode;
        public List<SimOverride> Overrides = new();
    }

    /// <summary>
    /// One simulation batch (dev-only, CQC_SIM_HARNESS): which match bots play, how often, and the variants to compare.
    /// Run it from its inspector or <c>SimApi.RunBatch</c>; results land in SimResults/&lt;batch&gt;/&lt;time&gt;/.
    /// </summary>
    [CreateAssetMenu(fileName = "SimBatch", menuName = "CQC/Simulation/Sim Batch")]
    public sealed class SimBatch : ScriptableObject
    {
        [Header("Match")]
        public MapVariant Map;
        public GameModeDescription Mode;
        [Min(2), Tooltip("Everyone in the match. All are flown by bots.")]
        public int Pilots = 4;
        [Min(1), Tooltip("Pilots shown in the split screen (1 is enough to watch). Their ships are still flown by bots.")]
        public int CameraSlots = 1;
        [Tooltip("Difficulty per slot; slots past the end use the last entry.")]
        public BotDifficulty[] Difficulties = { BotDifficulty.Normal };
        [Tooltip("Team per slot in team modes (A/B); empty = alternate.")]
        public TeamId[] TeamsPerSlot = Array.Empty<TeamId>();

        [Header("Ships")]
        public SimShipSelection ShipSelection = SimShipSelection.Fixed;
        public ShipAsset[] ShipPool = Array.Empty<ShipAsset>();

        [Header("Rules (0 = the mode's default)")]
        [Min(0)] public float MatchSeconds;
        [Min(0), Tooltip("Kill limit, capture limit or hold limit (seconds), whichever the mode uses.")]
        public float ScoreLimit;

        [Header("Running")]
        [Min(1)] public int RunsPerVariant = 10;
        public int BaseSeed = 1;
        [Range(1f, 16f), Tooltip("Game speed. Each frame still advances 1/60 s × this, so higher speeds are coarser.")]
        public float Speed = 4f;
        [Min(10f), Tooltip("Real seconds before a match that never ends is stopped and flagged.")]
        public float WallTimeoutSeconds = 600f;
        [Tooltip("Optional: red-flag limits. Defaults when empty.")]
        public SimThresholds Thresholds;

        [Header("Variants (none = a single baseline). The first is the baseline the others are compared with.")]
        public List<SimVariant> Variants = new();

        public int VariantCount => Mathf.Max(1, Variants.Count);

        public string VariantName(int index) =>
            Variants.Count == 0 ? "Baseline" : string.IsNullOrWhiteSpace(Variants[index].Name) ? $"Variant {index + 1}" : Variants[index].Name;

        public MapVariant MapFor(int variant) => Variants.Count > 0 && Variants[variant].Map != null ? Variants[variant].Map : Map;

        public GameModeDescription ModeFor(int variant) =>
            Variants.Count > 0 && Variants[variant].Mode != null ? Variants[variant].Mode : Mode;

        public IReadOnlyList<SimOverride> OverridesFor(int variant) =>
            Variants.Count > 0 ? Variants[variant].Overrides : Array.Empty<SimOverride>();

        public BotDifficulty DifficultyFor(int slot) =>
            Difficulties == null || Difficulties.Length == 0 ? BotDifficulty.Normal
                : Difficulties[Mathf.Min(slot, Difficulties.Length - 1)];

        public TeamId TeamFor(int slot) =>
            TeamsPerSlot != null && slot < TeamsPerSlot.Length ? TeamsPerSlot[slot] : TeamId.None;

        /// <summary>The ship for <paramref name="slot"/> in run <paramref name="repetition"/>; null when the pool is empty.</summary>
        public ShipAsset ShipFor(int slot, int repetition, System.Random random)
        {
            if (ShipPool == null || ShipPool.Length == 0)
                return null;
            return ShipSelection switch
            {
                SimShipSelection.RandomFromPool => ShipPool[random.Next(ShipPool.Length)],
                SimShipSelection.RoundRobin => ShipPool[(slot + repetition) % ShipPool.Length],
                _ => ShipPool[slot % ShipPool.Length]
            };
        }

        public int SeedFor(int variant, int repetition) => BaseSeed + repetition * 7919 + variant * 104729;

        /// <summary>Why this batch can't run, or null when it can.</summary>
        public string Validate()
        {
            for (int v = 0; v < VariantCount; v++)
            {
                if (MapFor(v) == null)
                    return $"{VariantName(v)}: no map.";
                if (ModeFor(v) == null)
                    return $"{VariantName(v)}: no game mode.";
                foreach (var o in OverridesFor(v))
                {
                    if (o.Target == null || string.IsNullOrWhiteSpace(o.Field))
                        return $"{VariantName(v)}: an override has no target or field.";
                }
            }
            if (ShipPool == null || ShipPool.Length == 0 || Array.IndexOf(ShipPool, null) >= 0)
                return "The ship pool needs at least one ship and no empty entries.";
            if (CameraSlots > Pilots)
                return "Camera slots can't exceed pilots.";
            return null;
        }
    }
}
