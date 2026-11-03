using System.IO;
using Unity.Cinemachine;
using Unity.U2D.Physics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Creates a small camera-authoring scene from TestLevel.  It deliberately has no game-loading,
/// player-input, UI, or match objects: it is only the environment, one ship, and one player camera.
/// </summary>
public static class PlayerCameraPreviewSceneCreator
{
    private const string TestLevelPath = "Assets/Scenes/Levels/TestLevel.unity";
    private const string PreviewScenePath = "Assets/Scenes/Devs/PlayerCameraPreview.unity";
    private const string ShipPrefabPath = "Assets/Prefabs/Ship.prefab";
    private const string PlayerCameraPrefabPath = "Assets/Prefabs/Camera/SplitscreenCamera.prefab";
    private const string CinemachineCameraPrefabPath = "Assets/Prefabs/Camera/PlayerCinemachineCamera.prefab";

    [MenuItem("CQC/Scene Builders/Player Camera Preview Scene")]
    public static void CreatePreviewScene()
    {
        var testLevel = EditorSceneManager.OpenScene(TestLevelPath, OpenSceneMode.Single);
        var previewScene = EditorSceneManager.SaveScene(testLevel, PreviewScenePath, true);
        if (!previewScene)
            throw new IOException($"Could not save the preview scene at {PreviewScenePath}.");

        var shipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShipPrefabPath);
        var cameraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerCameraPrefabPath);
        var cinemachineCameraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CinemachineCameraPrefabPath);
        if (shipPrefab == null || cameraPrefab == null || cinemachineCameraPrefab == null)
            throw new FileNotFoundException("The player ship, split-screen camera, or Cinemachine camera prefab could not be found.");

        var ship = (GameObject)PrefabUtility.InstantiatePrefab(shipPrefab, testLevel);
        ship.name = "Preview Ship (Edit Position Here)";
        ship.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var shipPose = ship.GetComponent<PhysicsPose>();
        if (shipPose != null)
        {
            var shipDefinition = shipPose.definition;
            shipDefinition.transformWriteMode = PhysicsBody.TransformWriteMode.Interpolate;
            shipPose.definition = shipDefinition;
            shipPose.ApplyDefinition();
        }

        var playerCamera = (GameObject)PrefabUtility.InstantiatePrefab(cameraPrefab, testLevel);
        playerCamera.name = "Player Camera (Edit This)";
        playerCamera.transform.SetPositionAndRotation(new Vector3(0f, 0f, -55.56f), Quaternion.identity);

        var outputCamera = playerCamera.GetComponentInChildren<Camera>();
        if (outputCamera == null)
            throw new MissingComponentException("The split-screen camera prefab does not contain a Camera component.");

        outputCamera.gameObject.tag = "MainCamera";
        var brain = outputCamera.GetComponent<CinemachineBrain>();
        if (brain == null)
            brain = outputCamera.gameObject.AddComponent<CinemachineBrain>();

        brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
        brain.BlendUpdateMethod = CinemachineBrain.BrainUpdateMethods.LateUpdate;

        var virtualCamera = (GameObject)PrefabUtility.InstantiatePrefab(cinemachineCameraPrefab, testLevel);
        virtualCamera.name = "Player Cinemachine Camera (Edit This)";
        virtualCamera.transform.SetPositionAndRotation(playerCamera.transform.position, playerCamera.transform.rotation);

        var cinemachineCamera = virtualCamera.GetComponent<CinemachineCamera>();
        cinemachineCamera.Follow = ship.transform;
        cinemachineCamera.LookAt = ship.transform;

        // Position Composer derives its prediction from the tracking target's movement.  The
        // ship is physics-driven, so this gives the camera a velocity-based look-ahead.
        var composer = virtualCamera.GetComponent<CinemachinePositionComposer>();
        if (composer == null)
            composer = virtualCamera.AddComponent<CinemachinePositionComposer>();
        composer.CameraDistance = 55.56f;
        composer.Damping = new Vector3(0.25f, 0.25f, 0f);
        composer.Composition = new ScreenComposerSettings
        {
            ScreenPosition = Vector2.zero,
            DeadZone = new ScreenComposerSettings.DeadZoneSettings
            {
                Enabled = true,
                Size = new Vector2(0.08f, 0.08f)
            },
            HardLimits = new ScreenComposerSettings.HardLimitSettings
            {
                Enabled = true,
                Size = new Vector2(0.7f, 0.7f),
                Offset = Vector2.zero
            }
        };
        composer.Lookahead = new LookaheadSettings
        {
            Enabled = true,
            Time = 0.4f,
            Smoothing = 0.75f,
            IgnoreY = false
        };

        EditorSceneManager.MarkSceneDirty(testLevel);
        EditorSceneManager.SaveScene(testLevel, PreviewScenePath);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = virtualCamera;
        EditorGUIUtility.PingObject(virtualCamera);
    }
}
