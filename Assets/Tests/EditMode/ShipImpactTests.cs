using System.Reflection;
using CQC.Game.Physics;
using NUnit.Framework;
using Unity.U2D.Physics;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    /// <summary>Real physics-world hits on the Aries hull: walls must bounce the ship back and glancing blows must spin it.</summary>
    public class ShipImpactTests
    {
        private const string k_ShipPrefabPath = "Assets/Prefabs/Ships/Ship-Aries.prefab";
        private const string k_ProfilePath = "Assets/Data/Ships/ShipMovement/Aries Movement.asset";

        private GameObject m_Ship;
        private GameObject m_Wall;
        private ShipMovement m_Movement;
        private ShipMovementProfile m_Profile;

        private PhysicsBody Body => m_Ship.GetComponent<PhysicsPose>().body;

        [SetUp]
        public void SetUp()
        {
            m_Profile = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ShipMovementProfile>(k_ProfilePath));
            m_Ship = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(k_ShipPrefabPath));
            m_Movement = m_Ship.GetComponent<ShipMovement>();
            typeof(ShipMovement).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(m_Movement, null);
            m_Movement.SetMovementProfile(m_Profile);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Ship);
            Object.DestroyImmediate(m_Profile);
            if (m_Wall != null)
                Object.DestroyImmediate(m_Wall);
        }

        [Test]
        public void HeadOnWallHit_BouncesBack()
        {
            // Flying up at top speed into a wall, still holding up: the hull should rebound, not stop dead.
            Vector2 aim = Vector2.up;
            Fly(aim, aim, 0.02f);
            AddWall(Body.position + new Vector2(0f, 4f), new Vector2(20f, 1f));
            PhysicsBody body = Body;
            body.linearVelocity = Vector2.up * m_Profile.topSpeed;

            float rebound = 0f;
            float awayTime = 0f;
            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < 60; i++)
            {
                Fly(aim, aim, dt);
                rebound = Mathf.Min(rebound, Body.linearVelocity.y);
                if (Body.linearVelocity.y < -0.5f)
                    awayTime += dt;
            }

            Debug.Log($"[ShipImpact] head-on rebound {-rebound:0.00} u/s, moving away for {awayTime:0.00}s");
            Assert.That(-rebound, Is.GreaterThan(m_Profile.topSpeed * m_Profile.bounciness * 0.6f), "should bounce off the wall");
            Assert.That(awayTime, Is.GreaterThan(0.15f), "the bounce should carry the ship away for a moment");
        }

        [Test]
        public void AngledNoseHit_SpinsTheShipThenAimRecovers()
        {
            // Nose 35° off the wall normal, sliding into it: the hit should knock the nose round, then the aim fights back.
            Vector2 aim = Quaternion.Euler(0f, 0f, -35f) * Vector2.up;
            PhysicsBody body = Body;
            body.rotation = PhysicsRotate.FromDegrees(ShipFlightModel.HeadingOf(aim));
            Fly(aim, Vector2.zero, 0.02f);
            AddWall(Body.position + new Vector2(0f, 3f), new Vector2(20f, 1f));
            body.linearVelocity = Vector2.up * m_Profile.topSpeed;

            float aimHeading = ShipFlightModel.HeadingOf(aim);
            float peakSpin = 0f;
            float peakKnock = 0f;
            float recoveredAt = -1f;
            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < 150; i++)
            {
                Fly(aim, Vector2.up, dt);
                peakSpin = Mathf.Max(peakSpin, Mathf.Abs(Body.angularVelocity));
                float off = Mathf.Abs(Mathf.DeltaAngle(Body.rotation.degrees, aimHeading));
                peakKnock = Mathf.Max(peakKnock, off);
                if (peakKnock > 10f && off < 5f && recoveredAt < 0f)
                    recoveredAt = (i + 1) * dt;
            }

            Debug.Log($"[ShipImpact] angled hit peak spin {peakSpin:0}°/s, knocked {peakKnock:0}° off aim, recovered at {recoveredAt:0.00}s");
            Assert.That(peakKnock, Is.InRange(30f, 120f), "a glancing hit should knock the nose round, not spin the ship out");
            Assert.That(recoveredAt, Is.GreaterThan(0f), "the aim should win the nose back");
        }

        private void Fly(Vector2 aim, Vector2 move, float dt)
        {
            m_Movement.UpdateMovement(aim, move);
            PhysicsStepper2D.Step(dt);
        }

        private void AddWall(Vector2 center, Vector2 size)
        {
            m_Wall = new GameObject("Wall");
            m_Wall.transform.position = center;
            m_Wall.AddComponent<PhysicsPose>();
            var area = m_Wall.AddComponent<PhysicsAreaPolygon>();
            area.geometry = PolygonGeometry.CreateBox(size, 0f);
            area.ApplyGeometry();
        }
    }
}
