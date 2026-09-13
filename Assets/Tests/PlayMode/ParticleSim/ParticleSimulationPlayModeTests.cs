using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.Tilemaps;
using UnityEngine.TestTools;

namespace CQC.Game.ParticleSim.Tests
{
    public sealed class ParticleSimulationPlayModeTests
    {
        private readonly List<GameObject> m_CreatedObjects = new();
        private readonly List<Object> m_CreatedAssets = new();
        private Spawner m_Spawner;
        private IObjectPool<GameObject> m_ParticlePool;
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
            m_ParticlePool = CreateParticlePool();
            m_Spawner.SetParticlePool(m_ParticlePool);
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
        }

        [UnityTest]
        public IEnumerator Particle_ExpiresAndReturnsToPool()
        {
            m_Spawner.Spawn(Params(lifetime: 0.05f));
            Assert.That(m_Spawner.ActiveParticleCount, Is.EqualTo(1));

            yield return new WaitForSeconds(0.15f);

            Assert.That(m_Spawner.ActiveParticleCount, Is.Zero);
            Assert.That(m_ParticlePool.CountInactive, Is.GreaterThanOrEqualTo(1));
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
            m_Spawner.Spawn(parameters, Color.red);

            yield return new WaitForSeconds(0.2f);

            var particle = ActiveParticles().Single();
            Assert.That(particle.transform.position.x, Is.GreaterThan(0.1f));
            Assert.That(Mathf.Abs(particle.transform.position.y), Is.LessThan(0.05f));
            Assert.That(particle.transform.localScale.x, Is.InRange(0.25f, 0.95f));
            Assert.That(particle.transform.position.z, Is.EqualTo(parameters.CenterPos.z).Within(0.001f),
                "Lifetime must not move a 2D particle along the camera axis.");
            Assert.That(particle.Renderer.color, Is.EqualTo(Color.white),
                "Colour over life must be evaluated by the Shader Graph, not written per renderer each frame.");
            Assert.That(particle.Renderer.sharedMaterial.shader.name,
                Is.EqualTo("Shader Graphs/CPU Particle SRP Batcher"));
            Assert.That(particle.Renderer.sharedMaterial.GetColor("_ParticleStartColour"),
                Is.EqualTo(Color.red),
                "A fresh burst's runtime start colour must reach the instanced render material.");
            var colourLut = particle.Renderer.sharedMaterial.GetTexture("_ColourOverLifetime") as Texture2D;
            Assert.That(colourLut, Is.Not.Null);
            var midpoint = colourLut.GetPixelBilinear(0.5f, 0.5f);
            Assert.That(midpoint.b, Is.GreaterThan(0.1f));
            Assert.That(midpoint.a, Is.InRange(0.25f, 0.75f));
        }

        [Test]
        public void SpawnShapes_SupportPointCircleAndBoxIncludingEdges()
        {
            var center = new Vector3(3f, -2f, 0f);

            var point = Params(count: 8, lifetime: 10f, speed: 0f);
            point.CenterPos = center;
            point.Shape = Spawner.SpawnShape.Point;
            m_Spawner.Spawn(point);
            Assert.That(ActiveParticles().All(p => Vector2.Distance(p.transform.position, center) < 0.001f), Is.True);
            m_Spawner.Stop(true);

            var circle = Params(count: 24, lifetime: 10f, speed: 0f);
            circle.CenterPos = center;
            circle.Shape = Spawner.SpawnShape.Circle;
            circle.Radius = 2f;
            circle.FromEdge = true;
            m_Spawner.Spawn(circle);
            Assert.That(ActiveParticles().All(p => Mathf.Abs(Vector2.Distance(p.transform.position, center) - 2f) < 0.001f), Is.True);
            m_Spawner.Stop(true);

            var box = Params(count: 32, lifetime: 10f, speed: 0f);
            box.CenterPos = center;
            box.Shape = Spawner.SpawnShape.Box;
            box.BoxSize = new Vector2(4f, 2f);
            box.FromEdge = true;
            m_Spawner.Spawn(box);
            Assert.That(ActiveParticles().All(p =>
            {
                var local = (Vector2)(p.transform.position - center);
                var inside = Mathf.Abs(local.x) <= 2.001f && Mathf.Abs(local.y) <= 1.001f;
                var onEdge = Mathf.Abs(Mathf.Abs(local.x) - 2f) < 0.001f || Mathf.Abs(Mathf.Abs(local.y) - 1f) < 0.001f;
                return inside && onEdge;
            }), Is.True);
        }

        [UnityTest]
        public IEnumerator CollisionToggle_BouncesOffWorldCollider2D()
        {
            var wall = Track(new GameObject("Particle Collision Wall"));
            wall.transform.position = new Vector3(1f, 0f, 0f);
            var collider = wall.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.1f, 10f);
            Physics2D.SyncTransforms();

