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
    /// Bakes the Sector Skirmish logo art and builds the LogoShot dev scene around it: the wordmark is a real
    /// DestructionObject on a static body, and a LogoShooter fires pooled game bullets at it in Play Mode. The scene is
    /// built additively and closed again, so whatever is open in the Editor is left alone.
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
        private const float Pixel = 0.1f;

        /// <summary>
        /// Destruction carves on a grid of 0.04 world units times this: 1.25 gives exactly two carve cells per logo
        /// pixel, so the hole edge stays on the logo's grid and each shot bites about three pixels deep.
        /// </summary>
        private const float DestructionMultiplier = 1.25f;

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
            SectorSkirmishLogoArt art = SectorSkirmishLogoArt.Paint();
            Sprite wordmark = WriteSprite(WordmarkPath, art.Wordmark.EncodePng());
            Sprite decor = WriteSprite(FramePath, art.Decor.EncodePng());

            var unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
            Vector2 frameOrigin = -new Vector2(art.Decor.Width, art.Decor.Height) * Pixel * 0.5f;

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
            frameRenderer.sprite = decor;

            var logo = Create(scene, "Logo Wordmark");
            logo.transform.position = frameOrigin + (Vector2)art.WordmarkOffset * Pixel;
            var logoRenderer = logo.AddComponent<SpriteRenderer>();
            logoRenderer.sharedMaterial = unlit;
            logoRenderer.sortingOrder = 11;
            logoRenderer.sprite = wordmark;

            var pose = logo.AddComponent<PhysicsPose>();
            PhysicsBodyDefinition body = pose.definition;
            body.type = PhysicsBody.BodyType.Static;
            pose.definition = body;

            Vector2 wordmarkSize = new Vector2(art.Wordmark.Width, art.Wordmark.Height) * Pixel;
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
            target.localPosition = ((Vector2)art.ShotPoint + new Vector2(0.5f, 1f)) * Pixel;

            var shooter = Create(scene, "Logo Shooter").AddComponent<LogoShooter>();
            var shooterObject = new SerializedObject(shooter);
            shooterObject.FindProperty("bulletPrefab").FindPropertyRelative("m_AssetGUID").stringValue = BulletGuid;
            shooterObject.FindProperty("target").objectReferenceValue = target;
            shooterObject.FindProperty("captureCamera").objectReferenceValue = camera;
            shooterObject.ApplyModifiedPropertiesWithoutUndo();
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
