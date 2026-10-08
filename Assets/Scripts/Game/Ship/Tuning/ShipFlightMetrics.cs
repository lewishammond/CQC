using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace CQC.Game.Ship.Tuning
{
    /// <summary>A measured number about a flight, optionally checked against a designer target.</summary>
    [Serializable]
    public struct ShipFlightMetric
    {
        public string id;
        public string label;
        public float value;
        public string unit;
        public bool hasTarget;
        public float target;
        public bool higherIsBetter;
        /// <summary>Value the stats predict, for spotting a solver that doesn't do what the inspector says (NaN when not applicable).</summary>
        public float expected;

        public readonly bool Passed => !hasTarget || (higherIsBetter ? value >= target : value <= target);

        public readonly string Format(float number) => float.IsNaN(number) ? "—" : number.ToString("0.###", CultureInfo.InvariantCulture) + unit;
    }

    [Serializable]
    public sealed class ShipScenarioResult
    {
        public string scenario;
        public string source;
        public List<ShipFlightMetric> metrics = new();

        public bool Passed
        {
            get
            {
                foreach (ShipFlightMetric metric in metrics)
                {
                    if (!metric.Passed)
                        return false;
                }

                return true;
            }
        }

        public bool TryGet(string id, out ShipFlightMetric metric)
        {
            foreach (ShipFlightMetric candidate in metrics)
            {
                if (candidate.id == id)
                {
                    metric = candidate;
                    return true;
                }
            }

            metric = default;
            return false;
        }

        public float Get(string id) => TryGet(id, out ShipFlightMetric metric) ? metric.value : float.NaN;

        public string ToSummary()
        {
            var builder = new StringBuilder();
            builder.Append(Passed ? "PASS " : "FAIL ").Append(scenario).Append(" [").Append(source).Append(']');
            foreach (ShipFlightMetric metric in metrics)
            {
                builder.Append(" | ").Append(metric.label).Append('=').Append(metric.Format(metric.value));
                if (metric.hasTarget)
                    builder.Append(metric.higherIsBetter ? " (>=" : " (<=").Append(metric.Format(metric.target)).Append(metric.Passed ? " ok)" : " MISS)");
                if (!float.IsNaN(metric.expected))
                    builder.Append(" exp ").Append(metric.Format(metric.expected));
            }

            return builder.ToString();
        }
    }

    /// <summary>Turns recorded samples into the numbers designers tune for. Works on simulated and real flights alike.</summary>
    internal static class ShipFlightMetrics
    {
        public const string TimeToTopSpeed = "timeToTopSpeed";
        public const string PeakSpeed = "peakSpeed";
        public const string StopTime = "stopTime";
        public const string StopDistance = "stopDistance";
        public const string TurnTime = "turn180Time";
        public const string TurnOvershoot = "turnOvershoot";
        public const string PeakTurnRate = "peakTurnRate";
        public const string SpeedRatio = "speedRatio";
        public const string TurnaroundTime = "turnaroundTime";
        public const string DashPeakSpeed = "dashPeakSpeed";
        public const string DashExtraDistance = "dashExtraDistance";
        public const string BoostSpeed = "boostSpeed";
        public const string BoostDuration = "boostDuration";
        public const string DriftTopSpeed = "driftTopSpeed";
        public const string DriftCarry = "driftCarry";
        public const string DriftSlip = "driftSlip";
        public const string AverageSpeed = "averageSpeed";
        public const string WeaveWidth = "weaveWidth";
        public const string ResponseTime = "responseTime";
        public const string CarveSpeedKept = "carveSpeedKept";
        public const string CarveTime = "carveTime";
        public const string TurnSpeedLoss = "turnSpeedLoss";
        public const string TurnAtSpeedTime = "turnAtSpeedTime";
        public const string DriftSwingTime = "driftSwingTime";
        public const string WallSlide = "wallSlide";
        public const string WallBounce = "wallBounce";

        private const float k_TurnSettleDegrees = 5f;

        public static ShipScenarioResult Evaluate(ShipFlightScenario scenario, IReadOnlyList<ShipFlightSample> samples, ShipMovementProfile profile, string source)
        {
            var result = new ShipScenarioResult { scenario = scenario.Name, source = source };
            if (samples == null || samples.Count == 0)
                return result;

            ShipFeelTargets targets = profile.Targets;
            switch (scenario.Kind)
            {
                case ShipScenarioKind.Accelerate:
                    Add(result, TimeToTopSpeed, "time to 90% top speed", FirstTimeAtLeast(samples, 0.9f * profile.topSpeed, 0f), "s", targets.timeToTopSpeed, false,
                        expected: ExpectedTimeToFraction(profile.accelTime, 0.9f));
                    Add(result, PeakSpeed, "peak speed", MaxSpeed(samples, 0f, float.MaxValue), "u/s", expected: profile.topSpeed);
                    Add(result, ResponseTime, "response (10% speed)", FirstTimeAtLeast(samples, 0.1f * profile.topSpeed, 0f), "s");
                    break;

                case ShipScenarioKind.Stop:
                {
                    float release = scenario.StepStart(1);
                    float stopAt = FirstTimeAtMost(samples, 0.05f, release);
                    Add(result, StopTime, "stop time", stopAt - release, "s", targets.stopTime, false, expected: profile.stopTime);
                    Add(result, StopDistance, "stop distance", Distance(samples, release, float.MaxValue), "u",
                        expected: 0.5f * profile.topSpeed * profile.stopTime);
                    break;
                }

                case ShipScenarioKind.Turn180:
                {
                    EvaluateTurn(samples, ShipFlightModel.HeadingOf(scenario.Steps[0].aim), out float settle, out float overshoot, out float peakRate);
                    Add(result, TurnTime, "180° settle time", settle, "s", targets.turn180Time, false);
                    Add(result, TurnOvershoot, "overshoot", overshoot, "°", targets.turnOvershoot, false, expected: 0f);
                    Add(result, PeakTurnRate, "peak turn rate", peakRate, "°/s");
                    break;
                }

                case ShipScenarioKind.Strafe:
                    Add(result, SpeedRatio, "strafe / top speed", SteadySpeed(samples) / profile.topSpeed, "x", expected: profile.strafeEfficiency);
                    break;

                case ShipScenarioKind.Reverse:
                    Add(result, SpeedRatio, "reverse / top speed", SteadySpeed(samples) / profile.topSpeed, "x", expected: profile.reverseEfficiency);
                    break;

                case ShipScenarioKind.Reversal:
                {
                    float flip = scenario.StepStart(1);
                    float target = -0.9f * profile.topSpeed * profile.strafeEfficiency;
                    float reached = float.NaN;
                    foreach (ShipFlightSample sample in samples)
                    {
                        if (sample.time > flip && sample.velocity.x <= target)
                        {
                            reached = sample.time;
                            break;
                        }
                    }

                    Add(result, TurnaroundTime, "turnaround time", reached - flip, "s");
                    break;
                }

                case ShipScenarioKind.Dash:
                {
                    float tap = scenario.StepStart(1);
                    float end = scenario.Duration;
                    float cruise = SpeedAt(samples, tap);
                    float extra = Distance(samples, tap, end) - cruise * (end - tap);
                    Add(result, DashPeakSpeed, "dash peak speed", MaxSpeed(samples, tap, end), "u/s", expected: profile.dashSpeed);
                    Add(result, DashExtraDistance, "dash extra distance", extra, "u", targets.dashExtraDistance, true);
                    break;
                }

                case ShipScenarioKind.HoldBoost:
                {
                    float boosting = 0f;
                    float boostSpeed = 0f;
                    float previous = 0f;
                    foreach (ShipFlightSample sample in samples)
                    {
                        if (sample.boosting)
                        {
                            boosting += sample.time - previous;
                            if (sample.time > profile.dashDuration + profile.dashRecoverTime)
                                boostSpeed = Mathf.Max(boostSpeed, sample.Speed);
                        }

                        previous = sample.time;
                    }

                    float boostEnergy = profile.energyMax - profile.dashCost;
                    Add(result, BoostSpeed, "boosted speed", boostSpeed, "u/s", expected: profile.topSpeed * profile.boostSpeedMultiplier);
                    Add(result, BoostDuration, "boost duration", boosting, "s", targets.boostDuration, true,
                        expected: profile.boostDrainPerSecond > 0f ? boostEnergy / profile.boostDrainPerSecond : float.NaN);
                    break;
                }

                case ShipScenarioKind.Drift:
                {
                    float release = scenario.StepStart(1);
                    float atRelease = SpeedAt(samples, release);
                    ShipFlightSample last = samples[samples.Count - 1];
                    Vector2 releaseVelocity = VelocityAt(samples, release);
                    Add(result, DriftTopSpeed, "drift speed at release", atRelease, "u/s", expected: profile.driftMaxSpeed);
                    Add(result, DriftCarry, "speed carried after 1s coast", atRelease > 0f ? last.Speed / atRelease : 0f, "x",
                        expected: Mathf.Pow(Mathf.Max(0f, 1f - profile.driftDrag * ShipFlightSimulator.DefaultDeltaTime), 1f / ShipFlightSimulator.DefaultDeltaTime));
                    Add(result, DriftSlip, "velocity turn while coasting", Vector2.Angle(releaseVelocity, last.velocity), "°", expected: 0f);
                    break;
                }

                case ShipScenarioKind.Slalom:
                {
                    float minX = float.MaxValue, maxX = float.MinValue;
                    foreach (ShipFlightSample sample in samples)
                    {
                        minX = Mathf.Min(minX, sample.position.x);
                        maxX = Mathf.Max(maxX, sample.position.x);
                    }

                    Add(result, AverageSpeed, "average speed", Distance(samples, 0f, float.MaxValue) / samples[samples.Count - 1].time, "u/s");
                    Add(result, WeaveWidth, "weave width", maxX - minX, "u");
                    break;
                }
                case ShipScenarioKind.Carve:
                {
                    float swing = scenario.StepStart(1);
                    float atSwing = SpeedAt(samples, swing);
                    Add(result, CarveSpeedKept, "speed kept through 90° swing", atSwing > 0f ? MinSpeed(samples, swing, float.MaxValue) / atSwing : 0f, "x");
                    Add(result, CarveTime, "time to new heading", FirstVelocityWithin(samples, Vector2.right, 10f, swing) - swing, "s");
                    break;
                }

                case ShipScenarioKind.TurnAtSpeed:
                {
                    float flick = scenario.StepStart(1);
                    float atFlick = SpeedAt(samples, flick);
                    float targetHeading = ShipFlightModel.HeadingOf(scenario.Steps[1].aim);
                    Add(result, TurnSpeedLoss, "speed lost turning", atFlick > 0f ? 1f - MinSpeed(samples, flick, float.MaxValue) / atFlick : 0f, "x");
                    Add(result, TurnAtSpeedTime, "90° turn at speed", FirstHeadingWithin(samples, targetHeading, 5f, flick) - flick, "s");
                    break;
                }

                case ShipScenarioKind.DriftSteer:
                {
                    float turn = scenario.StepStart(1);
                    Add(result, DriftSwingTime, "slide swings to nose", FirstVelocityWithin(samples, Vector2.right, 15f, turn) - turn, "s");
                    break;
                }

                case ShipScenarioKind.WallGraze:
                {
                    // Contact = first step the sideways (into-wall) velocity collapses.
                    float contact = float.NaN;
                    float bounce = 0f;
                    foreach (ShipFlightSample sample in samples)
                    {
                        if (float.IsNaN(contact) && sample.time > 0.1f && sample.velocity.x < 0.5f * profile.topSpeed * 0.5f && sample.position.x > 2f)
                            contact = sample.time;
                        if (!float.IsNaN(contact))
                            bounce = Mathf.Max(bounce, -sample.velocity.x);
                    }

                    float end = samples[samples.Count - 1].time;
                    float slide = 0f;
                    int count = 0;
                    foreach (ShipFlightSample sample in samples)
                    {
                        if (sample.time >= end - 0.4f)
                        {
                            slide += sample.velocity.y;
                            count++;
                        }
                    }

                    float freeSlide = profile.topSpeed * Mathf.Sqrt(0.5f);
                    Add(result, WallSlide, "speed kept sliding along wall", count > 0 && freeSlide > 0f ? slide / count / freeSlide : 0f, "x");
                    Add(result, WallBounce, "bounce-back speed", bounce, "u/s");
                    break;
                }
            }

            return result;
        }

        private static float MinSpeed(IReadOnlyList<ShipFlightSample> samples, float from, float to)
        {
            float min = float.MaxValue;
            foreach (ShipFlightSample sample in samples)
            {
                if (sample.time > from && sample.time <= to)
                    min = Mathf.Min(min, sample.Speed);
            }

            return min == float.MaxValue ? 0f : min;
        }

        private static float FirstVelocityWithin(IReadOnlyList<ShipFlightSample> samples, Vector2 direction, float degrees, float after)
        {
            foreach (ShipFlightSample sample in samples)
            {
                if (sample.time > after && sample.Speed > 0.5f && Vector2.Angle(sample.velocity, direction) <= degrees)
                    return sample.time;
            }

            return float.NaN;
        }

        private static float FirstHeadingWithin(IReadOnlyList<ShipFlightSample> samples, float heading, float degrees, float after)
        {
            foreach (ShipFlightSample sample in samples)
            {
                if (sample.time > after && Mathf.Abs(Mathf.DeltaAngle(sample.heading, heading)) <= degrees)
                    return sample.time;
            }

            return float.NaN;
        }

        /// <summary>With a constant-acceleration ramp, the time to reach a fraction of top speed.</summary>
        private static float ExpectedTimeToFraction(float rampTime, float fraction) => rampTime * fraction;

        private static void Add(ShipScenarioResult result, string id, string label, float value, string unit,
            float target = float.NaN, bool higherIsBetter = false, float expected = float.NaN)
        {
            result.metrics.Add(new ShipFlightMetric
            {
                id = id,
                label = label,
                value = value,
                unit = unit,
                hasTarget = !float.IsNaN(target) && target > 0f,
                target = float.IsNaN(target) ? 0f : target,
                higherIsBetter = higherIsBetter,
                expected = expected
            });
        }

        private static float FirstTimeAtLeast(IReadOnlyList<ShipFlightSample> samples, float speed, float after)
        {
            foreach (ShipFlightSample sample in samples)
            {
                if (sample.time >= after && sample.Speed >= speed)
                    return sample.time - after;
            }

            return float.NaN;
        }

        private static float FirstTimeAtMost(IReadOnlyList<ShipFlightSample> samples, float speed, float after)
        {
            foreach (ShipFlightSample sample in samples)
            {
                if (sample.time > after && sample.Speed <= speed)
                    return sample.time;
            }

            return float.NaN;
        }

        private static float MaxSpeed(IReadOnlyList<ShipFlightSample> samples, float from, float to)
        {
            float max = 0f;
            foreach (ShipFlightSample sample in samples)
            {
                if (sample.time >= from && sample.time <= to)
                    max = Mathf.Max(max, sample.Speed);
            }

            return max;
        }

        private static float SteadySpeed(IReadOnlyList<ShipFlightSample> samples)
        {
            float end = samples[samples.Count - 1].time;
            float sum = 0f;
            int count = 0;
            foreach (ShipFlightSample sample in samples)
            {
                if (sample.time >= end - 0.3f)
                {
                    sum += sample.Speed;
                    count++;
                }
            }

            return count > 0 ? sum / count : 0f;
        }

        private static float SpeedAt(IReadOnlyList<ShipFlightSample> samples, float time) => VelocityAt(samples, time).magnitude;

        private static Vector2 VelocityAt(IReadOnlyList<ShipFlightSample> samples, float time)
        {
            Vector2 velocity = Vector2.zero;
            foreach (ShipFlightSample sample in samples)
            {
                if (sample.time > time + 0.0001f)
                    break;
                velocity = sample.velocity;
            }

            return velocity;
        }

        private static float Distance(IReadOnlyList<ShipFlightSample> samples, float from, float to)
        {
            float distance = 0f;
            Vector2? previous = null;
            foreach (ShipFlightSample sample in samples)
            {
                if (sample.time < from - 0.0001f)
                {
                    previous = sample.position;
                    continue;
                }

                if (sample.time > to + 0.0001f)
                    break;

                if (previous.HasValue)
                    distance += Vector2.Distance(previous.Value, sample.position);
                previous = sample.position;
            }

            return distance;
        }

        private static void EvaluateTurn(IReadOnlyList<ShipFlightSample> samples, float targetHeading, out float settle, out float overshoot, out float peakRate)
        {
            settle = float.NaN;
            overshoot = 0f;
            peakRate = 0f;

            // Direction of travel is the sign of the first meaningful turn; overshoot is any travel past the target.
            float direction = 0f;
            foreach (ShipFlightSample sample in samples)
            {
                peakRate = Mathf.Max(peakRate, Mathf.Abs(sample.angularVelocity));
                if (direction == 0f && Mathf.Abs(sample.angularVelocity) > 1f)
                    direction = Mathf.Sign(sample.angularVelocity);

                float error = Mathf.DeltaAngle(sample.heading, targetHeading);
                if (direction != 0f && Mathf.Abs(error) < 90f)
                    overshoot = Mathf.Max(overshoot, -error * direction);

                if (Mathf.Abs(error) <= k_TurnSettleDegrees)
                {
                    if (float.IsNaN(settle))
                        settle = sample.time;
                }
                else
                {
                    settle = float.NaN;
                }
            }
        }
    }
}
