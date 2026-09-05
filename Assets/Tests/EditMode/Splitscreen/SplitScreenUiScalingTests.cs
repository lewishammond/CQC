using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CQC.Game.Splitscreen;
using CQC.Game.Splitscreen.Game.Splitscreen;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CQC.Game.Splitscreen.Tests
{
    public sealed class SplitScreenUiScalingTests
    {
        private const string PlayerUiPrefabPath = "Assets/Prefabs/UI/SplitScreenPlayerUi.prefab";

        private static readonly FieldInfo PlayerUiTemplateField = typeof(SplitScreenPlayerUiManager)
            .GetField("playerUiTemplate", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo SetupPlayerUisMethod = typeof(SplitScreenPlayerUiManager)
            .GetMethod("SetupPlayerUis", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo SetupCameraRectsMethod = typeof(SplitScreenCameraRects)
            .GetMethod("SetupCameraRects", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo CameraAwakeMethod = typeof(SplitscreenCamera)
            .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        public void CameraRects_UseTheExpectedViewportForEverySupportedPlayerCount(int playerCount)
        {
            var layoutObject = new GameObject("Split Screen Layout Test");
            var cameraRects = layoutObject.AddComponent<SplitScreenCameraRects>();
            var cameras = CreateCameras(playerCount);

            try
            {
                var splitModeType = SetupCameraRectsMethod.GetParameters()[2].ParameterType;
                var splitMode = Enum.Parse(splitModeType, "LeftRight");
                SetupCameraRectsMethod.Invoke(cameraRects, new object[] { playerCount, cameras, splitMode });

                for (var playerIndex = 0; playerIndex < playerCount; playerIndex++)
                    Assert.That(cameras[playerIndex].GetComponent<Camera>().rect,
                        Is.EqualTo(ExpectedViewport(playerCount, playerIndex)).Using(RectComparer.Instance));
            }
            finally
            {
                DestroyImmediately(cameras);
                UnityEngine.Object.DestroyImmediate(layoutObject);
            }
        }

        [UnityTest]
        public IEnumerator PlayerHudInstances_UseTheConfiguredLiveScaleForEveryPlayerCount()
        {
            var templateObject = new GameObject("HUD Template", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var template = templateObject.GetComponent<RectTransform>();
            var templateScaler = templateObject.GetComponent<CanvasScaler>();
            templateScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

            for (var playerCount = 1; playerCount <= 8; playerCount++)
            {
                var managerObject = new GameObject($"HUD Manager {playerCount}");
                var manager = managerObject.AddComponent<SplitScreenPlayerUiManager>();
                var cameras = CreateCameras(playerCount);

                PlayerUiTemplateField.SetValue(manager, template);
                var existingHuds = new HashSet<CanvasScaler>();
                foreach (var scaler in UnityEngine.Object.FindObjectsByType<CanvasScaler>())
                {
                    if (scaler.name.StartsWith("Player ", StringComparison.Ordinal))
                        existingHuds.Add(scaler);
                }

                SetupPlayerUisMethod.Invoke(manager, new object[] { cameras });
                yield return null;

                var playerHuds = new List<CanvasScaler>();
                foreach (var scaler in UnityEngine.Object.FindObjectsByType<CanvasScaler>())
                {
                    if (scaler.name.StartsWith("Player ", StringComparison.Ordinal) &&
                        !existingHuds.Contains(scaler))
                    {
                        playerHuds.Add(scaler);
                    }
                }

                try
                {
                    foreach (var scaler in playerHuds)
                    {
                        Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                        var expectedReferenceResolution = playerCount >= 4
                            ? new Vector2(1920f, 810f)
                            : new Vector2(1920f, 1080f);
                        Assert.That(scaler.referenceResolution, Is.EqualTo(expectedReferenceResolution));
                        Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight));
                        Assert.That(scaler.matchWidthOrHeight, Is.EqualTo(1f));
                    }

                    Assert.That(playerHuds, Has.Count.EqualTo(playerCount));
                }
                finally
                {
                    foreach (var playerHud in playerHuds)
                        UnityEngine.Object.DestroyImmediate(playerHud.gameObject);
                }

                UnityEngine.Object.DestroyImmediate(managerObject);
                DestroyImmediately(cameras);
                yield return null;
            }

            UnityEngine.Object.DestroyImmediate(templateObject);
        }

        [Test]
        public void PlayerUiPrefab_ProvidesViewportRelativeAnchorPointsForFutureElements()
        {
            var prefab = PrefabUtility.LoadPrefabContents(PlayerUiPrefabPath);

            try
            {
                var canvasScaler = prefab.GetComponent<CanvasScaler>();
                Assert.That(canvasScaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(canvasScaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));
                Assert.That(canvasScaler.matchWidthOrHeight, Is.EqualTo(1f));

                AssertAnchor(prefab.transform, "SafeArea/TopLeft", new Vector2(0f, 1f));
                AssertAnchor(prefab.transform, "SafeArea/TopRight", new Vector2(1f, 1f));
                AssertAnchor(prefab.transform, "SafeArea/BottomLeft", new Vector2(0f, 0f));
                AssertAnchor(prefab.transform, "SafeArea/BottomRight", new Vector2(1f, 0f));
                AssertAnchor(prefab.transform, "SafeArea/Center", new Vector2(0.5f, 0.5f));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }
        }

        private static SplitscreenCamera[] CreateCameras(int count)
        {
            var cameras = new SplitscreenCamera[count];

            for (var index = 0; index < count; index++)
            {
                var cameraObject = new GameObject($"Test Camera {index}", typeof(Camera), typeof(SplitscreenCamera));
                cameras[index] = cameraObject.GetComponent<SplitscreenCamera>();
                CameraAwakeMethod.Invoke(cameras[index], null);
            }

            return cameras;
        }

        private static Rect ExpectedViewport(int playerCount, int playerIndex)
        {
            if (playerCount == 1)
                return new Rect(0f, 0f, 1f, 1f);

            if (playerCount == 2)
                return new Rect(playerIndex * 0.5f, 0f, 0.5f, 1f);

            var columns = Mathf.CeilToInt(playerCount / 2f);
            var width = 1f / columns;
            var row = playerIndex / columns;
            return new Rect(playerIndex % columns * width, 0.5f - row * 0.5f, width, 0.5f);
        }

        private static void AssertAnchor(Transform prefabRoot, string path, Vector2 expectedAnchor)
        {
            var anchor = prefabRoot.Find(path)?.GetComponent<RectTransform>();

            Assert.That(anchor, Is.Not.Null, $"The '{path}' extension point is missing.");
            Assert.That(anchor.anchorMin, Is.EqualTo(expectedAnchor));
            Assert.That(anchor.anchorMax, Is.EqualTo(expectedAnchor));
            Assert.That(anchor.pivot, Is.EqualTo(expectedAnchor));
        }

        private static void DestroyImmediately(SplitscreenCamera[] cameras)
        {
            foreach (var camera in cameras)
            {
                if (camera != null)
                    UnityEngine.Object.DestroyImmediate(camera.gameObject);
            }
        }

        private sealed class RectComparer : IEqualityComparer
        {
            public static readonly RectComparer Instance = new();

            public new bool Equals(object x, object y)
            {
                return x is Rect left && y is Rect right &&
                       Mathf.Approximately(left.x, right.x) &&
                       Mathf.Approximately(left.y, right.y) &&
                       Mathf.Approximately(left.width, right.width) &&
                       Mathf.Approximately(left.height, right.height);
            }

            public int GetHashCode(object obj) => obj?.GetHashCode() ?? 0;
        }
    }
}
