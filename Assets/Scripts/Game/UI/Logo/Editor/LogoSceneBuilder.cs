using System.IO;
using CQC.Game.Destruction;
using CQC.Game.UI.Palette;
using CQC.Game.Utils.ObjectPools;
using Unity.Scripting.LifecycleManagement;
using Unity.U2D.Physics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.UI.Logo.Editor
{
    /// <summary>
    /// Builds the LogoShot dev scene: the Sector Skirmish logo authored as Shapes (out of view of the main camera),
    /// rasterised into pixel-art sprites by <see cref="ShapesRasterizer"/>. The wordmark sprite is a real
    /// DestructionObject on a static body, and a LogoShooter fires a pooled game bullet at it in Play Mode. Baked
    /// PNGs keep the scene readable in Edit Mode; Play re-rasterises the Shapes, so edits to them show straight away.
    /// The scene is built additively and closed again, so whatever is open in the Editor is left alone.
    /// </summary>
    [NoAutoStaticsCleanup]
    internal static class LogoSceneBuilder
    {
        private const string ArtFolder = "Assets/Sprites/Logo";
        private const string WordmarkPath = ArtFolder + "/SectorSkirmishWordmark.png";
        private const string FramePath = ArtFolder + "/SectorSkirmishFrame.png";
        private const string ScenePath = "Assets/Scenes/Devs/LogoShot.unity";
        private const string DestructionSettingsPath = "Assets/Data/Destruction Object Settings.asset";
        private const string BackgroundPath = "Assets/Prefabs/Background.prefab";
        private const string UnlitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        // The same pools Game.unity loads: bullet, its hit flash, fracture explosion and the collision particle spawner.
        private static readonly string[] s_PoolGuids =
        {
            "e53cb2dec13ec4243a3c83b2c62d05b6",
            "72db8168da543ee468a74c44f2eda95d",
            "1e83b312e78cdd14393ff0c3e56d0bc2",
            "6e532a572d48df44aaa94ef06a03e39c",
        };

        private const string BulletGuid = "e53cb2dec13ec4243a3c83b2c62d05b6";

        /// <summary>World size of one logo pixel.</summary>
        private const float Pixel = 0.2f;

        /// <summary>
        /// Destruction carves on a grid of 0.04 world units times this: 5/3 gives exactly three carve cells per logo
        /// pixel, so the hole edge stays on the logo's grid and each shot bites about two pixels deep.
        /// </summary>
        private const float DestructionMultiplier = 5f / 3f;

        // Shapes sources sit far behind the main camera, where only the rasteriser's camera sees them.
        private static readonly Vector3 s_WordmarkSourcePosition = new(0f, 0f, -500f);
        private static readonly Vector3 s_FrameSourcePosition = new(200f, 0f, -500f);

        [MenuItem("Tools/Logo/Bake Sector Skirmish Logo Scene")]
        public static void Build()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                PopulateScene(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            Debug.Log($"Logo scene baked to {ScenePath}.");
        }

        private static void PopulateScene(Scene scene)
        {
            var wordmarkSource = Create(scene, "Wordmark Shapes").transform;
            wordmarkSource.SetPositionAndRotation(s_WordmarkSourcePosition, Quaternion.identity);
            wordmarkSource.localScale = Vector3.one * Pixel;
            var frameSource = Create(scene, "Frame Shapes").transform;
            frameSource.SetPositionAndRotation(s_FrameSourcePosition, Quaternion.identity);
            frameSource.localScale = Vector3.one * Pixel;
            SectorSkirmishLogoShapes shapes = SectorSkirmishLogoShapes.Build(wordmarkSource, frameSource);

            var unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
            Vector2 frameOrigin = -(Vector2)shapes.FrameSize * Pixel * 0.5f;

            Camera camera = CreateCamera(scene);

            var background = AssetDatabase.LoadAssetAtPath<GameObject>(BackgroundPath);
            if (background != null)
                PrefabUtility.InstantiatePrefab(background, scene);

            var settingsObject = Create(scene, "Destruction Settings");
            var globalSettings = settingsObject.AddComponent<DestructionObjectGlobalSettings>();
            SetObject(globalSettings, "settings", AssetDatabase.LoadAssetAtPath<DestructionObjectSettings>(DestructionSettingsPath));

            var pools = Create(scene, "Prefab Pools").AddComponent<PrefabPoolManager>();
            var poolsObject = new SerializedObject(pools);
            SerializedProperty poolList = poolsObject.FindProperty("pools");
            poolList.arraySize = s_PoolGuids.Length;
            for (int i = 0; i < s_PoolGuids.Length; i++)
            {
                SerializedProperty pool = poolList.GetArrayElementAtIndex(i);
                pool.FindPropertyRelative("prefab").FindPropertyRelative("m_AssetGUID").stringValue = s_PoolGuids[i];
                pool.FindPropertyRelative("initialSize").intValue = 8;
                pool.FindPropertyRelative("maxSize").intValue = 64;
            }
            poolsObject.ApplyModifiedPropertiesWithoutUndo();

            var frame = Create(scene, "Logo Frame");
            frame.transform.position = frameOrigin;
            var frameRenderer = frame.AddComponent<SpriteRenderer>();
            frameRenderer.sharedMaterial = unlit;
            frameRenderer.sortingOrder = 10;
            frameRenderer.sprite = Rasterise(frame, frameSource, shapes.FrameSize, frameRenderer, FramePath);

            var logo = Create(scene, "Logo Wordmark");
            logo.transform.position = frameOrigin + (Vector2)shapes.WordmarkOffset * Pixel;
            var logoRenderer = logo.AddComponent<SpriteRenderer>();
            logoRenderer.sharedMaterial = unlit;
            logoRenderer.sortingOrder = 11;
            logoRenderer.sprite = Rasterise(logo, wordmarkSource, shapes.WordmarkSize, logoRenderer, WordmarkPath);

            var pose = logo.AddComponent<PhysicsPose>();
            PhysicsBodyDefinition body = pose.definition;
            body.type = PhysicsBody.BodyType.Static;
            pose.definition = body;

            Vector2 wordmarkSize = (Vector2)shapes.WordmarkSize * Pixel;
            var area = logo.AddComponent<PhysicsAreaPolygon>();
            area.geometry = PolygonGeometry.CreateBox(wordmarkSize, 0f, new PhysicsTransform(wordmarkSize * 0.5f));

            var destruction = logo.AddComponent<DestructionObject>();
            var destructionObject = new SerializedObject(destruction);
            destructionObject.FindProperty("spriteRenderer").objectReferenceValue = logoRenderer;
            destructionObject.FindProperty("targetArea").objectReferenceValue = area;
            destructionObject.FindProperty("destructionMultiplier").floatValue = DestructionMultiplier;
            destructionObject.ApplyModifiedPropertiesWithoutUndo();

            var target = new GameObject("Shot Target").transform;
            target.SetParent(logo.transform, false);
            target.localPosition = ((Vector2)shapes.ShotPoint + new Vector2(0.5f, 0f)) * Pixel;

            var shooter = Create(scene, "Logo Shooter").AddComponent<LogoShooter>();
            var shooterObject = new SerializedObject(shooter);
            shooterObject.FindProperty("bulletPrefab").FindPropertyRelative("m_AssetGUID").stringValue = BulletGuid;
            shooterObject.FindProperty("target").objectReferenceValue = target;
            shooterObject.FindProperty("captureCamera").objectReferenceValue = camera;
            shooterObject.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Adds the rasteriser that rebuilds the sprite in Play Mode, and bakes its output for Edit Mode.</summary>
        private static Sprite Rasterise(GameObject owner, Transform source, Vector2Int size, SpriteRenderer target, string path)
        {
            var rasterizer = owner.AddComponent<ShapesRasterizer>();
            rasterizer.Source = source;
            rasterizer.Size = size;
            rasterizer.Target = target;
            EditorUtility.SetDirty(rasterizer);

            Texture2D texture = rasterizer.Rasterise();
            byte[] png = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);
            return WriteSprite(path, png);
        }

        private static Camera CreateCamera(Scene scene)
        {
            var cameraObject = Create(scene, "Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5.4f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Superficial35Palette.Black;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            return camera;
        }

        private static GameObject Create(Scene scene, string name)
        {
            var gameObject = new GameObject(name);
            SceneManager.MoveGameObjectToScene(gameObject, scene);
            return gameObject;
        }

        private static void SetObject(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Sprite WriteSprite(string path, byte[] png)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 1f / Pixel;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.isReadable = true;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var spriteSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(spriteSettings);
            spriteSettings.spriteAlignment = (int)SpriteAlignment.BottomLeft;
            spriteSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(spriteSettings);
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
