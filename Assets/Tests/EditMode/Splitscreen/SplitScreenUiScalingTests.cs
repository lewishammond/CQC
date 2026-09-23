using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CQC.Game.Splitscreen;
using CQC.Game.Splitscreen.Game.Splitscreen;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CQC.Game.Splitscreen.Tests
{
    [NoAutoStaticsCleanup]
    public sealed class SplitScreenUiScalingTests
    {
        private const string PlayerUiPrefabPath = "Assets/Prefabs/UI/SplitScreenPlayerUi.prefab";

        private static readonly FieldInfo PlayerUiTemplateField = typeof(SplitScreenPlayerUiManager)
            .GetField("playerUiTemplate", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo HudPaddingByPlayerCountField = typeof(SplitScreenPlayerUiManager)
            .GetField("hudPaddingByPlayerCount", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo HudPaddingByPlayerIdField = typeof(SplitScreenPlayerUiManager)
            .GetField("hudPaddingByPlayerId", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo SetupPlayerUisMethod = typeof(SplitScreenPlayerUiManager)
            .GetMethod("SetupPlayerUis", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo SetupCameraRectsMethod = typeof(SplitScreenCameraRects)
            .GetMethod("SetupCameraRects", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo GetHudPaddingForPlayerMethod = typeof(SplitScreenPlayerUiManager)
            .GetMethod("GetHudPaddingForPlayer", BindingFlags.Instance | BindingFlags.NonPublic);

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

                SetupPlayerUisMethod.Invoke(manager, new object[] { cameras, null });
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
                        Assert.That(scaler.referenceResolution.x, Is.EqualTo(expectedReferenceResolution.x).Within(0.01f));
                        Assert.That(scaler.referenceResolution.y, Is.EqualTo(expectedReferenceResolution.y).Within(0.01f));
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

        [UnityTest]
        public IEnumerator PlayerHudInstances_ApplyAdditionalPaddingToSafeArea()
        {
            var template = PrefabUtility.LoadPrefabContents(PlayerUiPrefabPath);
            var managerObject = new GameObject("HUD Padding Manager");
            var manager = managerObject.AddComponent<SplitScreenPlayerUiManager>();
            var cameras = CreateCameras(2);
            var templateSafeArea = template.transform.Find("SafeArea") as RectTransform;
            var padding = new SplitScreenPlayerUiManager.HudPadding(100f, 200f, 300f, 400f);

            try
            {
                PlayerUiTemplateField.SetValue(manager, template.transform as RectTransform);
                HudPaddingByPlayerCountField.SetValue(manager, new List<SplitScreenPlayerUiManager.PlayerCountHudPaddingOverride>
                {
                    new() { playerCount = 2, padding = padding }
                });

                SetupPlayerUisMethod.Invoke(manager, new object[] { cameras, null });
                yield return null;

                var playerHudCount = 0;
                foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>())
                {
                    if (!canvas.name.StartsWith("Player ", StringComparison.Ordinal))
                        continue;

                    playerHudCount++;
                    var safeArea = canvas.transform.Find("SafeArea") as RectTransform;
                    Assert.That(safeArea.offsetMin,
                        Is.EqualTo(templateSafeArea.offsetMin + new Vector2(padding.left, padding.down)));
                    Assert.That(safeArea.offsetMax,
                        Is.EqualTo(templateSafeArea.offsetMax - new Vector2(padding.right, padding.up)));
                }

                Assert.That(playerHudCount, Is.EqualTo(cameras.Length));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(managerObject);
                DestroyImmediately(cameras);
                PrefabUtility.UnloadPrefabContents(template);
            }
        }

        [UnityTest]
        public IEnumerator PlayerHudInstances_UsePlayerIdPaddingOverrideBeforePlayerCountPadding()
        {
            var template = PrefabUtility.LoadPrefabContents(PlayerUiPrefabPath);
            var managerObject = new GameObject("HUD Player Override Manager");
            var manager = managerObject.AddComponent<SplitScreenPlayerUiManager>();
            var cameras = CreateCameras(2);
            var templateSafeArea = template.transform.Find("SafeArea") as RectTransform;
            var defaultPadding = new SplitScreenPlayerUiManager.HudPadding(10f, 20f, 30f, 40f);
            var playerTwoPadding = new SplitScreenPlayerUiManager.HudPadding(100f, 200f, 300f, 400f);

            try
            {
                PlayerUiTemplateField.SetValue(manager, template.transform as RectTransform);
                HudPaddingByPlayerCountField.SetValue(manager, new List<SplitScreenPlayerUiManager.PlayerCountHudPaddingOverride>
                {
                    new() { playerCount = 2, padding = defaultPadding }
                });
                HudPaddingByPlayerIdField.SetValue(manager, new List<SplitScreenPlayerUiManager.PlayerHudPaddingOverride>
                {
                    new() { playerCount = 2, playerId = 2, padding = playerTwoPadding }
                });

                SetupPlayerUisMethod.Invoke(manager, new object[] { cameras, null });
                yield return null;

                foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>())
                {
                    if (!canvas.name.StartsWith("Player ", StringComparison.Ordinal))
                        continue;

                    var padding = canvas.name == "Player 2 HUD" ? playerTwoPadding : defaultPadding;
                    var safeArea = canvas.transform.Find("SafeArea") as RectTransform;
                    Assert.That(safeArea.offsetMin,
                        Is.EqualTo(templateSafeArea.offsetMin + new Vector2(padding.left, padding.down)));
                    Assert.That(safeArea.offsetMax,
                        Is.EqualTo(templateSafeArea.offsetMax - new Vector2(padding.right, padding.up)));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(managerObject);
                DestroyImmediately(cameras);
                PrefabUtility.UnloadPrefabContents(template);
            }
        }

        [Test]
        public void PlayerSpecificPaddingOverride_OnlyAppliesToItsMatchingPlayerCount()
        {
            var managerObject = new GameObject("HUD Player Count Override Test");
            var manager = managerObject.AddComponent<SplitScreenPlayerUiManager>();
            var playerCountPadding = new SplitScreenPlayerUiManager.HudPadding(10f, 20f, 30f, 40f);
            var playerSpecificPadding = new SplitScreenPlayerUiManager.HudPadding(100f, 200f, 300f, 400f);

            try
            {
                HudPaddingByPlayerCountField.SetValue(manager, new List<SplitScreenPlayerUiManager.PlayerCountHudPaddingOverride>
                {
                    new() { playerCount = 2, padding = playerCountPadding }
                });
                HudPaddingByPlayerIdField.SetValue(manager, new List<SplitScreenPlayerUiManager.PlayerHudPaddingOverride>
                {
                    new() { playerCount = 3, playerId = 2, padding = playerSpecificPadding }
                });

                var padding = (SplitScreenPlayerUiManager.HudPadding)GetHudPaddingForPlayerMethod.Invoke(manager, new object[] { 2, 2 });
                Assert.That(padding.left, Is.EqualTo(playerCountPadding.left));
                Assert.That(padding.right, Is.EqualTo(playerCountPadding.right));
                Assert.That(padding.up, Is.EqualTo(playerCountPadding.up));
                Assert.That(padding.down, Is.EqualTo(playerCountPadding.down));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(managerObject);
            }
        }

        private static SplitscreenCamera[] CreateCameras(int count)
        {
            var cameras = new SplitscreenCamera[count];

            for (var index = 0; index < count; index++)
            {
                var cameraObject = new GameObject($"Test Camera {index}", typeof(Camera), typeof(SplitscreenCamera));
                cameras[index] = cameraObject.GetComponent<SplitscreenCamera>();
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

        [NoAutoStaticsCleanup]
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
