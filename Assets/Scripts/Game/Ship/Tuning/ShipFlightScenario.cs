using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Ship.Tuning
{
    /// <summary>One timed chunk of scripted stick input.</summary>
    [Serializable]
    public struct ShipFlightStep
    {
        public float duration;
        public Vector2 move;
        public Vector2 aim;
        public bool boost;
        public bool flightAssist;

        public ShipFlightStep(float duration, Vector2 move, Vector2 aim, bool boost = false, bool flightAssist = true)
        {
            this.duration = duration;
            this.move = move;
            this.aim = aim;
            this.boost = boost;
            this.flightAssist = flightAssist;
        }
    }

    public enum ShipScenarioKind
    {
        Accelerate,
        Stop,
        Turn180,
        Strafe,
        Reverse,
        Reversal,
        Dash,
        HoldBoost,
        Drift,
        Slalom,
        Carve,
        TurnAtSpeed,
        DriftSteer,
        WallGraze
    }

    /// <summary>A static wall the harness spawns for a scenario, relative to the spawn point.</summary>
    [Serializable]
    public struct ShipScenarioWall
    {
        public Vector2 center;
        public Vector2 size;

        public ShipScenarioWall(Vector2 center, Vector2 size)
        {
            this.center = center;
            this.size = size;
        }
    }

    /// <summary>A named manoeuvre flown from rest, facing up, at the origin. Shared by the simulator, the harness and tests.</summary>
    public sealed class ShipFlightScenario
    {
        public ShipScenarioKind Kind { get; }
        public string Name => Kind.ToString();
        public string Description { get; }
        public IReadOnlyList<ShipFlightStep> Steps { get; }
        public ShipScenarioWall? Wall { get; }

        /// <summary>Needs real physics (walls); the offline simulator can't predict it.</summary>
        public bool RequiresWorld => Wall.HasValue;

        public ShipFlightScenario(ShipScenarioKind kind, string description, params ShipFlightStep[] steps)
            : this(kind, description, null, steps)
        {
        }

        public ShipFlightScenario(ShipScenarioKind kind, string description, ShipScenarioWall? wall, params ShipFlightStep[] steps)
        {
            Kind = kind;
            Description = description;
            Wall = wall;
            Steps = steps;
        }

        public float Duration
        {
            get
            {
                float total = 0f;
                foreach (ShipFlightStep step in Steps)
                    total += step.duration;
                return total;
            }
        }

        /// <summary>Returns the step active at <paramref name="time"/> seconds into the scenario.</summary>
        public ShipFlightStep StepAt(float time)
        {
            float end = 0f;
            foreach (ShipFlightStep step in Steps)
            {
                end += step.duration;
                if (time < end - 0.0001f)
                    return step;
            }

            return Steps[Steps.Count - 1];
        }

        /// <summary>Start time of step <paramref name="index"/>.</summary>
        public float StepStart(int index)
        {
            float start = 0f;
            for (int i = 0; i < index && i < Steps.Count; i++)
                start += Steps[i].duration;
            return start;
        }
    }

    [NoAutoStaticsCleanup]
    public static class ShipFlightScenarios
    {
        // A dash tap: one physics step of boost. Slightly off-axis aims keep 180° turns deterministic in direction.
        private const float k_Tap = 0.02f;
        private static readonly Vector2 s_Up = Vector2.up;
        private static readonly Vector2 s_Down = new Vector2(0.02f, -1f).normalized;
        private static readonly Vector2 s_Right = Vector2.right;
        private static readonly Vector2 s_Left = Vector2.left;
        private static readonly Vector2 s_UpRight = new Vector2(1f, 1f).normalized;

        public static readonly IReadOnlyList<ShipFlightScenario> All = new[]
        {
            new ShipFlightScenario(ShipScenarioKind.Accelerate, "Full stick forward from rest.",
                new ShipFlightStep(1.2f, s_Up, s_Up)),
            new ShipFlightScenario(ShipScenarioKind.Stop, "Reach top speed, then let go.",
                new ShipFlightStep(1.0f, s_Up, s_Up),
                new ShipFlightStep(1.0f, Vector2.zero, s_Up)),
            new ShipFlightScenario(ShipScenarioKind.Turn180, "Flick the aim stick straight behind.",
                new ShipFlightStep(0.8f, Vector2.zero, s_Down)),
            new ShipFlightScenario(ShipScenarioKind.Strafe, "Aim up, move sideways.",
                new ShipFlightStep(1.2f, s_Right, s_Up)),
            new ShipFlightScenario(ShipScenarioKind.Reverse, "Aim up, move backwards.",
                new ShipFlightStep(1.2f, Vector2.down, s_Up)),
            new ShipFlightScenario(ShipScenarioKind.Reversal, "Strafe right, then snap the stick left.",
                new ShipFlightStep(0.8f, s_Right, s_Up),
                new ShipFlightStep(1.0f, s_Left, s_Up)),
            new ShipFlightScenario(ShipScenarioKind.Dash, "Cruise right, tap boost, keep cruising.",
                new ShipFlightStep(0.6f, s_Right, s_Right),
                new ShipFlightStep(k_Tap, s_Right, s_Right, boost: true),
                new ShipFlightStep(0.8f - k_Tap, s_Right, s_Right)),
            new ShipFlightScenario(ShipScenarioKind.HoldBoost, "Hold boost until the meter runs dry.",
                new ShipFlightStep(4.5f, s_Up, s_Up, boost: true)),
            new ShipFlightScenario(ShipScenarioKind.Drift, "Flight assist off: thrust up, then turn right and coast.",
                new ShipFlightStep(1.5f, s_Up, s_Up, flightAssist: false),
                new ShipFlightStep(1.0f, Vector2.zero, s_Right, flightAssist: false)),
            new ShipFlightScenario(ShipScenarioKind.Slalom, "Weave left and right while pushing forward.",
                Slalom(8, 0.3f)),
            new ShipFlightScenario(ShipScenarioKind.Carve, "Full speed up, then swing the move stick 90° right.",
                new ShipFlightStep(0.8f, s_Up, Vector2.zero),
                new ShipFlightStep(0.8f, s_Right, Vector2.zero)),
            new ShipFlightScenario(ShipScenarioKind.TurnAtSpeed, "Full speed up, then flick the aim right while still pushing up.",
                new ShipFlightStep(0.8f, s_Up, s_Up),
                new ShipFlightStep(0.6f, s_Up, s_Right)),
            new ShipFlightScenario(ShipScenarioKind.DriftSteer, "Flight assist off: thrust up, then aim right and keep thrusting.",
                new ShipFlightStep(1.0f, s_Up, s_Up, flightAssist: false),
                new ShipFlightStep(1.0f, s_Up, s_Right, flightAssist: false)),
            new ShipFlightScenario(ShipScenarioKind.WallGraze, "Fly diagonally into a wall and keep pushing along it.",
                new ShipScenarioWall(new Vector2(4.5f, 12f), new Vector2(1f, 40f)),
                new ShipFlightStep(1.6f, s_UpRight, s_UpRight))
        };

        public static ShipFlightScenario Get(ShipScenarioKind kind)
        {
            foreach (ShipFlightScenario scenario in All)
            {
                if (scenario.Kind == kind)
                    return scenario;
            }

            throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }

        public static bool TryGet(string name, out ShipFlightScenario scenario)
        {
            foreach (ShipFlightScenario candidate in All)
            {
                if (string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    scenario = candidate;
                    return true;
                }
            }

            scenario = null;
            return false;
        }

        private static ShipFlightStep[] Slalom(int legs, float legDuration)
        {
            var steps = new ShipFlightStep[legs];
            for (int i = 0; i < legs; i++)
            {
                Vector2 move = new Vector2(i % 2 == 0 ? 0.8f : -0.8f, 0.6f);
                steps[i] = new ShipFlightStep(legDuration, move, Vector2.zero);
            }

            return steps;
        }
    }
}
