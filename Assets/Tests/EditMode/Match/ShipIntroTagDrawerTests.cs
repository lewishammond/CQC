using CQC.Game.UI.MatchIntro;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Match.Tests
{
    public sealed class ShipIntroTagDrawerTests
    {
        private GameObject m_CameraObject;
        private Camera m_Camera;
        private RenderTexture m_Texture;

        [SetUp]
        public void SetUp()
        {
            m_CameraObject = new GameObject("Intro Tag Test Camera");
            m_Camera = m_CameraObject.AddComponent<Camera>();
            m_Camera.cameraType = CameraType.Game;
        }

        [TearDown]
        public void TearDown()
        {
            m_Camera.targetTexture = null;
            Object.DestroyImmediate(m_CameraObject);
            if (m_Texture != null)
                Object.DestroyImmediate(m_Texture);
        }

        [Test]
        public void OnScreenGameCamera_Draws()
        {
            Assert.That(ShipIntroTagDrawer.ShouldDrawTo(m_Camera), Is.True);
        }

        [Test]
        public void SceneViewCamera_Draws()
        {
            m_Camera.cameraType = CameraType.SceneView;

            Assert.That(ShipIntroTagDrawer.ShouldDrawTo(m_Camera), Is.True);
        }

        [Test]
        public void RenderTextureCamera_LikeTheMinimap_IsSkipped()
        {
            m_Texture = new RenderTexture(16, 16, 0);
            m_Camera.targetTexture = m_Texture;

            Assert.That(ShipIntroTagDrawer.ShouldDrawTo(m_Camera), Is.False);
        }

        [Test]
        public void DisabledRenderRequestCamera_IsSkipped()
        {
            m_Camera.enabled = false;

            Assert.That(ShipIntroTagDrawer.ShouldDrawTo(m_Camera), Is.False);
        }

        [Test]
        public void PreviewCamera_IsSkipped()
        {
            m_Camera.cameraType = CameraType.Preview;

            Assert.That(ShipIntroTagDrawer.ShouldDrawTo(m_Camera), Is.False);
        }

        [Test]
        public void NullCamera_IsSkipped()
        {
            Assert.That(ShipIntroTagDrawer.ShouldDrawTo(null), Is.False);
        }
    }
}
