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
            ConfigureProfile();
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
            Assert.That(Body.isValid, Is.True);
        }

        [Test]
        public void Movement_UsesInputDirectionForForce()
        {
            movement.UpdateMovement(Vector2.up, Vector2.right);
            SimulatePhysics();

            Assert.That(Body.linearVelocity.x, Is.GreaterThan(0f));
            Assert.That(Mathf.Abs(Body.linearVelocity.y), Is.LessThan(0.001f));
        }

        [Test]
        public void MovementAssistCurve_UsesFacingDotProduct()
        {
            movement.UpdateMovement(Vector2.up, Vector2.up);
            SimulatePhysics();
            float alignedSpeed = Body.linearVelocity.magnitude;

            PhysicsBody body = Body;
            body.linearVelocity = Vector2.zero;
            body.rotation = PhysicsRotate.FromDegrees(180f);
            movement.UpdateMovement(Vector2.down, Vector2.up);
            SimulatePhysics();
            float opposedSpeed = Body.linearVelocity.magnitude;

            Assert.That(alignedSpeed, Is.GreaterThan(opposedSpeed));
            Assert.That(opposedSpeed, Is.GreaterThan(0f));
        }

        [Test]
        public void Movement_ClampsLinearSpeedToProfileMaximum()
        {
            PhysicsBody body = Body;
            body.linearVelocity = Vector2.one * 100f;
            SetWorldPaused(true);

            movement.UpdateMovement(Vector2.up, Vector2.zero);
            SimulatePhysics();

            Assert.That(Body.linearVelocity.magnitude, Is.EqualTo(10f).Within(0.001f));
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
        public void FlightAssistOff_UsesProfileLinearOffStrength()
        {
            SetFloat(profile, "linearFlightAssistOffStrength", 0f);
            movement.SetFlightAssist(false);
            PhysicsBody body = Body;
            body.linearVelocity = Vector2.right * 5f;

            movement.UpdateMovement(Vector2.zero, Vector2.zero);
            SimulatePhysics();

            Assert.That(Body.linearVelocity.magnitude, Is.EqualTo(5f).Within(0.001f));
        }

        [Test]
        public void FlightAssistOn_BrakesAngularVelocityWhenInputIsReleased()
        {
            PhysicsBody body = Body;
            body.angularVelocity = 100f;

            movement.UpdateMovement(Vector2.zero, Vector2.zero);
            SimulatePhysics();

            Assert.That(Mathf.Abs(Body.angularVelocity), Is.LessThan(100f));
        }

        [Test]
        public void FlightAssistOff_UsesProfileRotationalOffStrength()
        {
            SetFloat(profile, "rotationalFlightAssistOffStrength", 0f);
            movement.SetFlightAssist(false);
            PhysicsBody body = Body;
            body.angularVelocity = 100f;

            movement.UpdateMovement(Vector2.zero, Vector2.zero);
            SimulatePhysics();

            Assert.That(Mathf.Abs(Body.angularVelocity), Is.EqualTo(100f).Within(0.001f));
        }

        [Test]
        public void Rotation_AppliesTorqueTowardDesiredDirection()
        {
            PhysicsBody body = Body;
            body.rotation = PhysicsRotate.FromDegrees(90f);

            movement.UpdateMovement(Vector2.up, Vector2.zero);
            SimulatePhysics();

            Assert.That(Body.angularVelocity, Is.LessThan(0f));
        }

        [Test]
        public void ShipWithoutMovementInput_ReceivesNoForces()
        {
            PhysicsBody body = Body;
            body.linearVelocity = Vector2.right * 5f;

            SimulatePhysics();

            Assert.That(Body.linearVelocity.magnitude, Is.EqualTo(5f).Within(0.001f));
        }

        private void ConfigureProfile()
        {
            SetFloat(profile, "torqueStrength", 10f);
            SetFloat(profile, "dampingPercent", 0.91f);
            SetFloat(profile, "rotationDeadZone", 2f);
            SetFloat(profile, "maxTorque", 10f);
            SetFloat(profile, "maxAngularVelocity", 720f);
            SetFloat(profile, "angularVelocityDeadZone", 0.5f);
            SetFloat(profile, "thrustStrength", 500f);
            SetFloat(profile, "maxSpeed", 10f);
            SetFloat(profile, "linearDamping", 3f);
            SetFloat(profile, "linearVelocityDeadZone", 0.05f);
            SetFloat(profile, "linearFlightAssistOnStrength", 3f);
            SetFloat(profile, "linearFlightAssistOffStrength", 0f);
            SetFloat(profile, "rotationalFlightAssistOnStrength", 1f);
            SetFloat(profile, "rotationalFlightAssistOffStrength", 0.3f);
        }

        private static void SetFloat(Object target, string fieldName, float value)
        {
            SerializedObject serializedObject = new SerializedObject(target);
            serializedObject.FindProperty(fieldName).floatValue = value;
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
