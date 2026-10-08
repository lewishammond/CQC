using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CQC.Game.Physics;
using CQC.Game.Weapons;
using NUnit.Framework;
using Unity.Collections;
using Unity.U2D.Physics;
using UnityEditor;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Ship.Tests.PhysicsParity
{
    [AutoStaticsCleanup]
    public partial class PhysicsParityTests
    {
        private const string k_ShipPrefabPath = "Assets/Prefabs/Ships/Ship-Aries.prefab";
        private const string k_BulletPrefabPath = "Assets/Prefabs/Bullet.prefab";
        private const float k_PositionTolerance = 0.05f;
        private const float k_RotationTolerance = 1f;
        private const float k_LinearVelocityTolerance = 0.05f;
        private const float k_AngularVelocityTolerance = 2f;
        private const float k_ContactTolerance = 0.01f;

        private static PhysicsBaseline s_Baseline;
        private readonly List<Object> m_Created = new();

        private static PhysicsBaseline Baseline => s_Baseline ??= JsonUtility.FromJson<PhysicsBaseline>(File.ReadAllText(PhysicsBaseline.Path));

        private static IEnumerable<string> FlightNames => Baseline.flights.Select(flight => flight.name);
        private static IEnumerable<string> BulletNames => Baseline.bullets.Select(bullet => bullet.name);

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in m_Created)
            {
                if (created != null)
                    Object.DestroyImmediate(created);
            }

            m_Created.Clear();
        }

        [Test]
        public void ShipMass_MatchesBaseline()
        {
            PhysicsBody body = Instantiate(k_ShipPrefabPath).GetComponent<PhysicsPose>().body;

            Assert.That(body.mass, Is.EqualTo(Baseline.shipMass).Within(0.01f));
            Assert.That(body.rotationalInertia, Is.EqualTo(Baseline.shipInertia).Within(Baseline.shipInertia * 0.01f));
            Assert.That(Vector2.Distance(body.localCenterOfMass, Baseline.shipCenterOfMass), Is.LessThan(0.005f));
        }

        [TestCaseSource(nameof(FlightNames))]
        public void ShipFlight_MatchesBaseline(string scenarioName)
        {
            FlightScenario expected = Baseline.flights.Single(flight => flight.name == scenarioName);
            GameObject ship = Instantiate(k_ShipPrefabPath);
            PhysicsBody body = ship.GetComponent<PhysicsPose>().body;
            var movement = ship.GetComponent<ShipMovement>();
            typeof(ShipMovement)
                .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(movement, null);
            movement.SetFlightAssist(expected.flightAssist);

            for (int step = 0; step < expected.samples.Count; step++)
            {
                movement.UpdateMovement(expected.rotationInput[step], expected.moveInput[step]);
                PhysicsStepper2D.Step(Baseline.fixedDeltaTime);
                AssertSample(expected.samples[step], body, $"{scenarioName} step {step}");
            }
        }

        /// <summary>
        /// Re-records the flight samples in the baseline from the current flight model, keeping each scenario's inputs.
        /// Run by hand after an intentional handling change; review the JSON diff before committing.
        /// </summary>
        [Test, Explicit("Rewrites physics-baseline.json")]
        public void RecordFlightBaselines()
        {
            PhysicsBaseline baseline = JsonUtility.FromJson<PhysicsBaseline>(File.ReadAllText(PhysicsBaseline.Path));
            foreach (FlightScenario flight in baseline.flights)
            {
                GameObject ship = Instantiate(k_ShipPrefabPath);
                PhysicsBody body = ship.GetComponent<PhysicsPose>().body;
                var movement = ship.GetComponent<ShipMovement>();
                typeof(ShipMovement)
                    .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(movement, null);
                movement.SetFlightAssist(flight.flightAssist);

                for (int step = 0; step < flight.samples.Count; step++)
                {
                    movement.UpdateMovement(flight.rotationInput[step], flight.moveInput[step]);
                    PhysicsStepper2D.Step(baseline.fixedDeltaTime);
                    flight.samples[step] = new BodySample
                    {
                        position = body.position,
                        rotation = body.rotation.degrees,
                        linearVelocity = body.linearVelocity,
                        angularVelocity = body.angularVelocity
                    };
                }

                Object.DestroyImmediate(ship);
            }

            File.WriteAllText(PhysicsBaseline.Path, JsonUtility.ToJson(baseline, true));
            s_Baseline = null;
        }

        [TestCaseSource(nameof(BulletNames))]
        public void BulletFlightAndHit_MatchBaseline(string scenarioName)
        {
            BulletScenario expected = Baseline.bullets.Single(bullet => bullet.name == scenarioName);
            PhysicsShape target = expected.hasTarget ? CreateStaticBox(expected.targetPosition) : default;
            PhysicsBody body = LaunchBullet(expected.launchAngle, out PhysicsShape bulletShape);

            int hitStep = -1;
            for (int step = 0; step < 60 && hitStep < 0; step++)
            {
                PhysicsStepper2D.Step(Baseline.fixedDeltaTime);
                if (step < expected.samples.Count && (expected.hitStep < 0 || step < expected.hitStep))
                    AssertSample(expected.samples[step], body, $"{scenarioName} step {step}");

                if (!target.isValid || !TryGetContact(bulletShape, out PhysicsShape.Contact contact))
                    continue;

                hitStep = step;
                PhysicsShape.ContactManifold manifold = contact.manifold;
                Vector2 intoBullet = contact.shapeB == bulletShape ? manifold.normal : -manifold.normal;
                Assert.That(Vector2.Distance(manifold[0].pointA, expected.hitPoint), Is.LessThan(k_ContactTolerance * 2f), "hit point");
                Assert.That(Vector2.Distance(intoBullet, expected.bulletNormal), Is.LessThan(k_ContactTolerance), "bullet normal");
                Assert.That(Vector2.Distance(-intoBullet, expected.targetNormal), Is.LessThan(k_ContactTolerance), "target normal");
            }

            if (expected.hitStep < 0)
                Assert.That(hitStep, Is.EqualTo(-1));
            else
                Assert.That(hitStep, Is.InRange(expected.hitStep, expected.hitStep + 1));
        }

        [Test]
        public void ContactCallbacks_ArriveOncePerHit()
        {
            PhysicsShape target = CreateStaticBox(new Vector2(3f, 0.2f));
            var counter = target.body.transformObject.gameObject.AddComponent<ContactCounter>();
            PhysicsArea targetArea = counter.GetComponent<PhysicsArea>();
            targetArea.callbackSource = PhysicsArea.CallbackSourceType.Area;
            targetArea.callbackTarget = counter;
            targetArea.ApplyDefinition();
            LaunchBullet(0f, out _);

            for (int step = 0; step < 20; step++)
                PhysicsStepper2D.Step(Baseline.fixedDeltaTime);

            Assert.That(counter.BeginCount, Is.EqualTo(1));
        }

        [Test]
        public void Bullet_IgnoresOwnerOnlyWhileOverlappingIt()
        {
            GameObject owner = CreateStaticBoxObject(Vector2.zero, new Vector2(2f, 2f));
            PhysicsArea ownerArea = owner.GetComponent<PhysicsArea>();
            int ownerGroup = PhysicsContactGroups.CreateNoContactGroup();
            PhysicsContactGroups.SetGroup(ownerArea, ownerGroup);

            GameObject bulletObject = Instantiate(k_BulletPrefabPath);
            var bullet = bulletObject.GetComponent<Bullet>();
            PhysicsShape bulletShape = bulletObject.GetComponentInChildren<PhysicsArea>().shape;
            var launch = new GameObject("Launch");
            m_Created.Add(launch);

            bullet.StartFire(launch.transform, Baseline.bulletSpeed, 10f, new BulletOwner(owner.GetComponent<PhysicsPose>().body, ownerGroup));
            Assert.That(bulletShape.contactFilter.groupIndex, Is.EqualTo(ownerGroup));

            PhysicsStepper2D.Step(Baseline.fixedDeltaTime);
            Assert.That(TryGetContact(bulletShape, out _), Is.False, "The bullet touched its owner while it left it.");
            Assert.That(bulletShape.contactFilter.groupIndex, Is.EqualTo(ownerGroup));

            for (int step = 0; step < 10; step++)
                PhysicsStepper2D.Step(Baseline.fixedDeltaTime);

            Assert.That(bulletShape.contactFilter.groupIndex, Is.EqualTo(0), "The bullet did not restore collisions with its owner.");
            bulletObject.SetActive(false);
        }

        private PhysicsBody LaunchBullet(float launchAngle, out PhysicsShape shape)
        {
            GameObject bullet = Instantiate(k_BulletPrefabPath);
            bullet.GetComponent<Bullet>().enabled = false;
            PhysicsArea area = bullet.GetComponentInChildren<PhysicsArea>();
            area.callbackSource = PhysicsArea.CallbackSourceType.Off;
            area.ApplyDefinition();
            shape = area.shape;

            PhysicsBody body = bullet.GetComponent<PhysicsPose>().body;
            PhysicsRotate rotation = PhysicsRotate.FromDegrees(launchAngle);
            bullet.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 0f, launchAngle));
            body.transform = new PhysicsTransform(Vector2.zero, rotation);
            body.linearVelocity = rotation.direction * Baseline.bulletSpeed;
            return body;
        }

        private PhysicsShape CreateStaticBox(Vector2 position)
        {
            return CreateStaticBoxObject(position, Vector2.one).GetComponent<PhysicsArea>().shape;
        }

        private GameObject CreateStaticBoxObject(Vector2 position, Vector2 size)
        {
            var target = new GameObject("ParityTarget");
            m_Created.Add(target);
            target.transform.position = position;
            target.AddComponent<PhysicsPose>();
            var area = target.AddComponent<PhysicsAreaPolygon>();
            area.geometry = PolygonGeometry.CreateBox(size, 0f);
            area.ApplyGeometry();
            return target;
        }

        private static bool TryGetContact(PhysicsShape shape, out PhysicsShape.Contact touching)
        {
            touching = default;
            NativeArray<PhysicsShape.Contact> contacts = shape.GetContacts(Allocator.Temp);
            bool found = false;
            foreach (PhysicsShape.Contact contact in contacts)
            {
                if (contact.manifold.pointCount > 0)
                {
                    touching = contact;
                    found = true;
                    break;
                }
            }

            if (contacts.IsCreated)
                contacts.Dispose();

            return found;
        }

        private static void AssertSample(BodySample expected, PhysicsBody body, string label)
        {
            Assert.That(Vector2.Distance(body.position, expected.position), Is.LessThan(k_PositionTolerance), $"{label} position");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(body.rotation.degrees, expected.rotation)), Is.LessThan(k_RotationTolerance), $"{label} rotation");
            Assert.That(Vector2.Distance(body.linearVelocity, expected.linearVelocity), Is.LessThan(k_LinearVelocityTolerance), $"{label} linear velocity");
            Assert.That(Mathf.Abs(body.angularVelocity - expected.angularVelocity), Is.LessThan(k_AngularVelocityTolerance), $"{label} angular velocity");
        }

        private GameObject Instantiate(string prefabPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.That(prefab, Is.Not.Null, prefabPath);
            GameObject instance = Object.Instantiate(prefab);
            m_Created.Add(instance);
            return instance;
        }

        private sealed class ContactCounter : MonoBehaviour, PhysicsAreaCallbacks.IContactCallback
        {
            public int BeginCount { get; private set; }

            public void OnContactBegin2D(PhysicsAreaCallbacks.ContactBeginEvent beginEvent) => BeginCount++;

            public void OnContactEnd2D(PhysicsAreaCallbacks.ContactEndEvent endEvent)
            {
            }
        }
    }
}
