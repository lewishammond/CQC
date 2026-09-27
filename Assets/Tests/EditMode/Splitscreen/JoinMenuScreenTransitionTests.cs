using System.Reflection;
using CQC.Game.Menu.PlayerJoin;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Splitscreen.Tests
{
    [NoAutoStaticsCleanup]
    public sealed class JoinMenuScreenTransitionTests
    {
        private static readonly MethodInfo PopulateMesh = typeof(JoinMenuWipeGraphic)
            .GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic);

        [Test]
        public void WipeCoversTheScreenThenClearsAllGeometry()
        {
            var root = new GameObject("Wipe Test", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasRenderer), typeof(JoinMenuWipeGraphic));
            var graphic = root.GetComponent<JoinMenuWipeGraphic>();
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(480f, 240f);

            try
            {
                using var vertices = new VertexHelper();
                graphic.SetProgress(0f);
                PopulateMesh.Invoke(graphic, new object[] { vertices });
                Assert.That(vertices.currentVertCount, Is.EqualTo(24 * 4));

                graphic.SetProgress(0.5f);
                PopulateMesh.Invoke(graphic, new object[] { vertices });
                Assert.That(vertices.currentVertCount, Is.GreaterThan(24 * 4));

                graphic.SetProgress(1f);
                PopulateMesh.Invoke(graphic, new object[] { vertices });
                Assert.That(vertices.currentVertCount, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RestartReusesOverlayAndRestoresFullCoverage()
        {
            var host = new GameObject("Transition Test", typeof(JoinMenuScreenTransition));
            var transition = host.GetComponent<JoinMenuScreenTransition>();

            try
            {
                transition.BeginReveal();
                var first = Object.FindAnyObjectByType<JoinMenuWipeGraphic>();
                Assert.That(first, Is.Not.Null);
                first.SetProgress(1f);

                transition.BeginReveal();
                var second = Object.FindAnyObjectByType<JoinMenuWipeGraphic>();
                Assert.That(second, Is.SameAs(first));
                Assert.That(second.enabled, Is.True);

                using var vertices = new VertexHelper();
                PopulateMesh.Invoke(second, new object[] { vertices });
                Assert.That(vertices.currentVertCount, Is.EqualTo(24 * 4));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
