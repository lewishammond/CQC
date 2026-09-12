using System.Reflection;
using CQC.Game.Splitscreen.Game.Splitscreen;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Splitscreen.Tests
{
    public sealed class SplitscreenCinemachineChannelTests
    {
        private static readonly FieldInfo CameraPrefabField = typeof(SplitscreenCameraManager)
            .GetField("cameraPrefab", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo CinemachineCameraPrefabField = typeof(SplitscreenCameraManager)
            .GetField("cinemachineCameraPrefab", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo CinemachineCameraField = typeof(SplitscreenCamera)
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

                manager.CreateCameras(2);

                for (var playerIndex = 0; playerIndex < 2; playerIndex++)
                {
                    Assert.That(manager.GetCameraForPlayer(playerIndex, out var outputCamera), Is.True);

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

        private static GameObject CreateOutputCameraPrefab()
        {
            var prefab = new GameObject("Split-screen Camera Prefab", typeof(SplitscreenCamera));
            var cameraObject = new GameObject("Output Camera", typeof(Camera));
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
