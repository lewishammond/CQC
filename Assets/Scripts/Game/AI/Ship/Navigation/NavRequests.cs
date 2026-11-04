using System.Collections.Generic;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship.Navigation
{
    /// <summary>
    /// One pilot's path request, reused for every replan. Hand it to <see cref="NavWorld.RequestPath"/>; a frame or
    /// two later <see cref="Waypoints"/> holds the path (start excluded, goal last) and <see cref="Version"/> ticks up.
    /// </summary>
    public sealed class NavPathRequest
    {
        /// <summary>The latest planned path, from the ship's position at request time to the goal (or as close as it gets).</summary>
        public readonly List<Vector2> Waypoints = new(32);

        /// <summary>One per waypoint: true when the leg to it crosses small rocks (fly it slowly enough for a small hit).</summary>
        public readonly List<bool> SoftLegs = new(32);

        /// <summary>True between asking and the result landing.</summary>
        public bool IsPending { get; internal set; }

        /// <summary>Increments each time a new path lands.</summary>
        public int Version { get; internal set; }

        /// <summary>The goal the current <see cref="Waypoints"/> were planned to.</summary>
        public Vector2 Goal { get; internal set; }

        /// <summary>Game time the current <see cref="Waypoints"/> landed.</summary>
        public float CompletedTime { get; internal set; }

        internal Vector2 Start;
        internal Vector2 RequestedGoal;
        internal float Required;
        internal float Grace;
        internal NavPlanOptions Options;
    }

    /// <summary>
    /// One pilot's hull probes: circle casts along a fan of directions, cast by <see cref="NavWorld"/> against the live
    /// world. Fill <see cref="Directions"/> (world space, length = probe distance) and submit every fixed step; the
    /// results for the previous submission are in <see cref="Free"/> / <see cref="SampledDirections"/>.
    /// </summary>
    public sealed class NavProbeSet
    {
        public NavProbeSet(int count)
        {
            Directions = new Vector2[count];
            SampledDirections = new Vector2[count];
            Free = new float[count];
            HardFree = new float[count];
        }

        public Vector2 Origin;
        public float Radius;
        /// <summary>Obstacles that fit within this radius count as small (see <see cref="NavObstacles.IsSmall"/>); 0 = none.</summary>
        public float SoftRadius;
        public PhysicsBody IgnoreA;
        public PhysicsBody IgnoreB;

        /// <summary>Probe vectors to cast next (world space; length = how far to look).</summary>
        public readonly Vector2[] Directions;

        /// <summary>The probe vectors the latest results belong to.</summary>
        public readonly Vector2[] SampledDirections;

        /// <summary>Free fraction (0..1) of each sampled probe; 1 = nothing in the way.</summary>
        public readonly float[] Free;

        /// <summary>Free fraction (0..1) of each sampled probe up to the first obstacle that isn't small.</summary>
        public readonly float[] HardFree;

        /// <summary>True once results have landed at least once.</summary>
        public bool HasResults { get; internal set; }

        internal int SubmittedStep = -1;
        internal int Offset;
    }
}
