using System.Reflection;
using CQC.Game.Physics;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    /// <summary>The crash grace window only dedupes crashes: back-to-back weapon hits must all land, shield and hull alike.</summary>
    public class ShipHealthGraceTests
    {
        private GameObject m_Ship;
        private ShipDamageProfile m_Profile;
        private ShipHealth m_Health;

        [SetUp]
        public void SetUp()
        {
            m_Profile = ScriptableObject.CreateInstance<ShipDamageProfile>();
            m_Profile.startingHealth = 100f;
            m_Profile.shieldCapacity = 10f;
            m_Profile.hitInvulnerability = 0.2f;
            m_Profile.criticalWallDamage = 0f;

            m_Ship = new GameObject("Ship");
            m_Health = m_Ship.AddComponent<ShipHealth>();
            var so = new SerializedObject(m_Health);
            so.FindProperty("profile").objectReferenceValue = m_Profile;
            so.ApplyModifiedPropertiesWithoutUndo();
            m_Health.ResetHealth();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Ship);
            Object.DestroyImmediate(m_Profile);
        }

        [Test]
        public void BackToBackBullets_AllHitTheShield()
        {
            m_Health.ApplyDamage(3f, ImpactSource.Bullet);
            m_Health.ApplyDamage(3f, ImpactSource.Bullet);
            m_Health.ApplyDamage(3f, ImpactSource.Bullet);

            Assert.That(m_Health.Shield.Charge, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void BackToBackBullets_AllHitTheHullOnceTheShieldBreaks()
        {
            m_Health.ApplyDamage(10f, ImpactSource.Bullet);
            m_Health.ApplyDamage(5f, ImpactSource.Bullet);
            m_Health.ApplyDamage(5f, ImpactSource.Bullet);

            Assert.That(m_Health.Shield.IsOnline, Is.False);
            Assert.That(m_Health.Current, Is.EqualTo(90f).Within(1e-4f));
        }

        [Test]
        public void BulletsDoNotGrantInvulnerability()
        {
            m_Health.ApplyDamage(3f, ImpactSource.Bullet);

            Assert.That(m_Health.IsInvulnerable, Is.False);
        }

        [Test]
        public void SecondCrashInsideTheGraceWindow_IsIgnored()
        {
            Crash(10f);
            Crash(10f);

            Assert.That(m_Health.Current, Is.EqualTo(90f).Within(1e-4f));
        }

        [Test]
        public void BulletRightAfterACrash_StillLands()
        {
            Crash(10f);
            m_Health.ApplyDamage(15f, ImpactSource.Bullet);

            Assert.That(m_Health.Current, Is.EqualTo(85f).Within(1e-4f));
        }

        [Test]
        public void SpawnProtection_StillBlocksBullets()
        {
            m_Health.GrantInvulnerability(5f);
            m_Health.ApplyDamage(3f, ImpactSource.Bullet);

            Assert.That(m_Health.Shield.Charge, Is.EqualTo(10f));
        }

        private void Crash(float damage)
        {
            typeof(ShipHealth).GetMethod("TakeDamage", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(m_Health, new object[] { damage, ImpactSource.Wall, false, Vector2.zero, Vector2.zero, null });
        }
    }
}
