using System.IO;
using CQC.Game.UI.Palette;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.UI.Logo.Editor
{
    /// <summary>
    /// Bakes the Sector Skirmish logo art, bullet damage and debris included, and builds the LogoShot dev scene to
    /// frame it. The scene is built additively and closed again, so whatever is open in the Editor is left alone.
    /// </summary>
    [NoAutoStaticsCleanup]
    internal static class LogoSceneBuilder
    {
        private const string ArtFolder = "Assets/Sprites/Logo";
        private const string WordmarkPath = ArtFolder + "/SectorSkirmishWordmark.png";
        private const string FramePath = ArtFolder + "/SectorSkirmishFrame.png";
        private const string ScenePath = "Assets/Scenes/Devs/LogoShot.unity";
        private const string BackgroundPath = "Assets/Prefabs/Background.prefab";
        private const string UnlitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        /// <summary>World size of one logo pixel.</summary>
        private const float Pixel = 0.1f;

        [MenuItem("CQC/Scene Builders/Sector Skirmish Logo", priority = 303)]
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

            CreateCamera(scene);

            var background = AssetDatabase.LoadAssetAtPath<GameObject>(BackgroundPath);
            if (background != null)
                PrefabUtility.InstantiatePrefab(background, scene);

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
        }

        private static void CreateCamera(Scene scene)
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
        }

        private static GameObject Create(Scene scene, string name)
        {
            var gameObject = new GameObject(name);
            SceneManager.MoveGameObjectToScene(gameObject, scene);
            return gameObject;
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
