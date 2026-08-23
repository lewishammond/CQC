using NUnit.Framework;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Game.Ship.Tests
{
    public class ShipMovementTests
    {
        private GameObject shipObject;
        private Rigidbody2D rigidbody;
        private ShipMovement movement;
        private ShipMovementProfile profile;
        private SimulationMode2D previousSimulationMode;

        [SetUp]
        public void SetUp()
        {
            previousSimulationMode = Physics2D.simulationMode;
            Physics2D.simulationMode = SimulationMode2D.Script;

            shipObject = new GameObject("ShipMovementTestShip");
            shipObject.SetActive(false);

            rigidbody = shipObject.AddComponent<Rigidbody2D>();
            rigidbody.gravityScale = 0f;
            rigidbody.bodyType = RigidbodyType2D.Dynamic;
            rigidbody.linearDamping = 0f;
            rigidbody.angularDamping = 0f;

            movement = shipObject.AddComponent<ShipMovement>();
            profile = ScriptableObject.CreateInstance<ShipMovementProfile>();
            ConfigureProfile();
            SetObjectReference(movement, "rb", rigidbody);
            SetObjectReference(movement, "movementProfile", profile);
            InvokeAwake(movement);
            movement.enabled = true;

            shipObject.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            Physics2D.simulationMode = previousSimulationMode;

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
        }

        [Test]
        public void Movement_UsesInputDirectionForForce()
        {
            movement.UpdateMovement(Vector2.up, Vector2.right);
            SimulatePhysics();

            Assert.That(rigidbody.linearVelocity.x, Is.GreaterThan(0f));
            Assert.That(Mathf.Abs(rigidbody.linearVelocity.y), Is.LessThan(0.001f));
        }

        [Test]
        public void MovementAssistCurve_UsesFacingDotProduct()
        {
            movement.UpdateMovement(Vector2.up, Vector2.up);
            SimulatePhysics();
            float alignedSpeed = rigidbody.linearVelocity.magnitude;

            rigidbody.linearVelocity = Vector2.zero;
            shipObject.transform.rotation = Quaternion.Euler(0f, 0f, 180f);
            movement.UpdateMovement(Vector2.down, Vector2.up);
            SimulatePhysics();
            float OpposedSpeed = rigidbody.linearVelocity.magnitude;

            Assert.That(alignedSpeed, Is.GreaterThan(OpposedSpeed));
            Assert.That(OpposedSpeed, Is.GreaterThan(0f));
        }

        [Test]
        public void Movement_ClampsLinearSpeedToProfileMaximum()
        {
            rigidbody.linearVelocity = Vector2.one * 100f;

            movement.UpdateMovement(Vector2.up, Vector2.zero);

            Assert.That(rigidbody.linearVelocity.magnitude, Is.EqualTo(10f).Within(0.001f));
        }

        [Test]
        public void FlightAssistOn_BrakesLinearVelocityWhenInputIsReleased()
        {
            rigidbody.linearVelocity = Vector2.right * 5f;

            movement.UpdateMovement(Vector2.zero, Vector2.zero);
            SimulatePhysics();

            Assert.That(rigidbody.linearVelocity.magnitude, Is.LessThan(5f));
        }

        [Test]
        public void FlightAssistOff_UsesProfileLinearOffStrength()
        {
            SetFloat(profile, "linearFlightAssistOffStrength", 0f);
            movement.SetFlightAssist(false);
            rigidbody.linearVelocity = Vector2.right * 5f;

            movement.UpdateMovement(Vector2.zero, Vector2.zero);
            SimulatePhysics();

            Assert.That(rigidbody.linearVelocity.magnitude, Is.EqualTo(5f).Within(0.001f));
        }

        [Test]
        public void FlightAssistOn_BrakesAngularVelocityWhenInputIsReleased()
        {
            rigidbody.angularVelocity = 100f;

            movement.UpdateMovement(Vector2.zero, Vector2.zero);
            SimulatePhysics();

            Assert.That(Mathf.Abs(rigidbody.angularVelocity), Is.LessThan(100f));
        }

        [Test]
        public void FlightAssistOff_UsesProfileRotationalOffStrength()
        {
            SetFloat(profile, "rotationalFlightAssistOffStrength", 0f);
            movement.SetFlightAssist(false);
            rigidbody.angularVelocity = 100f;

            movement.UpdateMovement(Vector2.zero, Vector2.zero);
            SimulatePhysics();

            Assert.That(Mathf.Abs(rigidbody.angularVelocity), Is.EqualTo(100f).Within(0.001f));
        }

        [Test]
        public void Rotation_AppliesTorqueTowardDesiredDirection()
        {
            rigidbody.rotation = 90f;

            movement.UpdateMovement(Vector2.up, Vector2.zero);
            SimulatePhysics();

            Assert.That(rigidbody.angularVelocity, Is.LessThan(0f));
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
            SetBool(profile, "flightAssist", true);
        }

        private static void SetFloat(Object target, string fieldName, float value)
        {
            SerializedObject serializedObject = new SerializedObject(target);
            serializedObject.FindProperty(fieldName).floatValue = value;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(Object target, string fieldName, bool value)
        {
            SerializedObject serializedObject = new SerializedObject(target);
            serializedObject.FindProperty(fieldName).boolValue = value;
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

        private static void SimulatePhysics()
        {
            Physics2D.Simulate(Time.fixedDeltaTime);
        }
    }
}
