using System.IO;
using CQC.Game.Arena;
using CQC.Game.Maps;
using CQC.Game.UI.Palette;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Levels.Editor
{
    /// <summary>
    /// Makes a level's map-select preview: an orthographic picture of the level's preview area
    /// (<see cref="LevelRoot.PreviewArea"/>) exactly as the scene looks, without the arena edge, averaged down to
    /// 480×270 and snapped to Superficial35. Nothing is drawn on top.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class LevelPreviewRenderer
    {
        public const int Width = 480;
        public const int Height = 270;
        public const string OutputFolder = "Assets/Art/Maps";

        /// <summary>The scene is rendered this many times bigger, then averaged down, so small props keep their shape.</summary>
        private const int Supersample = 2;

        /// <summary>Renders <paramref name="root"/>'s preview area. Null if the scene couldn't be rendered.</summary>
        public static Color32[] Render(LevelRoot root)
        {
            Rect area = root.PreviewArea;
            int width = Width * Supersample, height = Height * Supersample;
            var cameraObject = new GameObject("Level Preview Camera") { hideFlags = HideFlags.HideAndDontSave };
            var renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            RenderTexture previous = RenderTexture.active;
            ArenaBounds arena = root.Arena;
            try
            {
                SceneManager.MoveGameObjectToScene(cameraObject, root.gameObject.scene);
                var camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = area.height * 0.5f;
                camera.aspect = (float)Width / Height;
                camera.transform.position = new Vector3(area.center.x, area.center.y, -10f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Superficial35Palette.Black;
                camera.nearClipPlane = 0.01f;
                camera.farClipPlane = 1000f;
                camera.targetTexture = renderTexture;

                // The arena's edge is painted into the background; leave it out of the picture.
                if (arena != null && arena.Background != null)
                    arena.Background.SetArena(arena.Center, 0f, default);
                camera.Render();
                camera.targetTexture = null;

                RenderTexture.active = renderTexture;
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply(false);
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"Map preview: couldn't render the level ({exception.Message}).");
                Object.DestroyImmediate(texture);
                return null;
            }
            finally
            {
                if (arena != null)
                    arena.ApplyToBackground();
                RenderTexture.active = previous;
                Object.DestroyImmediate(cameraObject);
                renderTexture.Release();
                Object.DestroyImmediate(renderTexture);
            }

            Color32[] source = texture.GetPixels32();
            Object.DestroyImmediate(texture);
            var pixels = new Color32[Width * Height];
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    Vector3 sum = Vector3.zero;
                    for (int sy = 0; sy < Supersample; sy++)
                    {
                        for (int sx = 0; sx < Supersample; sx++)
                        {
                            Color32 c = source[(y * Supersample + sy) * width + x * Supersample + sx];
                            sum += new Vector3(c.r, c.g, c.b);
                        }
                    }

                    sum /= Supersample * Supersample * 255f;
                    pixels[y * Width + x] = Superficial35PaletteUtility.Nearest(new Color(sum.x, sum.y, sum.z));
                }
            }

            return pixels;
        }

        /// <summary>
        /// Renders the level and saves it as <c>Assets/Art/Maps/&lt;variant&gt;_Preview.png</c>, then sets it as the
        /// variant's preview (and the map's, if the map has none). Returns the sprite, or null if rendering failed.
        /// </summary>
        public static Sprite RenderToAsset(LevelRoot root, MapVariant variant)
        {
            Color32[] pixels = Render(root);
            if (pixels == null)
                return null;

            Directory.CreateDirectory(OutputFolder);
            string path = $"{OutputFolder}/{variant.name}_Preview.png";
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            try
            {
                texture.SetPixels32(pixels);
                texture.Apply(false);
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);

            var serializedVariant = new SerializedObject(variant);
            serializedVariant.FindProperty("previewOverride").objectReferenceValue = sprite;
            serializedVariant.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(variant);

            if (variant.Map != null && variant.Map.Preview == null)
            {
                var serializedMap = new SerializedObject(variant.Map);
                serializedMap.FindProperty("preview").objectReferenceValue = sprite;
                serializedMap.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(variant.Map);
            }

            return sprite;
        }
    }
}
