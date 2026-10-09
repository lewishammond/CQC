using CQC.Game.Physics;
using NUnit.Framework;
using System.Reflection;
using Unity.U2D.Physics;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    public class ShipMovementTests
    {
        private GameObject shipObject;
        private PhysicsPose pose;
        private ShipMovement movement;
        private ShipMovementProfile profile;

        private PhysicsBody Body => pose.body;

        [SetUp]
        public void SetUp()
        {
            shipObject = new GameObject("ShipMovementTestShip");
            shipObject.SetActive(false);

            pose = shipObject.AddComponent<PhysicsPose>();
            PhysicsBodyDefinition definition = PhysicsBodyDefinition.defaultDefinition;
            definition.type = PhysicsBody.BodyType.Dynamic;
            definition.gravityScale = 0f;
            definition.linearDamping = 0f;
            definition.angularDamping = 0f;
            definition.massOverride = PhysicsBody.MassOverride.All;
            definition.massConfiguration = PhysicsBody.MassConfiguration.defaultConfiguration;
            pose.definition = definition;

            movement = shipObject.AddComponent<ShipMovement>();
            profile = ScriptableObject.CreateInstance<ShipMovementProfile>();
            SetObjectReference(movement, "pose", pose);
            SetObjectReference(movement, "movementProfile", profile);
            InvokeAwake(movement);
            movement.enabled = true;

            shipObject.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            SetWorldPaused(false);

            if (shipObject != null)
            {
                Object.DestroyImmediate(shipObject);
            }

            if (profile != null)
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void MovementProfile_IsRequiredAndLoaded()
        {
            Assert.That(movement.enabled, Is.True);
            Assert.That(movement.FlightAssistOn, Is.True);
            Assert.That(movement.Energy01, Is.EqualTo(1f));
            Assert.That(Body.isValid, Is.True);
        }

        [Test]
        public void Movement_UsesInputDirection()
        {
            movement.UpdateMovement(Vector2.up, Vector2.right);
            SimulatePhysics();

            Assert.That(Body.linearVelocity.x, Is.GreaterThan(0f));
            Assert.That(Mathf.Abs(Body.linearVelocity.y), Is.LessThan(0.001f));
        }

        [Test]
        public void Strafing_IsSlowerThanFlyingNoseFirst()
        {
            for (int i = 0; i < 250; i++)
            {
                movement.UpdateMovement(Vector2.up, Vector2.up);
                SimulatePhysics();
            }

            float alignedSpeed = Body.linearVelocity.magnitude;

            PhysicsBody body = Body;
            body.linearVelocity = Vector2.zero;
            for (int i = 0; i < 250; i++)
            {
                movement.UpdateMovement(Vector2.up, Vector2.right);
                SimulatePhysics();
            }

            float strafeSpeed = Body.linearVelocity.magnitude;

            Assert.That(alignedSpeed, Is.EqualTo(profile.topSpeed).Within(0.1f));
            Assert.That(strafeSpeed, Is.EqualTo(profile.topSpeed * profile.strafeEfficiency).Within(0.1f));
        }

        [Test]
        public void Movement_ClampsLinearSpeedToSafetyCap()
        {
            PhysicsBody body = Body;
            body.linearVelocity = Vector2.one * 100f;
            SetWorldPaused(true);

            movement.UpdateMovement(Vector2.up, Vector2.zero);
            SimulatePhysics();

            float cap = Mathf.Max(profile.topSpeed, profile.driftMaxSpeed, profile.dashSpeed);
            Assert.That(Body.linearVelocity.magnitude, Is.EqualTo(cap).Within(0.001f));
        }

        [Test]
        public void FlightAssistOn_BrakesLinearVelocityWhenInputIsReleased()
        {
            PhysicsBody body = Body;
            body.linearVelocity = Vector2.right * 5f;

            movement.UpdateMovement(Vector2.zero, Vector2.zero);
            SimulatePhysics();

            Assert.That(Body.linearVelocity.magnitude, Is.LessThan(5f));
        }

        [Test]
        public void FlightAssistOff_KeepsVelocityWithoutDrag()
        {
            SetValue(profile, "driftDrag", 0f);
            movement.SetFlightAssist(false);
            PhysicsBody body = Body;
            body.linearVelocity = Vector2.right * 5f;

            movement.UpdateMovement(Vector2.zero, Vector2.zero);
            SimulatePhysics();

            Assert.That(Body.linearVelocity.magnitude, Is.EqualTo(5f).Within(0.001f));
        }

        [Test]
        public void FlightAssistOff_ThrustsAlongTheStick()
        {
            movement.SetFlightAssist(false);

            movement.UpdateMovement(Vector2.up, Vector2.right);
            SimulatePhysics();

            Assert.That(Body.linearVelocity.x, Is.GreaterThan(0f));
            Assert.That(Mathf.Abs(Body.linearVelocity.y), Is.LessThan(0.001f));
        }

        [Test]
        public void MoveInput_NeverTurnsTheShip([Values(true, false)] bool flightAssist)
        {
            movement.SetFlightAssist(flightAssist);

            for (int i = 0; i < 30; i++)
            {
                movement.UpdateMovement(Vector2.zero, i < 15 ? Vector2.right : Vector2.down);
                SimulatePhysics();
            }

            Assert.That(Mathf.Abs(Mathf.DeltaAngle(Body.rotation.degrees, 0f)), Is.LessThan(0.01f));
            Assert.That(Body.linearVelocity.sqrMagnitude, Is.GreaterThan(1f));
        }

        [Test]
        public void NoAimInput_BrakesAngularVelocity()
        {
            PhysicsBody body = Body;
            body.angularVelocity = 100f;

            movement.UpdateMovement(Vector2.zero, Vector2.zero);
            SimulatePhysics();

            Assert.That(Mathf.Abs(Body.angularVelocity), Is.LessThan(100f));
        }

        [Test]
        public void SpinFromAHit_IsAmplifiedAndStaggersTheEngines()
        {
            movement.UpdateMovement(Vector2.up, Vector2.zero);
            SimulatePhysics();

            // A glancing hit leaves the hull spinning faster than the engines asked for.
            PhysicsBody body = Body;
            body.angularVelocity = 100f;
            movement.UpdateMovement(Vector2.up, Vector2.zero);
            SimulatePhysics();

            Assert.That(movement.Stagger01, Is.GreaterThan(0f));
            Assert.That(Body.angularVelocity, Is.GreaterThan(100f * profile.impactSpin * 0.9f));
        }

        [Test]
        public void ImpactSpin_IsNotClippedByTheTurnRateCap()
        {
            var state = new ShipFlightState { AngularVelocity = 1200f };
            var input = new ShipFlightInput { BoostMultiplier = 1f };
            ShipFlightCommand command = ShipFlightModel.Solve(state, input, profile.CreateTuning(true), Time.fixedDeltaTime);

            Assert.That(command.AngularVelocity, Is.GreaterThan(profile.maxTurnRate * profile.pivotTurnMultiplier));
            Assert.That(command.AngularVelocity, Is.LessThan(1200f));
        }

        [Test]
        public void Rotation_TurnsTowardDesiredDirection()
        {
            PhysicsBody body = Body;
            body.rotation = PhysicsRotate.FromDegrees(90f);

            movement.UpdateMovement(Vector2.up, Vector2.zero);
            SimulatePhysics();

            Assert.That(Body.angularVelocity, Is.LessThan(0f));
        }

        [Test]
        public void Rotation_SettlesOnAimWithinTarget()
        {
            PhysicsBody body = Body;
            body.rotation = PhysicsRotate.FromDegrees(90f);

            int steps = Mathf.CeilToInt(profile.Targets.turn180Time / Time.fixedDeltaTime);
            for (int i = 0; i < steps; i++)
            {
                movement.UpdateMovement(Vector2.up, Vector2.zero);
                SimulatePhysics();
            }

            Assert.That(Mathf.Abs(Mathf.DeltaAngle(Body.rotation.degrees, 0f)), Is.LessThan(5f));
        }

        [Test]
        public void BoostPress_DashesAtDashSpeed()
        {
            movement.UpdateMovement(Vector2.right, Vector2.right, true);
            SimulatePhysics();

            Assert.That(movement.IsDashing, Is.True);
            Assert.That(Body.linearVelocity.x, Is.EqualTo(profile.dashSpeed).Within(0.01f));
            Assert.That(movement.Energy01, Is.LessThan(1f));
        }

        [Test]
        public void ShipWithoutMovementInput_ReceivesNoForces()
        {
            PhysicsBody body = Body;
            body.linearVelocity = Vector2.right * 5f;

            SimulatePhysics();

            Assert.That(Body.linearVelocity.magnitude, Is.EqualTo(5f).Within(0.001f));
        }

        private static void SetValue(Object target, string fieldName, float value)
        {
            SerializedObject serializedObject = new SerializedObject(target);
            SerializedProperty property = serializedObject.FindProperty(fieldName);
            if (property.propertyType == SerializedPropertyType.Boolean)
                property.boolValue = value != 0f;
            else
                property.floatValue = value;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectReference(Object target, string fieldName, Object value)
        {
            SerializedObject serializedObject = new SerializedObject(target);
            serializedObject.FindProperty(fieldName).objectReferenceValue = value;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void InvokeAwake(ShipMovement target)
        {
            typeof(ShipMovement)
                .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(target, null);
        }

        private static void SetWorldPaused(bool paused)
        {
            PhysicsWorld world = PhysicsStepper2D.World;
            world.paused = paused;
        }

        private static void SimulatePhysics()
        {
            PhysicsStepper2D.Step(Time.fixedDeltaTime);
        }
    }
}
