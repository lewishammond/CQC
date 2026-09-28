using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CQC.Game.Physics;
using NUnit.Framework;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.TestTools;

namespace CQC.Game.ParticleSim.Tests
{
    public sealed class ParticleSimulationPlayModeTests
    {
        private readonly List<GameObject> m_CreatedObjects = new();
        private readonly List<Object> m_CreatedAssets = new();
        private readonly List<PhysicsBody> m_CreatedBodies = new();
        private Spawner m_Spawner;
        private SpriteRenderer m_ParticlePrefab;
        private Sprite m_TestSprite;

        [SetUp]
        public void SetUp()
        {
            var spawnerObject = Track(new GameObject("Test Particle Spawner"));
            m_Spawner = spawnerObject.AddComponent<Spawner>();
            m_Spawner.Stop(true);
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            m_TestSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            m_CreatedAssets.Add(m_TestSprite);
            m_CreatedAssets.Add(texture);
            m_ParticlePrefab = CreateParticlePrefab();
            m_Spawner.ParticlePrefab = m_ParticlePrefab;
        }

        [TearDown]
        public void TearDown()
        {
            if (m_Spawner)
                m_Spawner.Stop(true);

            for (var i = m_CreatedObjects.Count - 1; i >= 0; i--)
            {
                if (m_CreatedObjects[i])
                    Object.DestroyImmediate(m_CreatedObjects[i]);
            }
            m_CreatedObjects.Clear();
            for (var i = m_CreatedAssets.Count - 1; i >= 0; i--)
            {
                if (m_CreatedAssets[i])
                    Object.DestroyImmediate(m_CreatedAssets[i]);
            }
            m_CreatedAssets.Clear();
            foreach (var body in m_CreatedBodies)
            {
                if (body.isValid)
                    body.Destroy();
            }
            m_CreatedBodies.Clear();
        }

