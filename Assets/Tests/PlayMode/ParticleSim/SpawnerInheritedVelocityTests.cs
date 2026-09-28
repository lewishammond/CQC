using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CQC.Game.Physics;
using NUnit.Framework;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.TestTools;

namespace CQC.Game.ParticleSim.Tests
{
    /// <summary>
    /// Covers the two additions built for continuous, attached emitters (e.g. an engine flame):
    /// <see cref="Spawner.Emit(System.ReadOnlySpan{Spawner.ParticleEmission})"/>'s inherited
    /// velocity, and <see cref="Spawner.IgnoredBody"/> excluding one body from collision.
    /// </summary>
    public sealed class SpawnerInheritedVelocityTests
    {
        private readonly List<GameObject> m_CreatedObjects = new();
        private readonly List<Object> m_CreatedAssets = new();
        private Spawner m_Spawner;

        [SetUp]
        public void SetUp()
        {
            var spawnerObject = Track(new GameObject("Inherited Velocity Spawner"));
            m_Spawner = spawnerObject.AddComponent<Spawner>();
            m_Spawner.Stop(true);

            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            m_CreatedAssets.Add(sprite);
            m_CreatedAssets.Add(texture);

            var prefabObject = Track(new GameObject("Particle Prefab", typeof(SpriteRenderer)));
            prefabObject.SetActive(false);
            var renderer = prefabObject.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            m_Spawner.ParticlePrefab = renderer;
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
        public IEnumerator InheritedVelocity_MovesAParticleWithZeroDirectionalSpeed()
        {
            m_Spawner.Emit(new[]
            {
                new Spawner.ParticleEmission
                {
                    Position = Vector2.zero,
                    Velocity = Vector2.zero,
                    InheritedVelocity = new Vector2(5f, 0f),
                    Lifetime = 1f,
                    Size = 1f,
                    StartColour = Color.white
                }
            });

            yield return new WaitForSeconds(0.2f);

            var particle = ActiveParticles().Single();
            Assert.That(particle.Position.x, Is.GreaterThan(0.5f),
                "InheritedVelocity must move a particle even when Velocity is zero.");
        }

        [UnityTest]
        public IEnumerator IgnoredBody_LetsParticlesPassThroughItButStillBouncesOffOtherHulls()
        {
            var ownerWall = CreateWall("Owner Hull", new Vector3(1f, 0f, 0f));
            CreateWall("Other Hull", new Vector3(2f, 0f, 0f));

            m_Spawner.ConfigureCollisions(true, ~0, 0.05f, 1f);
            m_Spawner.IgnoredBody = ownerWall.GetComponent<PhysicsPose>().body;

            m_Spawner.Emit(new[]
            {
                new Spawner.ParticleEmission
                {
                    Position = Vector2.zero,
                    Velocity = Vector2.zero,
                    InheritedVelocity = new Vector2(10f, 0f),
                    Lifetime = 2f,
                    Size = 1f,
                    StartColour = Color.white
                }
            });

            var startTime = Time.time;
            var furthestX = 0f;
            var finalX = 0f;
            while (Time.time - startTime < 0.3f)
            {
                yield return null;
                finalX = ActiveParticles().Single().Position.x;
                furthestX = Mathf.Max(furthestX, finalX);
            }

            Assert.That(furthestX, Is.GreaterThan(1.2f),
                "The particle must pass through its own ignored owner hull at x=1.");
            Assert.That(furthestX, Is.LessThan(2.05f),
                "The particle must not cross the other hull at x=2.");
            Assert.That(finalX, Is.LessThan(furthestX - 0.2f),
                "The particle must travel back after bouncing off the other hull.");
        }

        private GameObject CreateWall(string name, Vector3 position)
        {
            var wallObject = Track(new GameObject(name));
            wallObject.transform.position = position;
            wallObject.AddComponent<PhysicsPose>();
            var area = wallObject.AddComponent<PhysicsAreaPolygon>();
            area.geometry = PolygonGeometry.CreateBox(new Vector2(0.1f, 10f), 0f);
            area.ApplyGeometry();
            return wallObject;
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
    }
}
