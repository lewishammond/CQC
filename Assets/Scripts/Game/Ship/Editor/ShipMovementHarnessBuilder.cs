using CQC.Game.Ship.Playtest;
using CQC.Game.UI.Palette;
using Unity.U2D.Physics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CQC.Game.Ship.Editor
{
    /// <summary>
    /// Builds <c>Assets/Scenes/Devs/ShipMovementHarness.unity</c>: one ship, a follow camera, a reference grid, a
    /// playground of obstacles off to the side (scenario lanes up and right of the spawn stay clear) and the playtest driver.
    /// Rebuilding is safe; the scene is generated, so edit this builder rather than the scene.
    /// </summary>
    internal static class ShipMovementHarnessBuilder
    {
        private const string k_ShipPrefabPath = "Assets/Prefabs/Ships/Ship-Aries.prefab";
        private const string k_UnlitSpriteShader = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

        [MenuItem("CQC/Ship Tuning/Build Movement Harness Scene", priority = 20)]
        public static void BuildFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Build();
        }

        public static void Build()
        {
            var shipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_ShipPrefabPath);
            if (shipPrefab == null)
            {
                Debug.LogError($"Movement harness: ship prefab not found at {k_ShipPrefabPath}.");
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Material unlit = UnlitSpriteMaterial();

            var grid = new GameObject("Grid", typeof(SpriteRenderer), typeof(ShipPlaytestGrid));
            grid.transform.position = new Vector3(0f, 40f, 1f);
            SetMaterial(grid, unlit);

            var ship = (GameObject)PrefabUtility.InstantiatePrefab(shipPrefab, scene);
            ship.transform.position = Vector3.zero;
            var movement = ship.GetComponentInChildren<ShipMovement>();
            var controller = ship.GetComponentInChildren<ShipController>();

            var cameraObject = new GameObject("Harness Camera", typeof(Camera), typeof(AudioListener), typeof(ShipPlaytestCamera));
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 11f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Superficial35Palette.Black;
            SetReference(cameraObject.GetComponent<ShipPlaytestCamera>(), "target", movement);

            var driverObject = new GameObject("Ship Playtest Driver", typeof(ShipPlaytestDriver));
            var driver = driverObject.GetComponent<ShipPlaytestDriver>();
            SetReference(driver, "ship", movement);
            SetReference(driver, "controller", controller);

            BuildPlayground(unlit);
            CopyFromGameScene(scene, "PrefabPoolManager");

            EnsureFolder("Assets/Scenes/Devs");
            EditorSceneManager.SaveScene(scene, ShipTuningSession.HarnessScenePath);
            Selection.activeObject = driverObject;
            Debug.Log($"Movement harness built at {ShipTuningSession.HarnessScenePath}. Enter Play Mode and fly with a gamepad, " +
                      "or run scenarios from CQC/Ship Tuning.");
        }

        // Obstacles sit left of and below the spawn so scripted scenarios (which fly up and right) never touch them.
        private static void BuildPlayground(Material unlit)
        {
            var root = new GameObject("Playground");
            Block(root, unlit, new Vector2(-30f, 0f), new Vector2(2f, 40f), true);
            Block(root, unlit, new Vector2(-45f, 12f), new Vector2(6f, 6f), false);
            Block(root, unlit, new Vector2(-45f, -12f), new Vector2(6f, 6f), false);
            Block(root, unlit, new Vector2(-60f, 0f), new Vector2(3f, 3f), false);
            Block(root, unlit, new Vector2(-38f, -30f), new Vector2(20f, 2f), true);
            for (int i = 0; i < 6; i++)
                Block(root, unlit, new Vector2(-10f + i * 6f, -24f), new Vector2(1.5f, 1.5f), false);
            Block(root, unlit, new Vector2(0f, -40f), new Vector2(80f, 2f), true);
            Block(root, unlit, new Vector2(-80f, 0f), new Vector2(2f, 80f), true);
        }

        private static void Block(GameObject parent, Material unlit, Vector2 position, Vector2 size, bool accent)
        {
            var block = new GameObject("Block", typeof(SpriteRenderer), typeof(ShipPlaytestBlock));
            block.transform.SetParent(parent.transform);
            block.transform.position = position;
            block.GetComponent<ShipPlaytestBlock>().Configure(size, accent);
            SetMaterial(block, unlit);

            var pose = block.AddComponent<PhysicsPose>();
            PhysicsBodyDefinition definition = pose.definition;
            definition.type = PhysicsBody.BodyType.Static;
            pose.definition = definition;

            var area = block.AddComponent<PhysicsAreaPolygon>();
            area.geometry = PolygonGeometry.CreateBox(size, 0f);
            area.ApplyGeometry();
        }

        private const string k_GameScenePath = "Assets/Scenes/Game.unity";

        /// <summary>Clones a component (with its configuration) from the Game scene so ship systems like weapon pools work.</summary>
        private static void CopyFromGameScene(Scene harness, string componentTypeName)
        {
            Scene game = EditorSceneManager.OpenScene(k_GameScenePath, OpenSceneMode.Additive);
            try
            {
                foreach (GameObject root in game.GetRootGameObjects())
                {
                    Component source = root.GetComponentInChildren(FindType(componentTypeName), true);
                    if (source == null)
                        continue;

                    var copy = new GameObject(source.gameObject.name);
                    SceneManager.MoveGameObjectToScene(copy, harness);
                    Component target = copy.AddComponent(source.GetType());
                    EditorUtility.CopySerialized(source, target);
                    return;
                }

                Debug.LogWarning($"Movement harness: no {componentTypeName} found in {k_GameScenePath}; weapons may not fire.");
            }
            finally
            {
                EditorSceneManager.CloseScene(game, true);
                SceneManager.SetActiveScene(harness);
            }
        }

        private static System.Type FindType(string name)
        {
            foreach (var type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
            {
                if (type.Name == name)
                    return type;
            }

            return typeof(Transform);
        }

        private static Material UnlitSpriteMaterial()
        {
            Shader shader = Shader.Find(k_UnlitSpriteShader);
            if (shader == null)
                return null;

            // Reuse URP's built-in unlit sprite material when it exists, else fall back to the renderer default.
            string[] guids = AssetDatabase.FindAssets("Sprite-Unlit-Default t:Material");
            foreach (string guid in guids)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (material != null && material.shader == shader)
                    return material;
            }

            return null;
        }

        private static void SetMaterial(GameObject gameObject, Material material)
        {
            if (material == null)
                return;
            var spriteRenderer = gameObject.GetComponent<SpriteRenderer>();
            spriteRenderer.sharedMaterial = material;
            spriteRenderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void SetReference(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;
            string parent = System.IO.Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }
    }
}