            m_Spawner.ConfigureCollisions(true, ~0, 0.05f, 1f);
            var parameters = Params(lifetime: 1f, speed: 10f, size: 1f);
            parameters.Direction = Spawner.DirectionShape.Line;
            parameters.DirectionAngle = 0f;
            m_Spawner.Spawn(parameters);

            yield return new WaitForSeconds(0.3f);

            var particle = ActiveParticles().Single();
            Assert.That(particle.transform.position.x, Is.LessThan(0.8f),
                "The particle crossed the world collider instead of bouncing.");
        }

        [UnityTest]
        public IEnumerator CollisionJobs_SupportCircleCapsuleAndEdgePhysicsShapes()
        {
            var circleObject = Track(new GameObject("Circle Collision Shape"));
            circleObject.transform.position = new Vector3(1f, 0f, 0f);
            var circle = circleObject.AddComponent<CircleCollider2D>();
            circle.radius = 0.3f;
            yield return AssertBouncesOff(circle, "CircleCollider2D");

            var capsuleObject = Track(new GameObject("Capsule Collision Shape"));
            capsuleObject.transform.position = new Vector3(1f, 0f, 0f);
            var capsule = capsuleObject.AddComponent<CapsuleCollider2D>();
            capsule.size = new Vector2(0.2f, 2f);
            capsule.direction = CapsuleDirection2D.Vertical;
            yield return AssertBouncesOff(capsule, "CapsuleCollider2D");

            var edgeObject = Track(new GameObject("Edge Collision Shape"));
            edgeObject.transform.position = new Vector3(1f, 0f, 0f);
            var edge = edgeObject.AddComponent<EdgeCollider2D>();
            edge.points = new[] { new Vector2(0f, -1f), new Vector2(0f, 1f) };
            yield return AssertBouncesOff(edge, "EdgeCollider2D");
        }

        [UnityTest]
        public IEnumerator CollisionJobs_BounceOffConcavePolygonGeometry()
        {
            var polygonObject = Track(new GameObject("Concave Polygon Collision Shape"));
            polygonObject.transform.position = new Vector3(1f, 0f, 0f);
            var polygon = polygonObject.AddComponent<PolygonCollider2D>();
            polygon.points = new[]
            {
                new Vector2(-0.1f, -1f), new Vector2(0.1f, -1f),
                new Vector2(0.1f, -0.25f), new Vector2(0.45f, -0.25f),
                new Vector2(0.45f, 0.25f), new Vector2(0.1f, 0.25f),
                new Vector2(0.1f, 1f), new Vector2(-0.1f, 1f)
            };
            yield return AssertBouncesOff(polygon, "concave PolygonCollider2D");
        }

        [UnityTest]
        public IEnumerator CollisionJobs_BounceOffCustomColliderWorldSpacePolygonGeometry()
        {
            var customObject = Track(new GameObject("Custom Collision Shape"));
            var custom = customObject.AddComponent<CustomCollider2D>();
            var customShapes = new PhysicsShapeGroup2D(1, 4);
            // CustomCollider2D owns world-space PhysicsShape2D geometry. Unlike the
            // component-backed collider types, its GameObject transform is not applied
            // by GetShapes, so build this test wall at its intended world position.
            customShapes.AddPolygon(new List<Vector2>
            {
                new(0.9f, -1f), new(1.1f, -1f), new(1.1f, 1f), new(0.9f, 1f)
            });
            custom.SetCustomShapes(customShapes);
            yield return AssertBouncesOff(custom, "CustomCollider2D");
        }

        [UnityTest]
        public IEnumerator CollisionJobs_BounceOffCompositeColliderGeometry()
        {
            var compositeObject = Track(new GameObject("Composite Collision Shape"));
            compositeObject.transform.position = new Vector3(1f, 0f, 0f);
            var body = compositeObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            var composite = compositeObject.AddComponent<CompositeCollider2D>();
            var compositeSource = compositeObject.AddComponent<BoxCollider2D>();
            compositeSource.size = new Vector2(0.2f, 2f);
            compositeSource.compositeOperation = Collider2D.CompositeOperation.Merge;
            composite.GenerateGeometry();
            yield return AssertBouncesOff(composite, "CompositeCollider2D");
        }

        [UnityTest]
        public IEnumerator CollisionJobs_BounceOffTilemapColliderGeometry()
        {
            var gridObject = Track(new GameObject("Tilemap Collision Grid", typeof(Grid)));
            var tilemapObject = Track(new GameObject("Tilemap Collision Shape",
                typeof(Tilemap), typeof(TilemapRenderer), typeof(TilemapCollider2D)));
            tilemapObject.transform.SetParent(gridObject.transform);
            tilemapObject.transform.position = new Vector3(0f, -0.5f, 0f);
            var tilemap = tilemapObject.GetComponent<Tilemap>();
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.colliderType = Tile.ColliderType.Grid;
            m_CreatedAssets.Add(tile);
            tilemap.SetTile(new Vector3Int(1, 0, 0), tile);
            var tilemapCollider = tilemapObject.GetComponent<TilemapCollider2D>();
            tilemapCollider.ProcessTilemapChanges();
            // TilemapCollider2D publishes its rebuilt physics geometry on the physics
            // loop. Give it one fixed step before the particle snapshot is requested.
            yield return new WaitForFixedUpdate();
            yield return AssertBouncesOff(tilemapCollider, "TilemapCollider2D");
        }

        [UnityTest]
        public IEnumerator CollisionSnapshot_RefreshesComplexGeometryOnFixedUpdate()
        {
            var polygonObject = Track(new GameObject("Changing Polygon Collision Shape"));
            polygonObject.transform.position = new Vector3(4f, 0f, 0f);
            var polygon = polygonObject.AddComponent<PolygonCollider2D>();
            polygon.points = new[]
            {
                new Vector2(-0.1f, -0.1f), new Vector2(0.1f, -0.1f),
                new Vector2(0.1f, 0.1f), new Vector2(-0.1f, 0.1f)
            };

            m_Spawner.ConfigureCollisions(true, ~0, 0.05f, 1f);
            m_Spawner.RefreshCollisionWorld();

            // Change both the transform and the polygon vertices after the initial
            // snapshot. The next physics tick must rebuild the world-space geometry.
            polygonObject.transform.position = new Vector3(1f, 0f, 0f);
            polygon.points = new[]
            {
                new Vector2(-0.1f, -1f), new Vector2(0.1f, -1f),
                new Vector2(0.1f, 1f), new Vector2(-0.1f, 1f)
            };
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();

            var parameters = Params(lifetime: 1f, speed: 10f, size: 1f);
            parameters.CenterPos = new Vector3(0f, 0.75f, 0f);
            parameters.Direction = Spawner.DirectionShape.Line;
            parameters.DirectionAngle = 0f;
            m_Spawner.Spawn(parameters);

            yield return new WaitForSeconds(0.3f);

            var particle = ActiveParticles().Single();
            Assert.That(particle.transform.position.x, Is.LessThan(0.85f),
                "The fixed-step snapshot did not pick up the polygon's changed transform and vertices.");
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
                    spawner.SetParticlePool(m_ParticlePool);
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
            Assert.That(m_ParticlePool.CountInactive, Is.GreaterThanOrEqualTo(3));
        }

        private IObjectPool<GameObject> CreateParticlePool()
        {
            IObjectPool<GameObject> pool = null;
            pool = new ObjectPool<GameObject>(
                () =>
                {
                    var instance = Track(new GameObject("Pooled Simulated Particle", typeof(SpriteRenderer), typeof(SimulatedParticle)));
                    instance.GetComponent<SpriteRenderer>().sprite = m_TestSprite;
                    instance.GetComponent<SimulatedParticle>().SetPool(pool);
                    instance.SetActive(false);
                    return instance;
                },
                instance => instance.SetActive(true),
                instance => instance.SetActive(false),
                Object.DestroyImmediate,
                collectionCheck: true,
                defaultCapacity: 32,
                maxSize: 256);
            return pool;
        }

        private IEnumerator AssertBouncesOff(Collider2D collider, string colliderName)
        {
            Physics2D.SyncTransforms();

            // New colliders publish their PhysicsShape2D geometry during the physics loop.
            // Waiting for that publication before taking the particle snapshot removes a
            // frame-order dependency between collider creation and the Burst collision job.
            yield return new WaitForFixedUpdate();

            m_Spawner.ConfigureCollisions(true, ~0, 0.05f, 1f);
            m_Spawner.RefreshCollisionWorld();

            // Refresh builds native world-space geometry asynchronously. Let the scheduled
            // build complete before the particle's first simulation step.
            yield return new WaitForFixedUpdate();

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
            Assert.That(particle.transform.position.x, Is.LessThan(0.85f),
                $"The particle crossed {colliderName} instead of bouncing from its extracted PhysicsShape2D geometry.");
            m_Spawner.Stop(true);
            collider.gameObject.SetActive(false);
            yield return null;
        }

        private IEnumerable<SimulatedParticle> ActiveParticles()
        {
            return m_CreatedObjects
                .Where(gameObject => gameObject && gameObject.activeSelf)
                .Select(gameObject => gameObject.GetComponent<SimulatedParticle>())
                .Where(particle => particle != null);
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
