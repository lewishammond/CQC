using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CQC.Editor.Tools
{
    /// <summary>
    /// Creates a black and white emission-mask texture from a selected Sprite.
    /// The mask has the source texture's dimensions so it also works for sprites
    /// that are packed into a sprite sheet.
    /// </summary>
    public sealed class EmissionMapGeneratorWindow : EditorWindow
    {
        private enum EditMode
        {
            PickColour,
            AddPixels,
            RemovePixels
        }

        private enum PreviewMode
        {
            MaskOverSprite,
            EmissionAsAlpha
        }

        private const string DefaultSuffix = "_Emission";

        [SerializeField] private Sprite sourceSprite;
        [SerializeField] private Color selectedColor = Color.white;
        [SerializeField, Range(0f, 1f)] private float colorSimilarity = 0.1f;
        [SerializeField, Range(0f, 1f)] private float minimumAlpha = 0.01f;
        [SerializeField] private string outputPath;
        [SerializeField] private bool createUniquePath = true;
        [SerializeField] private EditMode editMode;
        [SerializeField, Min(1)] private int brushSize = 1;
        [SerializeField] private PreviewMode previewMode;
        [SerializeField, Range(0f, 1f)] private float previewAlpha = 0.55f;

        private Vector2 scrollPosition;
        private string statusMessage;
        private MessageType statusType = MessageType.Info;
        private sbyte[] pixelOverrides;
        private Color32[] cachedSourcePixels;
        private Texture2D maskPreview;
        private Texture2D emissionOnlyPreview;
        private Texture2D cachedTexture;

        [MenuItem("CQC/Windows/Emission Map Generator", priority = 540)]
        public static void Open()
        {
            EmissionMapGeneratorWindow window = GetWindow<EmissionMapGeneratorWindow>("Emission Map Generator");
            window.minSize = new Vector2(500f, 600f);
        }

        private void OnGUI()
        {
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            try
            {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Emission Map Generator", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Generates a white emission mask for pixels close to a selected colour. " +
                "The output keeps the source texture dimensions, including when the sprite is part of a sheet.",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(8f);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Source", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                sourceSprite = (Sprite)EditorGUILayout.ObjectField("Sprite", sourceSprite, typeof(Sprite), false);
                if (EditorGUI.EndChangeCheck())
                {
                    outputPath = sourceSprite == null ? string.Empty : GetDefaultOutputPath(sourceSprite);
                    ClearCachedTextureData();
                }
            }

            using (new EditorGUI.DisabledScope(sourceSprite == null))
            {
                DrawPreview();
                EditorGUILayout.Space(8f);

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField("Automatic Selection", EditorStyles.boldLabel);
                    selectedColor = EditorGUILayout.ColorField("Emission Colour", selectedColor);
                    colorSimilarity = EditorGUILayout.Slider(
                        new GUIContent("Colour Similarity", "0 matches only the chosen RGB value. 1 matches every colour."),
                        colorSimilarity,
                        0f,
                        1f);
                    minimumAlpha = EditorGUILayout.Slider(
                        new GUIContent("Minimum Source Alpha", "Pixels below this source alpha are never emitted."),
                        minimumAlpha,
                        0f,
                        1f);
                }

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField("Manual Pixel Edits", EditorStyles.boldLabel);
                    editMode = (EditMode)GUILayout.Toolbar((int)editMode, new[] { "Pick Colour", "Add Pixels", "Remove Pixels" });
                    if (editMode != EditMode.PickColour)
                    {
                        brushSize = EditorGUILayout.IntSlider(new GUIContent("Brush Size", "Brush diameter in source pixels."), brushSize, 1, 32);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            EditorGUILayout.LabelField("Paint directly on the source preview.", EditorStyles.wordWrappedMiniLabel);
                            if (GUILayout.Button("Reset Manual Edits", GUILayout.Width(130f)))
                            {
                                if (pixelOverrides != null)
                                {
                                    Array.Clear(pixelOverrides, 0, pixelOverrides.Length);
                                }

                                UpdateMaskPreview();
                            }
                        }
                    }
                    else
                    {
                        EditorGUILayout.LabelField("Click the composite preview to sample a colour.", EditorStyles.wordWrappedMiniLabel);
                    }
                }

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
                    outputPath = EditorGUILayout.TextField("Asset Path", outputPath);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("Use Default Path", GUILayout.Width(130f)))
                        {
                            outputPath = GetDefaultOutputPath(sourceSprite);
                        }
                    }

                    createUniquePath = EditorGUILayout.ToggleLeft("Create a unique path if it already exists", createUniquePath);
                    EditorGUILayout.LabelField("The generated texture is a linear, black-and-white mask. Selected pixels keep the source alpha.", EditorStyles.wordWrappedMiniLabel);
                }

                EditorGUILayout.Space(4f);
                if (GUILayout.Button("Generate Emission Map", GUILayout.Height(32f)))
                {
                    Generate();
                }
            }

            if (!string.IsNullOrEmpty(statusMessage))
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(statusMessage, statusType);
            }
            }
            finally
            {
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawPreview()
        {
            if (sourceSprite == null || sourceSprite.texture == null)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
            EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
            previewMode = (PreviewMode)EditorGUILayout.EnumPopup(
                new GUIContent("View", "Mask Over Sprite composites the actual mask over the source. Emission As Alpha shows only selected source pixels."),
                previewMode);
            previewAlpha = EditorGUILayout.Slider(
                new GUIContent("Preview Alpha", "Opacity of the mask overlay or emission-only preview."),
                previewAlpha,
                0f,
                1f);
            EditorGUILayout.LabelField(
                previewMode == PreviewMode.MaskOverSprite
                    ? "The black-and-white emission map is rendered over the source sprite."
                    : "Only source pixels selected for emission are visible.",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(6f);
            Rect textureRect = sourceSprite.textureRect;
            float previewWidth = Mathf.Min(position.width - 52f, 460f);
            float previewHeight = previewWidth * textureRect.height / textureRect.width;
            Rect previewRect = GUILayoutUtility.GetRect(previewWidth, previewHeight, GUILayout.ExpandWidth(false));
            previewRect.x = (position.width - previewWidth) * 0.5f;

            Rect uv = new Rect(
                textureRect.x / sourceSprite.texture.width,
                textureRect.y / sourceSprite.texture.height,
                textureRect.width / sourceSprite.texture.width,
                textureRect.height / sourceSprite.texture.height);
            UpdateMaskPreview();
            if (previewMode == PreviewMode.MaskOverSprite)
            {
                GUI.DrawTextureWithTexCoords(previewRect, sourceSprite.texture, uv, true);
                Color previousColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, previewAlpha);
                if (maskPreview != null)
                {
                    GUI.DrawTextureWithTexCoords(previewRect, maskPreview, uv, true);
                }

                GUI.color = previousColor;
            }
            else
            {
                EditorGUI.DrawRect(previewRect, new Color(0.12f, 0.12f, 0.12f, 1f));
                if (emissionOnlyPreview != null)
                {
                    Color previousColor = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, previewAlpha);
                    GUI.DrawTextureWithTexCoords(previewRect, emissionOnlyPreview, uv, true);
                    GUI.color = previousColor;
                }
            }

            EditorGUI.DrawRect(previewRect, new Color(1f, 1f, 1f, 0.08f));

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Emission Mask Preview", EditorStyles.boldLabel);
            Rect maskRect = GUILayoutUtility.GetRect(previewWidth, previewHeight, GUILayout.ExpandWidth(false));
            maskRect.x = (position.width - previewWidth) * 0.5f;
            if (maskPreview != null)
            {
                GUI.DrawTextureWithTexCoords(maskRect, maskPreview, uv, true);
            }

            Event currentEvent = Event.current;
            if (!previewRect.Contains(currentEvent.mousePosition) ||
                (currentEvent.type != EventType.MouseDown && currentEvent.type != EventType.MouseDrag))
            {
                return;
            }

            if (TryGetCachedSourcePixels(out Color32[] pixels))
            {
                float normalizedX = Mathf.InverseLerp(previewRect.xMin, previewRect.xMax, currentEvent.mousePosition.x);
                float normalizedY = 1f - Mathf.InverseLerp(previewRect.yMin, previewRect.yMax, currentEvent.mousePosition.y);
                int pixelX = Mathf.Clamp(Mathf.FloorToInt(textureRect.x + normalizedX * textureRect.width), 0, sourceSprite.texture.width - 1);
                int pixelY = Mathf.Clamp(Mathf.FloorToInt(textureRect.y + normalizedY * textureRect.height), 0, sourceSprite.texture.height - 1);
                if (editMode == EditMode.PickColour)
                {
                    selectedColor = pixels[pixelY * sourceSprite.texture.width + pixelX];
                    statusType = MessageType.Info;
                    statusMessage = $"Selected pixel colour at ({pixelX}, {pixelY}).";
                }
                else
                {
                    PaintPixels(pixelX, pixelY, editMode == EditMode.AddPixels);
                    UpdateMaskPreview();
                }

                currentEvent.Use();
                Repaint();
            }
            }
        }

        private void Generate()
        {
            try
            {
                if (sourceSprite == null || sourceSprite.texture == null)
                {
                    throw new InvalidOperationException("Select a source sprite first.");
                }

                if (!TryGetCachedSourcePixels(out Color32[] sourcePixels))
                {
                    throw new InvalidOperationException("Could not read the source texture.");
                }

                string assetPath = ValidateAssetPath(outputPath);
                if (createUniquePath)
                {
                    assetPath = AssetDatabase.GenerateUniqueAssetPath(assetPath);
                }

                Color32[] emissionPixels = BuildEmissionPixels(sourcePixels, sourceSprite.texture.width, sourceSprite.texture.height, sourceSprite.textureRect);
                var emissionTexture = new Texture2D(sourceSprite.texture.width, sourceSprite.texture.height, TextureFormat.RGBA32, false, true)
                {
                    name = Path.GetFileNameWithoutExtension(assetPath),
                    filterMode = sourceSprite.texture.filterMode,
                    wrapMode = sourceSprite.texture.wrapMode
                };
                emissionTexture.SetPixels32(emissionPixels);
                emissionTexture.Apply(false, false);

                string fullPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
                File.WriteAllBytes(fullPath, emissionTexture.EncodeToPNG());
                DestroyImmediate(emissionTexture);

                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                ConfigureGeneratedTexture(assetPath, sourceSprite.texture);
                AssetDatabase.SaveAssets();

                statusType = MessageType.Info;
                statusMessage = $"Generated emission map at {assetPath}.";
                Selection.activeObject = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                EditorGUIUtility.PingObject(Selection.activeObject);
            }
            catch (Exception exception)
            {
                statusType = MessageType.Error;
                statusMessage = exception.Message;
                Debug.LogException(exception);
            }
        }

        private Color32[] BuildEmissionPixels(Color32[] sourcePixels, int textureWidth, int textureHeight, Rect spriteRect)
        {
            var result = new Color32[sourcePixels.Length];
            int xMin = Mathf.Clamp(Mathf.FloorToInt(spriteRect.xMin), 0, textureWidth);
            int xMax = Mathf.Clamp(Mathf.CeilToInt(spriteRect.xMax), 0, textureWidth);
            int yMin = Mathf.Clamp(Mathf.FloorToInt(spriteRect.yMin), 0, textureHeight);
            int yMax = Mathf.Clamp(Mathf.CeilToInt(spriteRect.yMax), 0, textureHeight);
            float maximumDistanceSquared = colorSimilarity * colorSimilarity * 3f;
            Color32 target = selectedColor;
            byte alphaCutoff = (byte)Mathf.RoundToInt(minimumAlpha * byte.MaxValue);

            for (int y = yMin; y < yMax; y++)
            {
                int rowStart = y * textureWidth;
                for (int x = xMin; x < xMax; x++)
                {
                    int index = rowStart + x;
                    Color32 source = sourcePixels[index];
                    bool matchesColour = source.a >= alphaCutoff && ColorDistanceSquared(source, target) <= maximumDistanceSquared;
                    if (pixelOverrides[index] > 0)
                    {
                        matchesColour = true;
                    }
                    else if (pixelOverrides[index] < 0)
                    {
                        matchesColour = false;
                    }

                    if (!matchesColour)
                    {
                        result[index] = new Color32(0, 0, 0, source.a);
                        continue;
                    }

                    result[index] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, source.a);
                }
            }

            return result;
        }

        private static float ColorDistanceSquared(Color32 first, Color32 second)
        {
            float red = (first.r - second.r) / 255f;
            float green = (first.g - second.g) / 255f;
            float blue = (first.b - second.b) / 255f;
            return red * red + green * green + blue * blue;
        }

        private static bool TryGetSpritePixels(Texture2D texture, out Color32[] pixels)
        {
            pixels = null;
            if (texture == null)
            {
                return false;
            }

            if (texture.isReadable)
            {
                try
                {
                    pixels = texture.GetPixels32();
                    return true;
                }
                catch (Exception)
                {
                    // Some importers report readable data but cannot expose it
                    // while an import or platform conversion is in progress.
                    // Fall through to the GPU copy in that case.
                }
            }

            RenderTexture previous = RenderTexture.active;
            RenderTexture temporary = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D readableCopy = null;
            try
            {
                Graphics.Blit(texture, temporary);
                RenderTexture.active = temporary;
                readableCopy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, false);
                readableCopy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                readableCopy.Apply(false, false);
                pixels = readableCopy.GetPixels32();
                return true;
            }
            finally
            {
                if (readableCopy != null)
                {
                    DestroyImmediate(readableCopy);
                }

                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temporary);
            }
        }

        private bool TryGetCachedSourcePixels(out Color32[] pixels)
        {
            pixels = null;
            if (sourceSprite == null || sourceSprite.texture == null)
            {
                return false;
            }

            if (cachedSourcePixels == null || cachedTexture != sourceSprite.texture)
            {
                if (!TryGetSpritePixels(sourceSprite.texture, out cachedSourcePixels))
                {
                    return false;
                }

                cachedTexture = sourceSprite.texture;
                pixelOverrides = new sbyte[cachedSourcePixels.Length];
            }

            pixels = cachedSourcePixels;
            return true;
        }

        private void PaintPixels(int centerX, int centerY, bool addPixels)
        {
            if (pixelOverrides == null || sourceSprite == null)
            {
                return;
            }

            Rect spriteRect = sourceSprite.textureRect;
            int radius = brushSize - 1;
            int radiusSquared = radius * radius;
            int xMin = Mathf.Max(Mathf.FloorToInt(spriteRect.xMin), centerX - radius);
            int xMax = Mathf.Min(Mathf.CeilToInt(spriteRect.xMax) - 1, centerX + radius);
            int yMin = Mathf.Max(Mathf.FloorToInt(spriteRect.yMin), centerY - radius);
            int yMax = Mathf.Min(Mathf.CeilToInt(spriteRect.yMax) - 1, centerY + radius);
            int textureWidth = sourceSprite.texture.width;
            for (int y = yMin; y <= yMax; y++)
            {
                for (int x = xMin; x <= xMax; x++)
                {
                    int deltaX = x - centerX;
                    int deltaY = y - centerY;
                    if (deltaX * deltaX + deltaY * deltaY <= radiusSquared)
                    {
                        pixelOverrides[y * textureWidth + x] = addPixels ? (sbyte)1 : (sbyte)-1;
                    }
                }
            }
        }

        private void UpdateMaskPreview()
        {
            if (!TryGetCachedSourcePixels(out Color32[] sourcePixels) || sourceSprite == null)
            {
                return;
            }

            Texture2D texture = sourceSprite.texture;
            if (maskPreview == null || maskPreview.width != texture.width || maskPreview.height != texture.height)
            {
                if (maskPreview != null)
                {
                    DestroyImmediate(maskPreview);
                }

                maskPreview = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, true)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = texture.filterMode,
                    wrapMode = texture.wrapMode
                };
            }

            if (emissionOnlyPreview == null || emissionOnlyPreview.width != texture.width || emissionOnlyPreview.height != texture.height)
            {
                if (emissionOnlyPreview != null)
                {
                    DestroyImmediate(emissionOnlyPreview);
                }

                emissionOnlyPreview = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, true)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = texture.filterMode,
                    wrapMode = texture.wrapMode
                };
            }

            Color32[] emissionPixels = BuildEmissionPixels(sourcePixels, texture.width, texture.height, sourceSprite.textureRect);
            var visibleSourcePixels = new Color32[emissionPixels.Length];
            for (int i = 0; i < emissionPixels.Length; i++)
            {
                Color32 emission = emissionPixels[i];
                visibleSourcePixels[i] = emission.r > 0 ? sourcePixels[i] : new Color32(0, 0, 0, 0);
            }

            maskPreview.SetPixels32(emissionPixels);
            maskPreview.Apply(false, false);
            emissionOnlyPreview.SetPixels32(visibleSourcePixels);
            emissionOnlyPreview.Apply(false, false);
        }

        private void ClearCachedTextureData()
        {
            cachedSourcePixels = null;
            pixelOverrides = null;
            cachedTexture = null;
            if (maskPreview != null)
            {
                DestroyImmediate(maskPreview);
                maskPreview = null;
            }

            if (emissionOnlyPreview != null)
            {
                DestroyImmediate(emissionOnlyPreview);
                emissionOnlyPreview = null;
            }
        }

        private void OnDisable()
        {
            ClearCachedTextureData();
        }

        private static string GetDefaultOutputPath(Sprite sprite)
        {
            string sourcePath = AssetDatabase.GetAssetPath(sprite.texture);
            if (string.IsNullOrEmpty(sourcePath))
            {
                return "Assets/" + sprite.name + DefaultSuffix + ".png";
            }

            string directory = Path.GetDirectoryName(sourcePath)?.Replace('\\', '/') ?? "Assets";
            string spriteSuffix = sprite.name == sprite.texture.name ? string.Empty : "_" + sprite.name;
            return $"{directory}/{Path.GetFileNameWithoutExtension(sourcePath)}{spriteSuffix}{DefaultSuffix}.png";
        }

        private static string ValidateAssetPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("Choose an output path.");
            }

            string normalizedPath = path.Replace('\\', '/').Trim();
            if (!normalizedPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                !normalizedPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Output path must be a .png file inside the project's Assets folder.");
            }

            return normalizedPath;
        }

        private static void ConfigureGeneratedTexture(string assetPath, Texture2D sourceTexture)
        {
            if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer))
            {
                return;
            }

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = false;
            importer.filterMode = sourceTexture.filterMode;
            importer.wrapMode = sourceTexture.wrapMode;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }
}
