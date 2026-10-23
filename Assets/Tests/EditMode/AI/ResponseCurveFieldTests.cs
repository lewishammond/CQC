using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CQC.Game.AI.Utility.Curves.Editor;
using CQC.Game.AI.Utility.Curves;

namespace CQC.Game.AI.Utility.Tests
{
    public sealed class ResponseCurveFieldTests
    {
        private ResponseCurveHolder m_Holder;

        [SetUp]
        public void SetUp() => m_Holder = ScriptableObject.CreateInstance<ResponseCurveHolder>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(m_Holder);

        private SerializedPropertyCurveHost Host(out SerializedObject serialized)
        {
            serialized = new SerializedObject(m_Holder);
            var axis = typeof(ResponseCurveHolder).GetField(nameof(ResponseCurveHolder.Falloff))
                .GetCustomAttributes(typeof(ResponseCurveAxisAttribute), false)[0] as ResponseCurveAxisAttribute;
            return new SerializedPropertyCurveHost(serialized.FindProperty(nameof(ResponseCurveHolder.Falloff)), axis);
        }

        [Test]
        public void NewField_IsALineOverItsInitializerRange()
        {
            Assert.That(m_Holder.Falloff.Start, Is.EqualTo(0f));
            Assert.That(m_Holder.Falloff.End, Is.EqualTo(50f));
            Assert.That(m_Holder.Falloff.Evaluate(25f), Is.EqualTo(0.5f).Within(1e-4f));
        }

        [Test]
        public void EmptyField_PassesValuesThrough()
        {
            var empty = new ResponseCurve((IResponseCurve)null);
            Assert.That(empty.Evaluate(0.3f), Is.EqualTo(0.3f));
            Assert.That(empty.Evaluate(2f), Is.EqualTo(1f));
        }

        [Test]
        public void InspectorHost_ReadsLabelsAndCurve()
        {
            SerializedPropertyCurveHost host = Host(out SerializedObject serialized);
            using (serialized)
            {
                Assert.That(host.IsAlive, Is.True);
                Assert.That(host.AxisLabel, Is.EqualTo("Distance (m)"));
                Assert.That(host.Unit, Is.EqualTo("m"));
                Assert.That(host.Curve.End, Is.EqualTo(50f));
            }
        }

        [Test]
        public void InspectorHost_EditsTheFieldWithUndo()
        {
            SerializedPropertyCurveHost host = Host(out SerializedObject serialized);
            using (serialized)
            {
                Undo.IncrementCurrentGroup();
                host.SetCurve(new ShapedResponseCurve(ResponseShape.Step, 0f, 50f), "Edit Curve");
                Assert.That(m_Holder.Falloff.Curve, Is.TypeOf<ShapedResponseCurve>());
                Assert.That(((ShapedResponseCurve)m_Holder.Falloff.Curve).Shape, Is.EqualTo(ResponseShape.Step));
                Assert.That(m_Holder.Falloff.Evaluate(40f), Is.EqualTo(1f));

                Undo.PerformUndo();
                Assert.That(((ShapedResponseCurve)m_Holder.Falloff.Curve).Shape, Is.EqualTo(ResponseShape.Linear), "Undo restores the line.");
            }
        }
    }
}
