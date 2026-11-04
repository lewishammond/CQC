using System;
using UnityEngine;

namespace CQC.Game.AI.Ship.Navigation
{
    /// <summary>
    /// How a pilot gets around obstacles: plans paths through the clearance grid and threads gaps with a margin that
    /// shrinks with skill and boldness, slows only for corners and tight lanes, and dodges live obstacles with hull
    /// probes. Lives on the <see cref="ShipPilotProfile"/>; shared by every ship on that profile.
    /// </summary>
    [Serializable]
    public sealed class ShipNavigationSettings
    {
        [Tooltip("Off = behaviours fly straight at their points, as before.")]
        public bool enabled = true;

        [Header("Clearance")]
        [Tooltip("Ship hull radius in metres (ships are 1.28 m across).")]
        [Min(0.1f)] public float hullRadius = 0.7f;
        [Tooltip("Extra metres kept from walls by a clumsy pilot (skill 0).")]
        [Min(0f)] public float marginAtLowSkill = 1.2f;
        [Tooltip("Extra metres kept from walls by an expert pilot (skill 1).")]
        [Min(0f)] public float marginAtHighSkill = 0.3f;
        [Tooltip("At full boldness (late and behind) the margin is multiplied by this.")]
        [Range(0f, 1f)] public float boldMarginScale = 0.5f;

        [Header("Path following")]
        [Tooltip("Steer at the next waypoint once the current one is this close (metres), so corners are taken smoothly.")]
        [Min(0.5f)] public float lookAhead = 3.5f;
        [Tooltip("Seconds between replans while following a path.")]
        [Min(0.1f)] public float replanInterval = 1f;
        [Tooltip("Replan right away when the goal moves this many metres from where the path was planned to.")]
        [Min(0.1f)] public float goalMoveToReplan = 3f;

        [Header("Speed")]
        [Tooltip("Speed through a right-angle corner, as a fraction of top speed. Sharper corners are slower still.")]
        [Range(0.1f, 1f)] public float cornerSpeed = 0.5f;
        [Tooltip("Speed with no spare room either side, as a fraction of top speed.")]
        [Range(0.1f, 1f)] public float tightSpeed = 0.6f;
        [Tooltip("Spare metres of clearance at which tight-lane slowing stops.")]
        [Min(0.1f)] public float wideClearance = 4f;
        [Tooltip("At full boldness speed limits are raised by this fraction.")]
        [Range(0f, 1f)] public float boldSpeedBonus = 0.25f;
        [Tooltip("Plan braking with this share of the ship's real braking power.")]
        [Range(0.1f, 1f)] public float brakingMargin = 0.8f;

        [Header("Live probes")]
        [Tooltip("Probes look this many seconds of travel ahead.")]
        [Min(0.1f)] public float probeSeconds = 1.2f;
        [Min(1f)] public float minProbeLength = 4f;
        [Min(1f)] public float maxProbeLength = 16f;
        [Tooltip("Probe fan angles either side of the wanted direction, in degrees.")]
        public float[] probeAngles = { 25f, 55f, 90f };

        [Header("Lanes")]
        [Tooltip("How strongly paths favour wide-open lanes over tight gaps. 0 = shortest path, higher = keeps to open space.")]
        [Min(0f)] public float laneBias = 0.75f;
        [Tooltip("A goal buried in an obstacle (a target hugging a rock) is moved up to this many metres to a spot the ship fits.")]
        [Min(0f)] public float snapRadius = 12f;

        [Header("Small rocks and hits")]
        [Tooltip("Let ships fly through clusters of small rocks, slowly enough that a bump only costs a little health.")]
        public bool brushSmallRocks = true;
        [Tooltip("Rocks no bigger than this radius (metres) count as small. Ships are 0.64 m in radius.")]
        [Min(0f)] public float smallObstacleRadius = 0.6f;
        [Tooltip("Share of current health one bump may cost on a normal run through small rocks.")]
        [Range(0f, 0.5f)] public float acceptableHitShare = 0.1f;
        [Tooltip("Share of current health one bump may cost when the ship has been stuck for a while.")]
        [Range(0f, 0.5f)] public float stuckHitShare = 0.2f;
        [Tooltip("At or below this much health (0..1) the ship accepts no hits at all.")]
        [Range(0f, 1f)] public float cautiousBelowHealth = 0.35f;
        [Tooltip("At or above this much health (0..1) the ship accepts the full share.")]
        [Range(0f, 1f)] public float confidentAboveHealth = 0.7f;
        [Tooltip("At full boldness (late and behind) the accepted share grows by this fraction.")]
        [Range(0f, 2f)] public float boldHitBonus = 0.5f;
        [Tooltip("A clumsy pilot (skill 0) accepts this fraction of the share, since it can't judge a brush as well.")]
        [Range(0f, 1f)] public float lowSkillHitScale = 0.6f;
        [Tooltip("Only push through rocks if the safe speed is at least this fraction of top speed; slower than that, go round.")]
        [Range(0f, 1f)] public float minBrushSpeed = 0.3f;
        [Tooltip("Extra path cost per metre of small rocks, so an open lane wins unless it is a long way round.")]
        [Min(0f)] public float softCost = 4f;

        [Header("Getting unstuck")]
        [Tooltip("Seconds without progress before the ship counts as stuck: it then accepts bigger hits, drops its margin and replans.")]
        [Min(0.2f)] public float stuckSeconds = 2f;
        [Tooltip("Metres closer to the goal (or metres moved) that count as progress.")]
        [Min(0.1f)] public float stuckProgress = 2f;

        public float Margin(float skill, float boldness)
            => Mathf.Lerp(marginAtLowSkill, marginAtHighSkill, Mathf.Clamp01(skill)) * Mathf.Lerp(1f, boldMarginScale, Mathf.Clamp01(boldness));

        /// <summary>Share of current health one bump may cost right now.</summary>
        public float HitShare(float skill, float boldness, float health01, bool stuck)
        {
            float share = stuck ? Mathf.Max(acceptableHitShare, stuckHitShare) : acceptableHitShare;
            float health = Mathf.InverseLerp(cautiousBelowHealth, Mathf.Max(cautiousBelowHealth + 1e-3f, confidentAboveHealth), health01);
            return share * health * (1f + Mathf.Clamp01(boldness) * boldHitBonus) * Mathf.Lerp(lowSkillHitScale, 1f, Mathf.Clamp01(skill));
        }
    }
}