        [UnityTest]
        public IEnumerator Particle_ExpiresAndReturnsToPool()
        {
            m_Spawner.Spawn(Params(lifetime: 0.05f));
            Assert.That(m_Spawner.ActiveParticleCount, Is.EqualTo(1));

            yield return new WaitForSeconds(0.15f);

            Assert.That(m_Spawner.ActiveParticleCount, Is.Zero);
            Assert.That(ActiveParticles(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Particle_AppliesMotionSizeAlphaAndColourOverLifetime()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.red, 0f), new GradientColorKey(Color.blue, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            m_Spawner.ConfigureVisuals(
                AnimationCurve.Linear(0f, 1f, 1f, 0.5f),
                AnimationCurve.Linear(0f, 1f, 1f, 0.25f),
                AnimationCurve.Linear(0f, 1f, 1f, 0f),
                gradient);

            var parameters = Params(lifetime: 0.5f, speed: 2f, size: 1f);
            parameters.Direction = Spawner.DirectionShape.Line;
            parameters.DirectionAngle = 0f;
            m_Spawner.Spawn(parameters, Color.white);

            yield return new WaitForSeconds(0.2f);

            var particle = ActiveParticles().Single();
            Assert.That(particle.Position.x, Is.GreaterThan(0.1f));
            Assert.That(Mathf.Abs(particle.Position.y), Is.LessThan(0.05f));
            Assert.That(particle.Size, Is.InRange(0.25f, 0.95f));
            Assert.That(particle.Position.z, Is.EqualTo(parameters.CenterPos.z).Within(0.001f),
                "Lifetime must not move a 2D particle along the camera axis.");
            var material = m_Spawner.RenderMaterial;
            Assert.That(material.shader.name,
                Is.EqualTo("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            var renderData = typeof(Spawner).GetField("m_RenderData",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.GetValue(m_Spawner);
            Assert.That(renderData, Is.Not.Null);
            var firstParticle = renderData.GetType().GetProperty("Item")
                ?.GetValue(renderData, new object[] { 0 });
            Assert.That(firstParticle, Is.Not.Null);
            var spriteColour = (Color)firstParticle.GetType().GetField("spriteColor")
                ?.GetValue(firstParticle);
            Assert.That(spriteColour.r, Is.GreaterThan(0.1f));
            Assert.That(spriteColour.b, Is.GreaterThan(0.1f),
                "The gradient must reach Unity's per-sprite colour field.");
            Assert.That(spriteColour.a, Is.InRange(0.25f, 0.75f));
        }

        [Test]
        public void SpawnShapes_SupportPointCircleAndBoxIncludingEdges()
        {
            var center = new Vector3(3f, -2f, 0f);

            var point = Params(count: 8, lifetime: 10f, speed: 0f);
            point.CenterPos = center;
            point.Shape = Spawner.SpawnShape.Point;
            m_Spawner.Spawn(point);
            Assert.That(ActiveParticles().All(p => Vector2.Distance(p.Position, center) < 0.001f), Is.True);
            m_Spawner.Stop(true);

            var circle = Params(count: 24, lifetime: 10f, speed: 0f);
            circle.CenterPos = center;
            circle.Shape = Spawner.SpawnShape.Circle;
            circle.Radius = 2f;
            circle.FromEdge = true;
            m_Spawner.Spawn(circle);
            Assert.That(ActiveParticles().All(p => Mathf.Abs(Vector2.Distance(p.Position, center) - 2f) < 0.001f), Is.True);
            m_Spawner.Stop(true);

            var box = Params(count: 32, lifetime: 10f, speed: 0f);
            box.CenterPos = center;
            box.Shape = Spawner.SpawnShape.Box;
            box.BoxSize = new Vector2(4f, 2f);
            box.FromEdge = true;
            m_Spawner.Spawn(box);
            Assert.That(ActiveParticles().All(p =>
            {
                var local = (Vector2)(p.Position - center);
                var inside = Mathf.Abs(local.x) <= 2.001f && Mathf.Abs(local.y) <= 1.001f;
                var onEdge = Mathf.Abs(Mathf.Abs(local.x) - 2f) < 0.001f || Mathf.Abs(Mathf.Abs(local.y) - 1f) < 0.001f;
                return inside && onEdge;
            }), Is.True);
        }

        [UnityTest]
        public IEnumerator CollisionToggle_BouncesOffWorldArea()
        {
            var wall = CreateArea<PhysicsAreaPolygon>("Particle Collision Wall", new Vector3(1f, 0f, 0f));
            wall.geometry = PolygonGeometry.CreateBox(new Vector2(0.1f, 10f), 0f);
            wall.ApplyGeometry();

            m_Spawner.ConfigureCollisions(true, ~0, 0.05f, 1f);
            var parameters = Params(lifetime: 1f, speed: 10f, size: 1f);
            parameters.Direction = Spawner.DirectionShape.Line;
            parameters.DirectionAngle = 0f;
            m_Spawner.Spawn(parameters);

            yield return new WaitForSeconds(0.3f);

            var particle = ActiveParticles().Single();
            Assert.That(particle.Position.x, Is.LessThan(0.8f),
                "The particle crossed the world area instead of bouncing.");
        }

        [UnityTest]
        public IEnumerator CollisionJobs_SupportCircleCapsuleAndSegmentAreas()
        {
            var circle = CreateArea<PhysicsAreaCircle>("Circle Collision Shape", new Vector3(1f, 0f, 0f));
            circle.geometry = CircleGeometry.Create(0.3f);
            circle.ApplyGeometry();
            yield return AssertBouncesOff(circle, "Physics Area Circle");

            var capsule = CreateArea<PhysicsAreaCapsule>("Capsule Collision Shape", new Vector3(1f, 0f, 0f));
            capsule.geometry = CapsuleGeometry.Create(new Vector2(0f, -0.9f), new Vector2(0f, 0.9f), 0.1f);
            capsule.ApplyGeometry();
            yield return AssertBouncesOff(capsule, "Physics Area Capsule");

            var segment = CreateArea<PhysicsAreaSegment>("Segment Collision Shape", new Vector3(1f, 0f, 0f));
            segment.geometry = SegmentGeometry.Create(new Vector2(0f, -1f), new Vector2(0f, 1f));
            segment.ApplyGeometry();
            yield return AssertBouncesOff(segment, "Physics Area Segment");
        }

        [UnityTest]
        public IEnumerator CollisionJobs_BounceOffConcaveContourGeometry()
        {
            var contour = CreateArea<PhysicsAreaContour>("Concave Contour Collision Shape", new Vector3(1f, 0f, 0f));
            contour.geometry = new ContourGroupGeometry(new[]
            {
                new ContourGeometry(new[]
                {
                    new Vector2(-0.1f, -1f), new Vector2(0.1f, -1f),
                    new Vector2(0.1f, -0.25f), new Vector2(0.45f, -0.25f),
                    new Vector2(0.45f, 0.25f), new Vector2(0.1f, 0.25f),
                    new Vector2(0.1f, 1f), new Vector2(-0.1f, 1f)
                })
            });
            contour.ApplyGeometry();
            yield return AssertBouncesOff(contour, "concave Physics Area Contour");
        }

        [UnityTest]
        public IEnumerator CollisionJobs_BounceOffScriptCreatedWorldSpaceShapes()
        {
            var body = PhysicsBody.Create(PhysicsStepper2D.World, PhysicsBodyDefinition.defaultDefinition);
            m_CreatedBodies.Add(body);
            var vertices = new[] { new Vector2(0.9f, -1f), new Vector2(1.1f, -1f), new Vector2(1.1f, 1f), new Vector2(0.9f, 1f) };
            body.CreateShape(PolygonGeometry.Create(vertices, 0f), PhysicsShapeDefinition.defaultDefinition);
            yield return AssertBouncesOff(null, "script-created PhysicsShape");
        }

        [UnityTest]
        public IEnumerator WorldQueries_SeeChangedAreaGeometryWithoutRefresh()
        {
            var polygon = CreateArea<PhysicsAreaPolygon>("Changing Polygon Collision Shape", new Vector3(4f, 0f, 0f));
            polygon.geometry = PolygonGeometry.CreateBox(new Vector2(0.2f, 0.2f), 0f);
            polygon.ApplyGeometry();

            m_Spawner.ConfigureCollisions(true, ~0, 0.05f, 1f);
            yield return new WaitForFixedUpdate();

            polygon.transform.position = new Vector3(1f, 0f, 0f);
            polygon.geometry = PolygonGeometry.CreateBox(new Vector2(0.2f, 2f), 0f);
            polygon.ApplyGeometry();
            yield return new WaitForFixedUpdate();

            var parameters = Params(lifetime: 1f, speed: 10f, size: 1f);
            parameters.CenterPos = new Vector3(0f, 0.75f, 0f);
            parameters.Direction = Spawner.DirectionShape.Line;
            parameters.DirectionAngle = 0f;
            m_Spawner.Spawn(parameters);

            yield return new WaitForSeconds(0.3f);

            var particle = ActiveParticles().Single();
            Assert.That(particle.Position.x, Is.LessThan(0.85f),
                "The particle query did not see the area's changed transform and geometry.");
        }

        [UnityTest]
        public IEnumerator Spawner_ReturnsToItsPoolAfterTheFinalParticleDies()
        {
            IObjectPool<GameObject> spawnerPool = null;
            spawnerPool = new ObjectPool<GameObject>(
                () =>
                {
                    var instance = Track(new GameObject("Pooled Spawner"));
                    var spawner = instance.AddComponent<Spawner>();
                    spawner.Stop(true);
                    spawner.SetPool(spawnerPool);
                    spawner.ParticlePrefab = m_ParticlePrefab;
                    instance.SetActive(false);
                    return instance;
                },
                instance => instance.SetActive(true),
                instance => instance.SetActive(false),
                Object.DestroyImmediate);

            var pooledSpawnerObject = spawnerPool.Get();
            var pooledSpawner = pooledSpawnerObject.GetComponent<Spawner>();
            pooledSpawnerObject.transform.position = new Vector3(2f, 1f, 0f);
            var parameters = Params(count: 3, lifetime: 0.05f, speed: 0f);
            parameters.CenterPos = pooledSpawnerObject.transform.position;
            pooledSpawner.Spawn(parameters);

            yield return new WaitForSeconds(0.15f);

            Assert.That(pooledSpawnerObject.activeSelf, Is.False);
            Assert.That(spawnerPool.CountInactive, Is.EqualTo(1));
            Assert.That(pooledSpawner.ActiveParticleCount, Is.Zero);
        }

        private SpriteRenderer CreateParticlePrefab()
        {
            var particlePrefab = Track(new GameObject("Particle Prefab", typeof(SpriteRenderer)));
            particlePrefab.SetActive(false);
            var renderer = particlePrefab.GetComponent<SpriteRenderer>();
            renderer.sprite = m_TestSprite;
            return renderer;
        }

        private T CreateArea<T>(string name, Vector3 position) where T : PhysicsArea
        {
            var areaObject = Track(new GameObject(name));
            areaObject.transform.position = position;
            areaObject.AddComponent<PhysicsPose>();
            return areaObject.AddComponent<T>();
        }

        private IEnumerator AssertBouncesOff(PhysicsArea area, string areaName)
        {
            yield return new WaitForFixedUpdate();

            m_Spawner.ConfigureCollisions(true, ~0, 0.05f, 1f);

            var parameters = Params(lifetime: 2f, speed: 10f, size: 1f);
            parameters.Direction = Spawner.DirectionShape.Line;
            parameters.DirectionAngle = 0f;
            m_Spawner.Spawn(parameters);

            // Use fixed ticks instead of wall-clock time: particle collision is fixed-step
            // driven, so this remains deterministic when a test run is under load.
            for (var tick = 0; tick < 15; tick++)
                yield return new WaitForFixedUpdate();

            // LateUpdate completes the previous simulation job before exposing particle
            // transforms; advance to it before sampling the final position.
            yield return null;

            var particle = ActiveParticles().Single();
            Assert.That(particle.Position.x, Is.LessThan(0.85f),
                $"The particle crossed {areaName} instead of bouncing from the physics world query.");
            m_Spawner.Stop(true);
            if (area != null)
                area.gameObject.SetActive(false);
            yield return null;
        }

        private List<Spawner.ParticleSnapshot> ActiveParticles()
        {
            var particles = new List<Spawner.ParticleSnapshot>();
            m_Spawner.GetActiveParticles(particles);
            return particles;
        }

        private GameObject Track(GameObject gameObject)
        {
            m_CreatedObjects.Add(gameObject);
            return gameObject;
        }

        private static Spawner.SpawnParams Params(int count = 1, float lifetime = 1f, float speed = 0f, float size = 1f)
        {
            return new Spawner.SpawnParams
            {
                Count = count,
                CenterPos = Vector3.zero,
                Shape = Spawner.SpawnShape.Point,
                Direction = Spawner.DirectionShape.Circle,
                MinMaxSpeed = new Vector2(speed, speed),
                MinMaxLifetime = new Vector2(lifetime, lifetime),
                MinMaxSize = new Vector2(size, size)
            };
        }
    }
}
