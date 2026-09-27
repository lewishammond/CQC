using System.Collections.Generic;
using System.Reflection;
using CQC.Game.Menu.PlayerJoin;
using CQC.Game.Splitscreen;
using Game.Player;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem.Users;
using UnityEngine.UI;

namespace CQC.Game.Splitscreen.Tests
{
    [NoAutoStaticsCleanup]
    public class PersistentJoinUiManagerTests
    {
        private static readonly BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly MethodInfo SetupMethod = typeof(SplitScreenPlayerUiManager)
            .GetMethod("SetupPlayerUis", InstanceFields);
        private static readonly MethodInfo GetUiMethod = typeof(SplitScreenPlayerUiManager)
            .GetMethod("GetUIForPlayer", InstanceFields).MakeGenericMethod(typeof(PlayerJoinUI));

        [TestCase(1, "Layout 1")]
        [TestCase(2, "Layout 2")]
        [TestCase(3, "Layout 4")]
        [TestCase(8, "Layout 4")]
        public void PlayerCountSelectsTheExpectedLayoutAndConfiguresEveryCamera(int playerCount, string expectedLayout)
        {
            var template = CreateTemplate();
            var cameras = CreateCameras(1);

            try
            {
                var ui = template.GetComponent<PlayerJoinUI>();
                ui.ConfigureJoinUi(cameras[0], new Player(1, default(InputUser)), playerCount,
                    1f, default);

                foreach (var canvas in ui.GetComponentsInChildren<Canvas>(true))
                {
                    Assert.That(canvas.gameObject.activeSelf, Is.EqualTo(canvas.name == expectedLayout));
                    Assert.That(canvas.worldCamera, Is.SameAs(cameras[0].WorldCamera));
                }
            }
            finally
            {
                Object.DestroyImmediate(template);
                DestroyCameras(cameras);
            }
        }

