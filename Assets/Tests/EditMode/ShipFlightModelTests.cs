using System.Collections.Generic;
using CQC.Game.Ship.Tuning;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    /// <summary>The solver does what the profile's stats promise, checked through the offline simulator.</summary>
    public class ShipFlightModelTests
    {
        private const float k_Dt = ShipFlightSimulator.DefaultDeltaTime;
        private const string k_AriesProfilePath = "Assets/Data/ShipMovement/Aries Movement.asset";

        private ShipMovementProfile profile;

        [SetUp]
        public void SetUp() => profile = ScriptableObject.CreateInstance<ShipMovementProfile>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(profile);

        private ShipScenarioResult Fly(ShipScenarioKind kind, ShipMovementProfile flown = null)
        {
            flown ??= profile;
            ShipFlightScenario scenario = ShipFlightScenarios.Get(kind);
            return ShipFlightMetrics.Evaluate(scenario, ShipFlightSimulator.Run(flown, scenario, k_Dt), flown, "sim");
        }

        [Test]
        public void Accelerate_ReachesNinetyPercentOfTopSpeedInAccelTime()
        {
            SetValue(profile, "accelCurve", 0f);
            ShipScenarioResult result = Fly(ShipScenarioKind.Accelerate);

            Assert.That(result.Get(ShipFlightMetrics.TimeToTopSpeed), Is.EqualTo(profile.accelTime).Within(2f * k_Dt));
            Assert.That(result.Get(ShipFlightMetrics.PeakSpeed), Is.EqualTo(profile.topSpeed).Within(profile.topSpeed * 0.01f));
        }

        [Test]
        public void Stop_ComesToRestWithinStopTime()
        {
            ShipScenarioResult result = Fly(ShipScenarioKind.Stop);

            Assert.That(result.Get(ShipFlightMetrics.StopTime), Is.EqualTo(profile.stopTime).Within(3f * k_Dt));
            // Front-loaded braking: shorter than a linear stop over the same time.
            Assert.That(result.Get(ShipFlightMetrics.StopDistance), Is.LessThan(0.5f * profile.topSpeed * profile.stopTime));
        }

        [Test]
        public void StrafeAndReverse_MatchTheirEfficiencies()
        {
            Assert.That(Fly(ShipScenarioKind.Strafe).Get(ShipFlightMetrics.SpeedRatio), Is.EqualTo(profile.strafeEfficiency).Within(0.01f));
            Assert.That(Fly(ShipScenarioKind.Reverse).Get(ShipFlightMetrics.SpeedRatio), Is.EqualTo(profile.reverseEfficiency).Within(0.01f));
        }

        [Test]
        public void Turn180_SettlesWithinTargetsAndRespectsTurnRateCap()
        {
            ShipScenarioResult result = Fly(ShipScenarioKind.Turn180);

            Assert.That(result.Get(ShipFlightMetrics.TurnTime), Is.LessThanOrEqualTo(profile.Targets.turn180Time));
            Assert.That(result.Get(ShipFlightMetrics.TurnOvershoot), Is.LessThanOrEqualTo(profile.Targets.turnOvershoot));
            // From rest the pivot multiplier legitimately lifts the cap.
            Assert.That(result.Get(ShipFlightMetrics.PeakTurnRate), Is.LessThanOrEqualTo(profile.maxTurnRate * profile.pivotTurnMultiplier + 0.01f));
        }

        [Test]
        public void Turn_IsStableAtAnyStiffness()
        {
            SetValue(profile, "turnSettleTime", 0.01f);
            SetValue(profile, "maxTurnRate", 100000f);
            SetValue(profile, "turnAuthority", 1000000f);
            SetValue(profile, "turnDamping", 1f);

            ShipScenarioResult result = Fly(ShipScenarioKind.Turn180);

            Assert.That(result.Get(ShipFlightMetrics.TurnOvershoot), Is.LessThan(0.5f));
            Assert.That(float.IsNaN(result.Get(ShipFlightMetrics.TurnTime)), Is.False);
        }

        [Test]
        public void Acceleration_ComesFromStatsNotBodyMass()
        {
            // The solver never sees body mass: identical stats must give identical flights, so a fractured (lighter)
            // hull handles the same. Weight comes only from the profile's mass scale and mass influence.
            SetValue(profile, "accelCurve", 0f);
            SetValue(profile, "momentumCarry", 0f);
            var state = new ShipFlightState { LinearVelocity = new Vector2(3f, 1f) };
            var input = new ShipFlightInput { Move = Vector2.right, Rotation = Vector2.up, BoostMultiplier = 1f };
            ShipFlightCommand a = ShipFlightModel.Solve(state, input, profile.CreateTuning(true), k_Dt);
            ShipFlightCommand b = ShipFlightModel.Solve(state, input, profile.CreateTuning(true), k_Dt);

            Assert.That(a.LinearVelocity, Is.EqualTo(b.LinearVelocity));
            float drag = Mathf.Log(10f) / profile.accelTime;
            float terminal = profile.topSpeed * profile.strafeEfficiency;
            float expected = terminal + (state.LinearVelocity.x - terminal) * Mathf.Exp(-drag * k_Dt);
            Assert.That(a.LinearVelocity.x, Is.EqualTo(expected).Within(0.0001f));
        }

        [Test]
        public void ThrustAuthority_CapsVelocityChangePerStep()
        {
            SetValue(profile, "thrustAuthority", 10f);
            var state = new ShipFlightState { LinearVelocity = new Vector2(0f, -10f) };
            var input = new ShipFlightInput { Move = Vector2.up, BoostMultiplier = 1f };
            ShipFlightCommand command = ShipFlightModel.Solve(state, input, profile.CreateTuning(true), k_Dt);

            Assert.That((command.LinearVelocity - state.LinearVelocity).magnitude, Is.EqualTo(profile.thrustAuthority * k_Dt).Within(0.001f));
            Assert.That(command.LinearAcceleration.magnitude, Is.EqualTo(profile.thrustAuthority).Within(0.01f));
        }

        [Test]
        public void Stagger_WeakensEnginesAfterAHit()
        {
            SetValue(profile, "thrustAuthority", 10f);
            var state = new ShipFlightState { LinearVelocity = new Vector2(0f, -10f) };
            var steady = new ShipFlightInput { Move = Vector2.up, Rotation = Vector2.right, BoostMultiplier = 1f };
            ShipFlightInput staggered = steady;
            staggered.Stagger01 = 1f;

            ShipFlightCommand a = ShipFlightModel.Solve(state, steady, profile.CreateTuning(true), k_Dt);
            ShipFlightCommand b = ShipFlightModel.Solve(state, staggered, profile.CreateTuning(true), k_Dt);

            Assert.That((b.LinearVelocity - state.LinearVelocity).magnitude,
                Is.EqualTo((a.LinearVelocity - state.LinearVelocity).magnitude * profile.staggerAuthority).Within(0.001f));
            Assert.That(Mathf.Abs(b.AngularVelocity), Is.LessThan(Mathf.Abs(a.AngularVelocity)));
        }

        [Test]
        public void HeavierShips_AccelerateSlowerWithMassInfluence()
        {
            SetValue(profile, "thrustAuthority", 12f);
            SetValue(profile, "massInfluence", 1f);
            SetValue(profile, "collisionMassScale", 1f);
            float light = Fly(ShipScenarioKind.Accelerate).Get(ShipFlightMetrics.TimeToTopSpeed);
            SetValue(profile, "collisionMassScale", 2f);
            float heavy = Fly(ShipScenarioKind.Accelerate).Get(ShipFlightMetrics.TimeToTopSpeed);

            Assert.That(heavy, Is.GreaterThan(light * 1.3f));
        }

        [Test]
        public void LowerTurnDamping_SwingsPastTheAim()
        {
            SetValue(profile, "turnDamping", 1f);
            float locked = Fly(ShipScenarioKind.Turn180).Get(ShipFlightMetrics.TurnOvershoot);
            SetValue(profile, "turnDamping", 0.45f);
            float loose = Fly(ShipScenarioKind.Turn180).Get(ShipFlightMetrics.TurnOvershoot);

            Assert.That(loose, Is.GreaterThan(locked + 2f));
        }

        [Test]
        public void Drift_ThrustsAlongNoseAndCoastsWithoutBraking()
        {
            SetValue(profile, "driftDrag", 0f);
            ShipScenarioResult result = Fly(ShipScenarioKind.Drift);

            Assert.That(result.Get(ShipFlightMetrics.DriftCarry), Is.EqualTo(1f).Within(0.001f));
            Assert.That(result.Get(ShipFlightMetrics.DriftSlip), Is.LessThan(0.5f), "coasting velocity should not follow the nose");
        }

        [Test]
        public void Dash_HitsDashSpeedThenBleedsBackToTopSpeed()
        {
            ShipFlightScenario scenario = ShipFlightScenarios.Get(ShipScenarioKind.Dash);
            List<ShipFlightSample> samples = ShipFlightSimulator.Run(profile, scenario, k_Dt);
            ShipScenarioResult result = ShipFlightMetrics.Evaluate(scenario, samples, profile, "sim");

            Assert.That(result.Get(ShipFlightMetrics.DashPeakSpeed), Is.EqualTo(profile.dashSpeed).Within(0.001f));
            Assert.That(samples[samples.Count - 1].Speed, Is.EqualTo(profile.topSpeed).Within(0.01f));
            Assert.That(result.Get(ShipFlightMetrics.DashExtraDistance), Is.GreaterThan(0f));
        }

        [Test]
        public void HoldBoost_LastsForRemainingEnergyOverDrain()
        {
            ShipScenarioResult result = Fly(ShipScenarioKind.HoldBoost);
            float expected = (profile.energyMax - profile.dashCost) / profile.boostDrainPerSecond;

            Assert.That(result.Get(ShipFlightMetrics.BoostDuration), Is.EqualTo(expected).Within(2f * k_Dt));
            Assert.That(result.Get(ShipFlightMetrics.BoostSpeed), Is.EqualTo(profile.topSpeed * profile.boostSpeedMultiplier).Within(0.05f));
        }

        [Test]
        public void Reversal_TurnsAroundQuickerWithMoreGrip()
        {
            SetValue(profile, "grip", 0.5f);
            float slippery = Fly(ShipScenarioKind.Reversal).Get(ShipFlightMetrics.TurnaroundTime);
            SetValue(profile, "grip", 2f);
            float grippy = Fly(ShipScenarioKind.Reversal).Get(ShipFlightMetrics.TurnaroundTime);

            Assert.That(grippy, Is.LessThan(slippery));
        }

        [Test]
        public void AriesProfile_MeetsEveryFeelTarget()
        {
            var aries = AssetDatabase.LoadAssetAtPath<ShipMovementProfile>(k_AriesProfilePath);
            Assert.That(aries, Is.Not.Null, k_AriesProfilePath);

            foreach (ShipFlightScenario scenario in ShipFlightScenarios.All)
            {
                if (scenario.RequiresWorld)
                    continue;
                ShipScenarioResult result = Fly(scenario.Kind, aries);
                Assert.That(result.Passed, Is.True, result.ToSummary());
            }
        }

        private static void SetValue(Object target, string fieldName, float value)
        {
            var serializedObject = new SerializedObject(target);
            serializedObject.FindProperty(fieldName).floatValue = value;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
