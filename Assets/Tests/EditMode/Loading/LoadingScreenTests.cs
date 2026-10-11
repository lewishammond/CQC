using System.Reflection;
using CQC.Game.Localization;
using NUnit.Framework;
using UnityEngine.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Loading.Tests
{
    public sealed class LoadingScreenTests
    {
        private GameObject m_Root;
        private LoadingScreen m_Screen;
        private Text m_Percentage;
        private Text m_Status;

        [SetUp]
        public void SetUp()
        {
            m_Root = new GameObject("Loading Screen Test", typeof(CanvasGroup));
            var screenObject = new GameObject("Screen");
            screenObject.transform.SetParent(m_Root.transform);
            m_Screen = screenObject.AddComponent<LoadingScreen>();
            // Point the copy at the same UI table entries the Loading scene uses.
            foreach (var field in new[] { "loadingPrefix", "completeText", "failedPrefix", "waitingText" })
                SetText(field + "Text", $"LoadingScene.LoadingScreen.{field}");

            m_Percentage = CreateText("Percentage");
            m_Status = CreateText("Status");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Root);
        }

        [Test]
        public void Preview_LoadingState_UpdatesProgressAndStatus()
        {
            m_Screen.SetEditorPreviewState(0.42f, "Downloading", failed: false, isLoading: true);

            Assert.That(m_Percentage.text, Is.EqualTo("042%"));
            Assert.That(m_Status.text, Is.EqualTo("LOADING // DOWNLOADING"));
        }

        [Test]
        public void Preview_CompleteState_UsesReadyCopy()
        {
            m_Screen.SetEditorPreviewState(1f, "All systems go", failed: false, isLoading: false);

            Assert.That(m_Percentage.text, Is.EqualTo("100%"));
            Assert.That(m_Status.text, Is.EqualTo("READY // ALL SYSTEMS GO"));
        }

        [Test]
        public void Preview_FailedState_UsesErrorCopy()
        {
            m_Screen.SetEditorPreviewState(0.6f, "Could not load", failed: true, isLoading: false);

            Assert.That(m_Percentage.text, Is.EqualTo("060%"));
            Assert.That(m_Status.text, Is.EqualTo("ERROR // COULD NOT LOAD"));
        }

        private void SetText(string field, string key)
        {
            typeof(LoadingScreen).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(m_Screen, new LocalizedString(TextTables.UI, key));
        }

        private Text CreateText(string name)
        {
            var textObject = new GameObject(name, typeof(Text));
            textObject.transform.SetParent(m_Root.transform);
            var text = textObject.GetComponent<Text>();
            if (name == "Percentage")
                SetPrivateField("percentageText", text);
            else
                SetPrivateField("loadingInfoText", text);
            return text;
        }

        private void SetPrivateField(string name, Object value)
        {
            typeof(LoadingScreen).GetField(name,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(m_Screen, value);
        }
    }
}
