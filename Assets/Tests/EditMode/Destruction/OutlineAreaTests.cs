using CQC.Game.Physics;
using NUnit.Framework;
using Unity.Collections;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Destruction.Tests
{
    public class OutlineAreaTests
    {
        private GameObject m_Object;

        [TearDown]
        public void TearDown()
        {
            if (m_Object != null)
                Object.DestroyImmediate(m_Object);
        }

        [Test]
        public void Skin_StaysInWorldUnitsOnAScaledTransform()
        {
            OutlineArea area = CreateUnitSquare(new Vector3(13.48f, 1f, 1f));

            Assert.That(area.shapeCount, Is.GreaterThan(0));
            foreach (PhysicsShape shape in area)
                Assert.That(shape.polygonGeometry.radius, Is.EqualTo(PhysicsDefaults2D.PolygonRadius).Within(0.00001f));
        }

        [Test]
        public void Surface_IsOneSkinOutsideTheOutline()
        {
            CreateUnitSquare(new Vector3(13.48f, 1f, 1f));
            var input = new PhysicsQuery.CastRayInput { origin = new Vector2(0f, -2f), translation = Vector2.up * 4f };

            NativeArray<PhysicsQuery.WorldCastResult> hits = PhysicsStepper2D.World.CastRay(input, PhysicsQuery.QueryFilter.defaultFilter);
            try
            {
                Assert.That(hits.Length, Is.GreaterThan(0));
                Assert.That(hits[0].point.y, Is.EqualTo(-0.5f - PhysicsDefaults2D.PolygonRadius).Within(0.001f));
            }
            finally
            {
                if (hits.IsCreated)
                    hits.Dispose();
            }
        }

        private OutlineArea CreateUnitSquare(Vector3 scale)
        {
            m_Object = new GameObject("Outline area test");
            m_Object.transform.localScale = scale;
            m_Object.AddComponent<PhysicsPose>();
            var area = m_Object.AddComponent<OutlineArea>();
            area.ClearPaths();
            area.AddPath(new[]
            {
                new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(-0.5f, 0.5f)
            });
            area.ApplyGeometry();
            return area;
        }
    }
}
