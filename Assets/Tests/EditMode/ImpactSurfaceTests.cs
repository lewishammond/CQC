using System.Reflection;
using CQC.Game.Physics;
using CQC.Game.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    /// <summary>Shots must know whether they struck a ship's shield, its hull or something solid, so hits look and sound right.</summary>
    public class ImpactSurfaceTests
    {
        private const string k_ShipPrefabPath = "Assets/Prefabs/Ships/Ship-Aries.prefab";

        private GameObject m_Ship;
        private ShipHealth m_Health;
        private ImpactReceiver m_Receiver;

        [SetUp]
        public void SetUp()
        {
            m_Ship = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(k_ShipPrefabPath));
            m_Health = m_Ship.GetComponentInChildren<ShipHealth>(true);
            m_Receiver = m_Ship.GetComponentInChildren<ImpactReceiver>(true);
            Call(m_Health, "Awake");
            Call(m_Health, "OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            Call(m_Health, "OnDisable");
            Object.DestroyImmediate(m_Ship);
        }

        [Test]
        public void ChargedShield_IsTheSurfaceHit()
        {
            Assume.That(m_Health.Shield.IsOnline && m_Health.Shield.Charge > 0f, "Aries starts with a shield.");
            Assert.AreEqual(ImpactSurface.Shield, m_Receiver.Surface);
        }

        [Test]
        public void BrokenShield_LeavesTheHullExposed()
        {
            m_Health.Shield.Absorb(m_Health.Shield.Charge + 1f, Time.time, out _);
            Assert.AreEqual(ImpactSurface.Hull, m_Receiver.Surface);
        }

        [Test]
        public void ReceiverWithoutHealth_IsSolid()
        {
            Call(m_Health, "OnDisable");
            Assert.AreEqual(ImpactSurface.Solid, m_Receiver.Surface);
            Call(m_Health, "OnEnable");
        }

        [Test]
        public void DefaultJuice_PlaysTheBlastOnlyOnHulls()
        {
            var juice = ScriptableObject.CreateInstance<BulletImpactJuice>();
            try
            {
                Assert.IsTrue(juice.ShowsBlast(ImpactSurface.Hull));
                Assert.IsFalse(juice.ShowsBlast(ImpactSurface.Shield));
                Assert.IsFalse(juice.ShowsBlast(ImpactSurface.Solid));
                Assert.DoesNotThrow(() => juice.Play(ImpactSurface.Solid, Vector2.zero, Vector2.up, 5f));
            }
            finally
            {
                Object.DestroyImmediate(juice);
            }
        }

        private static void Call(Object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
