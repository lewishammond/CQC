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

        public float Margin(float skill, float boldness)
            => Mathf.Lerp(marginAtLowSkill, marginAtHighSkill, Mathf.Clamp01(skill)) * Mathf.Lerp(1f, boldMarginScale, Mathf.Clamp01(boldness));
    }
}
