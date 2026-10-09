using System.Reflection;
using CQC.Game.Physics;
using CQC.Game.Ship.Tuning;
using NUnit.Framework;
using Unity.U2D.Physics;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    /// <summary>Each personality stat moves the flight in the direction its tooltip promises.</summary>
    public class ShipPersonalityTests
    {
        private const string k_ShipPrefabPath = "Assets/Prefabs/Ships/Ship-Aries.prefab";

        private ShipMovementProfile profile;

        [SetUp]
        public void SetUp() => profile = ScriptableObject.CreateInstance<ShipMovementProfile>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(profile);

        private float Metric(ShipScenarioKind kind, string id)
        {
            ShipFlightScenario scenario = ShipFlightScenarios.Get(kind);
            return ShipFlightMetrics.Evaluate(scenario, ShipFlightSimulator.Run(profile, scenario), profile, "sim").Get(id);
        }

        private float WithValue(string field, float value, ShipScenarioKind kind, string id)
        {
            SetValue(profile, field, value);
            return Metric(kind, id);
        }

        [Test]
        public void PunchyLaunch_RespondsFasterThanSlowBuild()
        {
            float punchy = WithValue("accelCurve", 1f, ShipScenarioKind.Accelerate, ShipFlightMetrics.ResponseTime);
            float build = WithValue("accelCurve", -1f, ShipScenarioKind.Accelerate, ShipFlightMetrics.ResponseTime);

            Assert.That(punchy, Is.LessThan(build));
        }

        [Test]
        public void AccelCurve_KeepsTotalRampCloseToAccelTime([Values(-1f, -0.5f, 0.5f, 1f)] float curve)
        {
            float topTime = WithValue("accelCurve", curve, ShipScenarioKind.Accelerate, ShipFlightMetrics.TimeToTopSpeed);

            Assert.That(topTime, Is.InRange(0.4f * profile.accelTime, 1.3f * profile.accelTime));
        }

        [Test]
        public void SlammingBrakes_StopShorterThanGliding()
        {
            float slam = WithValue("brakeCurve", 1f, ShipScenarioKind.Stop, ShipFlightMetrics.StopDistance);
            float glide = WithValue("brakeCurve", -1f, ShipScenarioKind.Stop, ShipFlightMetrics.StopDistance);

            Assert.That(slam, Is.LessThan(glide));
        }

        [Test]
        public void MomentumCarry_KeepsMoreSpeedThroughDirectionChange()
        {
            SetValue(profile, "turnSpeedPenalty", 0f);
            SetValue(profile, "grip", 2f);
            SetValue(profile, "thrustAuthority", 1000f);
            float carving = WithValue("momentumCarry", 1f, ShipScenarioKind.Carve, ShipFlightMetrics.CarveSpeedKept);
            float scrubbing = WithValue("momentumCarry", 0f, ShipScenarioKind.Carve, ShipFlightMetrics.CarveSpeedKept);

            Assert.That(carving, Is.GreaterThan(scrubbing + 0.05f));
        }

        [Test]
        public void TurnSpeedPenalty_BleedsSpeedInHardTurns()
        {
            float penalised = WithValue("turnSpeedPenalty", 0.6f, ShipScenarioKind.TurnAtSpeed, ShipFlightMetrics.TurnSpeedLoss);
            float free = WithValue("turnSpeedPenalty", 0f, ShipScenarioKind.TurnAtSpeed, ShipFlightMetrics.TurnSpeedLoss);

            Assert.That(penalised, Is.GreaterThan(free + 0.05f));
        }

        [Test]
        public void PivotMultiplier_TurnsFasterFromRest()
        {
            float pivot = WithValue("pivotTurnMultiplier", 2.5f, ShipScenarioKind.Turn180, ShipFlightMetrics.TurnTime);
            float plain = WithValue("pivotTurnMultiplier", 1f, ShipScenarioKind.Turn180, ShipFlightMetrics.TurnTime);

            Assert.That(pivot, Is.LessThan(plain));
        }

        [Test]
        public void HighSpeedTurnMultiplier_SwingsWideAtSpeed()
        {
            float sluggish = WithValue("highSpeedTurnMultiplier", 0.4f, ShipScenarioKind.TurnAtSpeed, ShipFlightMetrics.TurnAtSpeedTime);
            float nimble = WithValue("highSpeedTurnMultiplier", 1f, ShipScenarioKind.TurnAtSpeed, ShipFlightMetrics.TurnAtSpeedTime);

            Assert.That(sluggish, Is.GreaterThan(nimble));
        }

        [Test]
        public void WindUp_DelaysResponse()
        {
            float heavy = WithValue("inputWindUp", 0.2f, ShipScenarioKind.Accelerate, ShipFlightMetrics.TimeToTopSpeed);
            float instant = WithValue("inputWindUp", 0f, ShipScenarioKind.Accelerate, ShipFlightMetrics.TimeToTopSpeed);

            Assert.That(heavy, Is.GreaterThan(instant));
        }

        [Test]
        public void DriftSteering_SwingsSlideToNoseFaster()
        {
            float responsive = WithValue("driftSteering", 60f, ShipScenarioKind.DriftSteer, ShipFlightMetrics.DriftSwingTime);
            float committed = WithValue("driftSteering", 0f, ShipScenarioKind.DriftSteer, ShipFlightMetrics.DriftSwingTime);

            // NaN = the slide never swung round within the scenario, the most committed result possible.
            Assert.That(float.IsNaN(responsive), Is.False);
            Assert.That(float.IsNaN(committed) || responsive < committed, Is.True, $"responsive {responsive}s vs committed {committed}s");
        }

        [Test]
        public void DriftAssist_BleedsCoastingSpeed()
        {
            SetValue(profile, "driftDrag", 0f);
            float assisted = WithValue("driftAssist", 0.5f, ShipScenarioKind.Drift, ShipFlightMetrics.DriftCarry);
            float pure = WithValue("driftAssist", 0f, ShipScenarioKind.Drift, ShipFlightMetrics.DriftCarry);

            Assert.That(assisted, Is.LessThan(pure));
            Assert.That(pure, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void CollisionMassScale_ScalesBodyMassAndShipStillFlies()
        {
            GameObject ship = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(k_ShipPrefabPath));
            try
            {
                var movement = ship.GetComponent<ShipMovement>();
                typeof(ShipMovement).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(movement, null);
                SetValue(profile, "collisionMassScale", 3f);
                movement.SetMovementProfile(profile);
                PhysicsBody body = ship.GetComponent<PhysicsPose>().body;
                float authored = AssetDatabase.LoadAssetAtPath<GameObject>(k_ShipPrefabPath).GetComponent<PhysicsPose>().definition.massConfiguration.mass;

                Assert.That(body.mass, Is.EqualTo(authored * 3f).Within(authored * 0.01f));

                movement.UpdateMovement(Vector2.up, Vector2.up);
                PhysicsStepper2D.Step(Time.fixedDeltaTime);
                Assert.That(body.linearVelocity.y, Is.GreaterThan(0.3f), "heavier hull should still accelerate, just harder to push");
            }
            finally
            {
                Object.DestroyImmediate(ship);
            }
        }

        [Test]
        public void SlickWalls_KeepMoreSlideSpeedThanStickyWalls()
        {
            float slick = WallSlide(friction: 0f);
            float sticky = WallSlide(friction: 1f);

            Assert.That(slick, Is.GreaterThan(sticky + 0.05f));
        }

        private float WallSlide(float friction)
        {
            ShipFlightScenario scenario = ShipFlightScenarios.Get(ShipScenarioKind.WallGraze);
            GameObject ship = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(k_ShipPrefabPath));
            var wall = new GameObject("Wall");
            try
            {
                var movement = ship.GetComponent<ShipMovement>();
                typeof(ShipMovement).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(movement, null);
                SetValue(profile, "wallFriction", friction);
                movement.SetMovementProfile(profile);
                PhysicsBody body = ship.GetComponent<PhysicsPose>().body;

                ShipScenarioWall spec = scenario.Wall.Value;
                wall.transform.position = (Vector3)(body.position + spec.center);
                wall.AddComponent<PhysicsPose>();
                var area = wall.AddComponent<PhysicsAreaPolygon>();
                area.geometry = PolygonGeometry.CreateBox(spec.size, 0f);
                var shapeDefinition = area.definition;
                var material = shapeDefinition.surfaceMaterial;
                material.friction = friction;
                shapeDefinition.surfaceMaterial = material;
                area.definition = shapeDefinition;
                area.ApplyGeometry();

                Vector2 origin = ShipMovement.WorldCenterOfMass(body);
                var samples = new System.Collections.Generic.List<ShipFlightSample>();
                float dt = Time.fixedDeltaTime;
                int steps = Mathf.RoundToInt(scenario.Duration / dt);
                for (int i = 0; i < steps; i++)
                {
                    ShipFlightStep step = scenario.StepAt(i * dt);
                    movement.UpdateMovement(step.aim, step.move, step.boost);
                    PhysicsStepper2D.Step(dt);
                    samples.Add(new ShipFlightSample
                    {
                        time = (i + 1) * dt,
                        position = ShipMovement.WorldCenterOfMass(body) - origin,
                        velocity = body.linearVelocity,
                        heading = body.rotation.degrees
                    });
                }

                return ShipFlightMetrics.Evaluate(scenario, samples, profile, "real").Get(ShipFlightMetrics.WallSlide);
            }
            finally
            {
                Object.DestroyImmediate(ship);
                Object.DestroyImmediate(wall);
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