        [Test]
        public void RemovingMiddlePlayerPreservesSurvivorsAndUpdatesTheirLayouts()
        {
            var template = CreateTemplate();
            var managerObject = new GameObject("Join UI Manager");
            var manager = managerObject.AddComponent<PersistentJoinUiManager>();
            var cameras = CreateCameras(3);
            var replacementCameras = CreateCameras(2);
            var joinedCameras = CreateCameras(3);
            IPlayer p1 = new Player(1, default(InputUser));
            IPlayer p2 = new Player(2, default(InputUser));
            IPlayer p3 = new Player(3, default(InputUser));
            IPlayer p4 = new Player(3, default(InputUser));

            try
            {
                typeof(PersistentJoinUiManager).GetField("joinUiTemplate", InstanceFields)
                    .SetValue(manager, template);
                ((Dictionary<int, float>)typeof(SplitScreenPlayerUiManager)
                    .GetField("hudScaleByPlayerCount", InstanceFields).GetValue(manager))[3] = 1.6f;
                typeof(SplitScreenPlayerUiManager).GetField("hudPaddingByPlayerId", InstanceFields)
                    .SetValue(manager, new List<SplitScreenPlayerUiManager.PlayerHudPaddingOverride>
                    {
                        new()
                        {
                            playerCount = 2,
                            playerId = 2,
                            padding = new SplitScreenPlayerUiManager.HudPadding(12f, 14f, 0f, 0f)
                        }
                    });

                SetupMethod.Invoke(manager, new object[] { cameras, new[] { p1, p2, p3 } });
                var p1Ui = GetUi(manager, p1);
                var p2Ui = GetUi(manager, p2);
                var p3Ui = GetUi(manager, p3);

                Assert.That(p1Ui.transform.Find("Layout 4").gameObject.activeSelf, Is.True);
                Assert.That(p3Ui.transform.Find("Layout 4").GetComponent<CanvasScaler>()
                    .referenceResolution.y, Is.EqualTo(675f).Within(0.01f));
                foreach (var canvas in p3Ui.GetComponentsInChildren<Canvas>(true))
                    Assert.That(canvas.worldCamera, Is.SameAs(cameras[2].WorldCamera));

                p3.SetPlayerID(2);
                SetupMethod.Invoke(manager, new object[] { replacementCameras, new[] { p1, p3 } });

                Assert.That(GetUi(manager, p1), Is.SameAs(p1Ui));
                Assert.That(GetUi(manager, p3), Is.SameAs(p3Ui));
                Assert.That(p2Ui == null, Is.False, "A leaving player's view is pooled, not destroyed.");
                Assert.That(p2Ui.gameObject.activeSelf, Is.False);
                Assert.That(GetUi(manager, p2), Is.Null);

                var p3Layout = p3Ui.transform.Find("Layout 2");
                Assert.That(p3Layout.gameObject.activeSelf, Is.True);
                Assert.That(p3Ui.transform.Find("Layout 4").gameObject.activeSelf, Is.False);
                Assert.That(p3Layout.GetComponent<Canvas>().worldCamera,
                    Is.SameAs(replacementCameras[1].WorldCamera));
                foreach (var canvas in p3Ui.GetComponentsInChildren<Canvas>(true))
                    Assert.That(canvas.worldCamera, Is.SameAs(replacementCameras[1].WorldCamera));
                var safeArea = p3Layout.Find("SafeArea") as RectTransform;
                Assert.That(safeArea.offsetMin.x, Is.EqualTo(12f));
                Assert.That(safeArea.offsetMax.x, Is.EqualTo(-14f));

                SetupMethod.Invoke(manager, new object[] { joinedCameras, new[] { p1, p3, p4 } });
                Assert.That(GetUi(manager, p1), Is.SameAs(p1Ui));
                Assert.That(GetUi(manager, p3), Is.SameAs(p3Ui));
                Assert.That(GetUi(manager, p4), Is.SameAs(p2Ui),
                    "A joining player reuses the most recently pooled view.");
                Assert.That(p2Ui.gameObject.activeSelf, Is.True);
                Assert.That(p3Ui.transform.Find("Layout 4").gameObject.activeSelf, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(managerObject);
                Object.DestroyImmediate(template);
                DestroyCameras(cameras);
                DestroyCameras(replacementCameras);
                DestroyCameras(joinedCameras);
            }
        }

        private static PlayerJoinUI GetUi(PersistentJoinUiManager manager, IPlayer player)
        {
            var arguments = new object[] { player, null };
            return (bool)GetUiMethod.Invoke(manager, arguments) ? (PlayerJoinUI)arguments[1] : null;
        }

        private static GameObject CreateTemplate()
        {
            var template = new GameObject("JoinUI Template", typeof(PlayerJoinUI));
            CreateLayout(template.transform, 1);
            CreateLayout(template.transform, 2);
            CreateLayout(template.transform, 4);
            return template;
        }

        private static void CreateLayout(Transform parent, int playerCount)
        {
            var layout = new GameObject($"Layout {playerCount}", typeof(RectTransform),
                typeof(Canvas), typeof(CanvasScaler));
            layout.transform.SetParent(parent, false);
            for (var markerCount = 1; markerCount <= playerCount; markerCount *= 2)
            {
                var marker = layout.AddComponent<SubJoinUI>();
                typeof(SubJoinUI).GetField("playerCount", InstanceFields)
                    .SetValue(marker, markerCount);
            }

            var safeArea = new GameObject("SafeArea", typeof(RectTransform));
            safeArea.transform.SetParent(layout.transform, false);
            var safeAreaRect = safeArea.GetComponent<RectTransform>();
            safeAreaRect.anchorMin = Vector2.zero;
            safeAreaRect.anchorMax = Vector2.one;
            safeAreaRect.offsetMin = Vector2.zero;
            safeAreaRect.offsetMax = Vector2.zero;
        }

        private static SplitscreenCamera[] CreateCameras(int count)
        {
            var cameras = new SplitscreenCamera[count];
            for (var index = 0; index < count; index++)
                cameras[index] = new GameObject($"Camera {index}", typeof(Camera), typeof(SplitscreenCamera))
                    .GetComponent<SplitscreenCamera>();
            return cameras;
        }

        private static void DestroyCameras(SplitscreenCamera[] cameras)
        {
            foreach (var camera in cameras)
                Object.DestroyImmediate(camera.gameObject);
        }
    }
}
