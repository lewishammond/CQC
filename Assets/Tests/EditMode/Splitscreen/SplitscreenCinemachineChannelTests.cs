using System.Reflection;
using CQC.Game.Splitscreen.Game.Splitscreen;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Splitscreen.Tests
{
    [NoAutoStaticsCleanup]
    public sealed class SplitscreenCinemachineChannelTests
    {
        private static readonly FieldInfo CameraPrefabField = typeof(SplitscreenCameraManager)
            .GetField("cameraPrefab", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo CinemachineCameraPrefabField = typeof(SplitscreenCameraManager)
            .GetField("cinemachineCameraPrefab", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo UseCinemachineField = typeof(SplitscreenCameraManager)
            .GetField("useCinemachine", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo PrewarmCountField = typeof(SplitscreenCameraManager)
            .GetField("prewarmCount", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo CinemachineCameraField = typeof(SplitscreenCMCamera)
            .GetField("cinemachineCamera", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly System.Type CinemachineCameraType = System.Type.GetType(
            "Unity.Cinemachine.CinemachineCamera, Unity.Cinemachine");

        private static readonly System.Type CinemachineBrainType = System.Type.GetType(
            "Unity.Cinemachine.CinemachineBrain, Unity.Cinemachine");

        [Test]
        public void CreateCameras_AssignsEachBrainToItsMatchingCinemachineCameraChannel()
        {
            var managerObject = new GameObject("Split-screen Camera Manager");
            var outputCameraPrefab = CreateOutputCameraPrefab();
            var cinemachineCameraPrefab = new GameObject("Cinemachine Camera Prefab");
            cinemachineCameraPrefab.AddComponent(CinemachineCameraType);

            try
            {
                var manager = managerObject.AddComponent<SplitscreenCameraManager>();
                CameraPrefabField.SetValue(manager, outputCameraPrefab);
                CinemachineCameraPrefabField.SetValue(manager, cinemachineCameraPrefab);
                PrewarmCountField.SetValue(manager, 0);

                manager.CreateCameras(2);

                for (var playerIndex = 0; playerIndex < 2; playerIndex++)
                {
                    Assert.That(manager.GetCameraForPlayer(playerIndex, out var outputCamera), Is.True);
                    Assert.That(outputCamera, Is.TypeOf<SplitscreenCMCamera>());

                    var expectedChannel = 1 << playerIndex;
                    var brain = outputCamera.GetComponentInChildren(CinemachineBrainType);
                    var cinemachineCamera = (Component)CinemachineCameraField.GetValue(outputCamera);

                    Assert.That(GetChannelMask(brain), Is.EqualTo(expectedChannel));
                    Assert.That(GetOutputChannel(cinemachineCamera), Is.EqualTo(expectedChannel));
                }
            }
            finally
            {
                if (managerObject != null)
                {
                    var manager = managerObject.GetComponent<SplitscreenCameraManager>();
                    if (manager != null)
                    {
                        for (var playerIndex = 0; manager.GetCameraForPlayer(playerIndex, out var outputCamera); playerIndex++)
                        {
                            var cinemachineCamera = (Component)CinemachineCameraField.GetValue(outputCamera);
                            Object.DestroyImmediate(cinemachineCamera.gameObject);
                            Object.DestroyImmediate(outputCamera.gameObject);
                        }
                    }
                }

                Object.DestroyImmediate(managerObject);
                Object.DestroyImmediate(outputCameraPrefab);
                Object.DestroyImmediate(cinemachineCameraPrefab);
            }
        }

        [Test]
        public void CreateCameras_WithoutCinemachine_CreatesPlainBaseCameras()
        {
            var managerObject = new GameObject("Split-screen Camera Manager");
            var outputCameraPrefab = CreateOutputCameraPrefab(typeof(SplitscreenCamera), false);

            try
            {
                var manager = managerObject.AddComponent<SplitscreenCameraManager>();
                CameraPrefabField.SetValue(manager, outputCameraPrefab);
                UseCinemachineField.SetValue(manager, false);
                PrewarmCountField.SetValue(manager, 0);

                manager.CreateCameras(2);

                for (var playerIndex = 0; playerIndex < 2; playerIndex++)
                {
                    Assert.That(manager.GetCameraForPlayer(playerIndex, out var outputCamera), Is.True);
                    Assert.That(outputCamera, Is.TypeOf<SplitscreenCamera>());
                    Assert.That(outputCamera.GetComponentInChildren(CinemachineBrainType), Is.Null);
                    Object.DestroyImmediate(outputCamera.gameObject);
                }
            }
            finally
            {
                Object.DestroyImmediate(managerObject);
                Object.DestroyImmediate(outputCameraPrefab);
            }
        }

        [Test]
        public void CreateCameras_MovesCamerasToTheManagersAdditiveScene()
        {
            var managerScene = EditorSceneManager.NewPreviewScene();
            var managerObject = new GameObject("Split-screen Camera Manager");
            var outputCameraPrefab = CreateOutputCameraPrefab(typeof(SplitscreenCamera), false);

            SceneManager.MoveGameObjectToScene(managerObject, managerScene);

            try
            {
                var manager = managerObject.AddComponent<SplitscreenCameraManager>();
                CameraPrefabField.SetValue(manager, outputCameraPrefab);
                UseCinemachineField.SetValue(manager, false);

                manager.CreateCameras(2);

                for (var playerIndex = 0; playerIndex < 2; playerIndex++)
                {
                    Assert.That(manager.GetCameraForPlayer(playerIndex, out var camera), Is.True);
                    Assert.That(camera.gameObject.scene, Is.EqualTo(managerScene));
                }
            }
            finally
            {
                Object.DestroyImmediate(managerObject);
                Object.DestroyImmediate(outputCameraPrefab);
                EditorSceneManager.ClosePreviewScene(managerScene);
            }
        }

        [Test]
        public void CreateCameras_ReusesPooledCamerasInsteadOfRecreatingThem()
        {
            var managerScene = EditorSceneManager.NewPreviewScene();
            var managerObject = new GameObject("Split-screen Camera Manager");
            var outputCameraPrefab = CreateOutputCameraPrefab(typeof(SplitscreenCamera), false);

            SceneManager.MoveGameObjectToScene(managerObject, managerScene);

            try
            {
                var manager = managerObject.AddComponent<SplitscreenCameraManager>();
                CameraPrefabField.SetValue(manager, outputCameraPrefab);
                UseCinemachineField.SetValue(manager, false);
                PrewarmCountField.SetValue(manager, 4);

                manager.CreateCameras(2);
                Assert.That(manager.GetCameraForPlayer(0, out var firstCamera), Is.True);
                Assert.That(manager.GetCameraForPlayer(1, out var secondCamera), Is.True);

                manager.CreateCameras(1);
                Assert.That(manager.GetCameraForPlayer(1, out _), Is.False,
                    "A camera beyond the player count must not be handed out.");
                Assert.That(secondCamera.gameObject.activeSelf, Is.False,
                    "A pooled camera must be hidden rather than destroyed.");

                manager.CreateCameras(3);
                Assert.That(manager.GetCameraForPlayer(0, out var rejoinedFirst), Is.True);
                Assert.That(manager.GetCameraForPlayer(1, out var rejoinedSecond), Is.True);
                Assert.That(rejoinedFirst, Is.SameAs(firstCamera));
                Assert.That(rejoinedSecond, Is.SameAs(secondCamera));
                Assert.That(rejoinedSecond.gameObject.activeSelf, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(managerObject);
                Object.DestroyImmediate(outputCameraPrefab);
                EditorSceneManager.ClosePreviewScene(managerScene);
            }
        }

        private static GameObject CreateOutputCameraPrefab(
            System.Type cameraType = null,
            bool withCinemachineBrain = true)
        {
            var prefab = new GameObject("Split-screen Camera Prefab", cameraType ?? typeof(SplitscreenCMCamera));
            var cameraObject = new GameObject("Output Camera", typeof(Camera));
            if (withCinemachineBrain)
                cameraObject.AddComponent(CinemachineBrainType);
            cameraObject.transform.SetParent(prefab.transform);
            return prefab;
        }

        private static int GetChannelMask(Component brain)
        {
            var channelMask = brain.GetType().GetField("ChannelMask").GetValue(brain);
            return System.Convert.ToInt32(channelMask);
        }

        private static int GetOutputChannel(Component cinemachineCamera)
        {
            var outputChannel = cinemachineCamera.GetType().GetField("OutputChannel").GetValue(cinemachineCamera);
            return System.Convert.ToInt32(outputChannel);
        }
    }
}
