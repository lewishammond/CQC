using System;
using System.Collections.Generic;
using System.IO;
using CQC.Game.UI.InputGlyphs;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;
using TMPro;
using Unity.VectorGraphics;

namespace CQC.Game.UI.InputGlyphs.Editor
{
    public static class InputGlyphCatalogBuilder
    {
        private const string Root = "Assets/Sprites/UI/ControllerGlyps";
        private const string CatalogPath = "Assets/Data/UI/InputGlyphCatalog.asset";
        private const string GeneratedRoot = "Assets/Generated/InputGlyphs";
        // The hub keeps its path and GUID so scenes and prefabs that reference it keep working. It holds no glyphs itself;
        // TMP finds every glyph through its fallbacks, one small atlas per controller family.
        private const string HubSpriteAssetPath = GeneratedRoot + "/ControllerGlyphsTMP.asset";
        private const string LegacyAtlasPath = GeneratedRoot + "/ControllerGlyphsTMP.png";
        private const int TileSize = 128;
        private const int HighQualityTileSize = 256;
        // Mipmaps blend neighbouring texels at lower levels, so keep enough clear space for four mip levels.
        private const int GlyphPadding = 16;

        [MenuItem("CQC/Tools/UI/Rebuild Input Glyph Catalog", priority = 561)]
        public static void Rebuild() => Rebuild(TileSize);

        [MenuItem("CQC/Tools/UI/Rebuild Input Glyph Catalog (High Quality 256px)", priority = 562)]
        public static void RebuildHighQuality() => Rebuild(HighQualityTileSize);

        private static void Rebuild(int tileSize)
        {
            InputGlyphCatalog catalog = AssetDatabase.LoadAssetAtPath<InputGlyphCatalog>(CatalogPath);
            if (catalog == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath)!);
                catalog = ScriptableObject.CreateInstance<InputGlyphCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            // Collapse visual variants onto one logical glyph name. If both a colour and
            // regular asset exist, the colour asset always wins.
            Dictionary<string, GlyphSource> preferredSources = new(StringComparer.OrdinalIgnoreCase);
            string[] files = Directory.GetFiles(Root, "*.*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                string extension = Path.GetExtension(file).ToLowerInvariant();
                if (extension is not (".svg" or ".png")) continue;
                string path = file.Replace('\\', '/');
                string guid = AssetDatabase.AssetPathToGUID(path);
                if (string.IsNullOrEmpty(guid)) continue;

                string sourceName = Path.GetFileNameWithoutExtension(path);
                string logicalName = NormalizeAssetName(sourceName);
                InputGlyphSet set = InferSet(path);
                GlyphSource candidate = new(
                    path,
                    guid,
                    set,
                    logicalName,
                    MakeSpriteTag(set, logicalName),
                    HasColourVariant(sourceName),
                    extension == ".svg");

                string key = $"{set}:{logicalName}";
                if (!preferredSources.TryGetValue(key, out GlyphSource current) || IsBetterSource(candidate, current))
                    preferredSources[key] = candidate;
            }

            List<GlyphSource> sources = new(preferredSources.Values);
            sources.Sort((left, right) => string.Compare(left.SpriteTag, right.SpriteTag, StringComparison.Ordinal));

            foreach (GlyphSource source in sources)
            {
                if (source.IsColourVariant)
                    Debug.Log($"Input glyph colour source: {source.SpriteTag} <- {source.Path}");
            }

            Dictionary<InputGlyphSet, TMP_SpriteAsset> setSpriteAssets = BuildTextSpriteAssets(sources, tileSize);

            // Several differently named files can resolve to the same Input System control.
            // Resolve that collision here too, so a colour glyph can never be overwritten by
            // a regular/outline variant later in the scan.
            Dictionary<string, GlyphSource> entrySources = new(StringComparer.OrdinalIgnoreCase);
            foreach (GlyphSource source in sources)
            {
                foreach (string controlPath in InferControlPaths(source.Name))
                {
                    string key = $"{source.Set}:{controlPath}";
                    if (!entrySources.TryGetValue(key, out GlyphSource current) || IsBetterSource(source, current))
                        entrySources[key] = source;
                }
            }

            List<GlyphEntry> entries = new();
            foreach (KeyValuePair<string, GlyphSource> pair in entrySources)
            {
                GlyphSource source = pair.Value;
                string controlPath = pair.Key[(pair.Key.IndexOf(':') + 1)..];
                entries.Add(GlyphEntry.Create(
                    source.Set,
                    controlPath,
                    AssetDatabase.LoadAssetAtPath<Sprite>(source.Path),
                    setSpriteAssets[source.Set],
                    source.SpriteTag));
            }

            catalog.ReplaceEntries(entries);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"Built {entries.Count} input glyph catalog entries.");
        }

        private static Dictionary<InputGlyphSet, TMP_SpriteAsset> BuildTextSpriteAssets(IReadOnlyList<GlyphSource> sources, int tileSize)
        {
            Directory.CreateDirectory(GeneratedRoot);
            Dictionary<InputGlyphSet, List<GlyphSource>> bySet = new();
            foreach (GlyphSource source in sources)
            {
                if (!bySet.TryGetValue(source.Set, out List<GlyphSource> list))
                    bySet[source.Set] = list = new List<GlyphSource>();
                list.Add(source);
            }

            TMP_SpriteAsset hub = LoadOrCreateSpriteAsset(HubSpriteAssetPath);
            Dictionary<InputGlyphSet, TMP_SpriteAsset> built = new();
            foreach (KeyValuePair<InputGlyphSet, List<GlyphSource>> pair in bySet)
            {
                string basePath = $"{GeneratedRoot}/ControllerGlyphsTMP_{pair.Key}";
                TMP_SpriteAsset setAsset = BuildTextSpriteAsset(pair.Value, tileSize, basePath + ".png", basePath + ".asset");
                // One string can mix families (keyboard plus the generic fallback), so every family reaches the others via the hub.
                setAsset.fallbackSpriteAssets = new List<TMP_SpriteAsset> { hub };
                EditorUtility.SetDirty(setAsset);
                built[pair.Key] = setAsset;
            }

            BuildHub(hub, built.Values);
            DeleteStaleGeneratedFiles(built.Keys);
            AssetDatabase.SaveAssets();
            return built;
        }

        private static void BuildHub(TMP_SpriteAsset hub, IEnumerable<TMP_SpriteAsset> setAssets)
        {
            hub.spriteSheet = null;
            SerializedObject serializedHub = new SerializedObject(hub);
            serializedHub.FindProperty("m_GlyphTable").arraySize = 0;
            serializedHub.FindProperty("m_SpriteCharacterTable").arraySize = 0;
            serializedHub.ApplyModifiedPropertiesWithoutUndo();
            hub.spriteGlyphTable.Clear();
            hub.spriteCharacterTable.Clear();
            hub.fallbackSpriteAssets = new List<TMP_SpriteAsset>(setAssets);
            Material material = EnsureMaterial(hub);
            material.SetTexture(ShaderUtilities.ID_MainTex, null);
            hub.UpdateLookupTables();
            EditorUtility.SetDirty(material);
            EditorUtility.SetDirty(hub);
        }

        // Removes the old single atlas and the atlases of families that no longer have glyphs.
        private static void DeleteStaleGeneratedFiles(ICollection<InputGlyphSet> builtSets)
        {
            AssetDatabase.DeleteAsset(LegacyAtlasPath);
            foreach (InputGlyphSet set in Enum.GetValues(typeof(InputGlyphSet)))
            {
                if (builtSets.Contains(set))
                    continue;
                AssetDatabase.DeleteAsset($"{GeneratedRoot}/ControllerGlyphsTMP_{set}.png");
                AssetDatabase.DeleteAsset($"{GeneratedRoot}/ControllerGlyphsTMP_{set}.asset");
            }
        }

        private static TMP_SpriteAsset LoadOrCreateSpriteAsset(string path)
        {
            TMP_SpriteAsset spriteAsset = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(path);
            if (spriteAsset == null)
            {
                spriteAsset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                AssetDatabase.CreateAsset(spriteAsset, path);
            }

            // A new asset has no version, which makes UpdateLookupTables run TMP's legacy upgrade: it wipes the
            // tables and throws on the missing legacy sprite list. Stamp the current format instead.
            using SerializedObject serialized = new SerializedObject(spriteAsset);
            SerializedProperty version = serialized.FindProperty("m_Version");
            if (string.IsNullOrEmpty(version.stringValue))
            {
                version.stringValue = "1.1.0";
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return spriteAsset;
        }

        private static Material EnsureMaterial(TMP_SpriteAsset spriteAsset)
        {
            Material material = spriteAsset.material;
            if (material != null)
                return material;
            material = new Material(Shader.Find("TextMeshPro/Sprite")) { name = spriteAsset.name + " Material" };
            AssetDatabase.AddObjectToAsset(material, spriteAsset);
            spriteAsset.material = material;
            return material;
        }

        private static TMP_SpriteAsset BuildTextSpriteAsset(IReadOnlyList<GlyphSource> sources, int tileSize, string atlasPath, string spriteAssetPath)
        {
            // Every glyph is rasterized at the same height and only its width follows the aspect ratio,
            // so wide keycaps (Space, Enter) match the height and baseline of square buttons in TMP text.
            // Glyphs are shelf-packed left to right, with padding so bilinear sampling cannot bleed.
            List<Sprite> sprites = new(sources.Count);
            List<Vector2Int> rasterSizes = new(sources.Count);
            foreach (GlyphSource source in sources)
            {
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(source.Path);
                if (sprite == null) throw new InvalidOperationException($"Input glyph is not a Sprite: {source.Path}");
                sprites.Add(sprite);
                rasterSizes.Add(GetRasterSize(sprite, tileSize));
            }

            // Unity only block-compresses (BC7) a mipmapped texture when every mip level is a multiple of 4, which in
            // practice means power-of-two sides. A non-power-of-two atlas silently imports as uncompressed RGBA32 (4x the size).
            // Try each power-of-two row width and keep the one whose padded atlas is smallest.
            List<RectInt> glyphRects = null;
            int atlasWidth = 0;
            int atlasHeight = 0;
            // Capped at 4096 so no atlas becomes a long strip that older GPUs cannot load.
            for (int rowWidth = tileSize; rowWidth <= 4096; rowWidth *= 2)
            {
                List<RectInt> rects = Pack(rasterSizes, rowWidth, tileSize, out int usedWidth, out int usedHeight);
                int width = Mathf.NextPowerOfTwo(usedWidth);
                int height = Mathf.NextPowerOfTwo(usedHeight);
                bool better = glyphRects == null
                    || (long)width * height < (long)atlasWidth * atlasHeight
                    || ((long)width * height == (long)atlasWidth * atlasHeight && Mathf.Max(width, height) < Mathf.Max(atlasWidth, atlasHeight));
                if (better)
                {
                    glyphRects = rects;
                    atlasWidth = width;
                    atlasHeight = height;
                }
            }

            int maxSupportedTextureSize = Mathf.Min(16384, SystemInfo.maxTextureSize);
            if (atlasWidth > maxSupportedTextureSize || atlasHeight > maxSupportedTextureSize)
            {
                throw new InvalidOperationException(
                    $"Input glyph atlas would be {atlasWidth}x{atlasHeight}, but this editor supports a maximum texture size of {maxSupportedTextureSize}. " +
                    "Reduce the source count/tile size or split the glyph atlas.");
            }

            Texture2D atlas = new Texture2D(atlasWidth, atlasHeight, TextureFormat.RGBA32, false, true);
            atlas.SetPixels(new Color[atlas.width * atlas.height]);

            // SVG sprites store their fill colours in vector vertex/gradient data. Rendering them
            // with a generic Unlit/Transparent material turns those coloured glyphs white. Unity's
            // Vector Graphics API explicitly expects Unlit/Vector or Unlit/VectorGradient here.
            // VectorGradient also handles ordinary flat-colour vector sprites, so use it whenever
            // available and fall back to Unlit/Vector for older package/editor versions.
            Shader vectorShader = Shader.Find("Unlit/VectorGradient") ?? Shader.Find("Unlit/Vector");
            if (vectorShader == null)
            {
                throw new InvalidOperationException(
                    "Could not find Unity Vector Graphics shader 'Unlit/VectorGradient' or 'Unlit/Vector'. " +
                    "Make sure the Vector Graphics package is installed/imported before rebuilding input glyphs.");
            }

            Shader rasterShader = Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default");
            if (rasterShader == null)
                throw new InvalidOperationException("Could not find a shader for raster input glyphs.");

            Material vectorMaterial = new Material(vectorShader);
            Material rasterMaterial = new Material(rasterShader);
            try
            {
                for (int index = 0; index < sources.Count; index++)
                {
                    Material renderMaterial = sources[index].IsVector ? vectorMaterial : rasterMaterial;
                    RectInt glyphRect = glyphRects[index];
                    Texture2D tile = VectorUtils.RenderSpriteToTexture2D(
                        sprites[index],
                        glyphRect.width,
                        glyphRect.height,
                        renderMaterial,
                        4);
                    atlas.SetPixels(glyphRect.x, glyphRect.y, glyphRect.width, glyphRect.height, tile.GetPixels());
                    UnityEngine.Object.DestroyImmediate(tile);
                }

                File.WriteAllBytes(atlasPath, atlas.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(vectorMaterial);
                UnityEngine.Object.DestroyImmediate(rasterMaterial);
                UnityEngine.Object.DestroyImmediate(atlas);
            }

            AssetDatabase.ImportAsset(atlasPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(atlasPath);
            importer.textureType = TextureImporterType.Default;
            // TMP reads glyph rects from the sprite asset, not Unity sprites. Stale sprite rects from a
            // previous, larger atlas make the reimport throw when the atlas layout changes.
            importer.spriteImportMode = SpriteImportMode.None;
            // Glyphs are drawn much smaller than their 128px tiles. Without mipmaps that minification aliases into hard,
            // jagged edges, so generate Kaiser mipmaps and sample them trilinearly.
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.isReadable = false;
            // High-quality block compression (BC7 on desktop): near-lossless for flat glyph art, a quarter of RGBA32's size.
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            // Glyph rects are authored in exact source pixels. Never let Unity resize an NPOT
            // atlas or clamp a 256px rebuild to 8192, otherwise TMP samples the wrong UVs.
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = Mathf.NextPowerOfTwo(Mathf.Max(atlasWidth, atlasHeight));
            importer.SaveAndReimport();

            Texture2D spriteSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath);
            TMP_SpriteAsset spriteAsset = LoadOrCreateSpriteAsset(spriteAssetPath);

            spriteAsset.spriteSheet = spriteSheet;
            SerializedObject serializedSpriteAsset = new SerializedObject(spriteAsset);
            serializedSpriteAsset.FindProperty("m_GlyphTable").arraySize = 0;
            serializedSpriteAsset.FindProperty("m_SpriteCharacterTable").arraySize = 0;
            serializedSpriteAsset.ApplyModifiedPropertiesWithoutUndo();
            spriteAsset.spriteGlyphTable.Clear();
            spriteAsset.spriteCharacterTable.Clear();
            for (int index = 0; index < sources.Count; index++)
            {
                RectInt glyphRect = glyphRects[index];
                float logicalScale = TileSize / (float)tileSize;
                float width = glyphRect.width * logicalScale;
                float height = glyphRect.height * logicalScale;
                TMP_SpriteGlyph glyph = new TMP_SpriteGlyph
                {
                    index = (uint)index,
                    metrics = new GlyphMetrics(width, height, 0, height * 0.875f, width),
                    glyphRect = new GlyphRect(
                        glyphRect.x,
                        glyphRect.y,
                        glyphRect.width,
                        glyphRect.height),
                    scale = 1f
                };
                spriteAsset.spriteGlyphTable.Add(glyph);
                spriteAsset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, glyph) { name = sources[index].SpriteTag, scale = 1f });
            }

            Material material = EnsureMaterial(spriteAsset);
            material.SetTexture(ShaderUtilities.ID_MainTex, spriteSheet);
            spriteAsset.UpdateLookupTables();
            EditorUtility.SetDirty(material);
            EditorUtility.SetDirty(spriteAsset);
            return spriteAsset;
        }

        private static List<RectInt> Pack(IReadOnlyList<Vector2Int> sizes, int rowWidth, int tileSize, out int usedWidth, out int usedHeight)
        {
            List<RectInt> rects = new(sizes.Count);
            int cursorX = 0;
            int cursorY = 0;
            usedWidth = 0;
            foreach (Vector2Int size in sizes)
            {
                if (cursorX > 0 && cursorX + size.x > rowWidth)
                {
                    cursorX = 0;
                    cursorY += tileSize + GlyphPadding;
                }

                rects.Add(new RectInt(cursorX, cursorY, size.x, size.y));
                cursorX += size.x + GlyphPadding;
                usedWidth = Mathf.Max(usedWidth, cursorX - GlyphPadding);
            }

            usedHeight = cursorY + tileSize;
            return rects;
        }

        private static Vector2Int GetRasterSize(Sprite sprite, int tileSize)
        {
            float aspect = sprite.rect.width / sprite.rect.height;
            return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(tileSize * aspect)), tileSize);
        }

        private static string MakeSpriteTag(InputGlyphSet set, string name) => $"{set}_{name}".ToLowerInvariant();

        private static string NormalizeAssetName(string name)
        {
            string[] parts = name.Split('_', StringSplitOptions.RemoveEmptyEntries);
            List<string> normalizedParts = new(parts.Length);
            foreach (string part in parts)
            {
                if (part.Equals("color", StringComparison.OrdinalIgnoreCase) ||
                    part.Equals("colour", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                normalizedParts.Add(part);
            }

            return normalizedParts.Count == 0 ? name : string.Join("_", normalizedParts);
        }

        private static bool HasColourVariant(string name)
        {
            foreach (string part in name.Split('_', StringSplitOptions.RemoveEmptyEntries))
            {
                if (part.Equals("color", StringComparison.OrdinalIgnoreCase) ||
                    part.Equals("colour", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsBetterSource(GlyphSource candidate, GlyphSource current)
        {
            if (candidate.IsColourVariant != current.IsColourVariant)
                return candidate.IsColourVariant;

            if (candidate.IsVector != current.IsVector)
                return candidate.IsVector;

            return string.Compare(candidate.Path, current.Path, StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static string[] One(string value) => new[] { value };
        private static string[] Two(string first, string second) => new[] { first, second };

        private readonly struct GlyphSource
        {
            public GlyphSource(
                string path,
                string guid,
                InputGlyphSet set,
                string name,
                string spriteTag,
                bool isColourVariant,
                bool isVector)
            {
                Path = path;
                Guid = guid;
                Set = set;
                Name = name;
                SpriteTag = spriteTag;
                IsColourVariant = isColourVariant;
                IsVector = isVector;
            }

            public string Path { get; }
            public string Guid { get; }
            public InputGlyphSet Set { get; }
            public string Name { get; }
            public string SpriteTag { get; }
            public bool IsColourVariant { get; }
            public bool IsVector { get; }
        }

        private static InputGlyphSet InferSet(string path) => path switch
        {
            var value when value.Contains("Keyboard & Mouse", StringComparison.OrdinalIgnoreCase) => InputGlyphSet.KeyboardMouse,
            var value when value.Contains("Steam Controller", StringComparison.OrdinalIgnoreCase) => InputGlyphSet.SteamController,
            var value when value.Contains("Steam Deck", StringComparison.OrdinalIgnoreCase) => InputGlyphSet.SteamDeck,
            var value when value.Contains("Switch 2", StringComparison.OrdinalIgnoreCase) => InputGlyphSet.Switch2,
            var value when value.Contains("Nintendo Switch", StringComparison.OrdinalIgnoreCase) => InputGlyphSet.Switch,
            var value when value.Contains("PlayStation", StringComparison.OrdinalIgnoreCase) => InputGlyphSet.PlayStation,
            var value when value.Contains("Xbox", StringComparison.OrdinalIgnoreCase) => InputGlyphSet.Xbox,
            _ => InputGlyphSet.GenericGamepad
        };

        private static IEnumerable<string> InferControlPaths(string assetName)
        {
            string name = assetName.ToLowerInvariant().Replace("_outline", string.Empty);
            if (TryGetKeyboardPaths(name, out string[] keyboardPaths)) return keyboardPaths;

            switch (name)
            {
                case "xbox_button_a": case "playstation_button_cross": case "playstation_cross": case "switch_button_b": case "steam_button_a": case "steamdeck_button_a": case "generic_button": case "generic_button_trigger_a": return One("<Gamepad>/buttonSouth");
                case "xbox_button_b": case "playstation_button_circle": case "playstation_circle": case "switch_button_a": case "steam_button_b": case "steamdeck_button_b": case "generic_button_trigger_b": return One("<Gamepad>/buttonEast");
                case "xbox_button_x": case "playstation_button_square": case "playstation_square": case "switch_button_y": case "steam_button_x": case "steamdeck_button_x": case "generic_button_trigger_c": return One("<Gamepad>/buttonWest");
                case "xbox_button_y": case "playstation_button_triangle": case "playstation_triangle": case "switch_button_x": case "steam_button_y": case "steamdeck_button_y": return One("<Gamepad>/buttonNorth");
                case "xbox_lb": case "playstation_trigger_l1": case "switch_button_l": case "controller_button_l1": case "steamdeck_button_l1": return One("<Gamepad>/leftShoulder");
                case "xbox_rb": case "playstation_trigger_r1": case "switch_button_r": case "controller_button_r1": case "steamdeck_button_r1": return One("<Gamepad>/rightShoulder");
                case "xbox_lt": case "playstation_trigger_l2": case "switch_button_zl": case "controller_button_l2": case "steamdeck_button_l2": return One("<Gamepad>/leftTrigger");
                case "xbox_rt": case "playstation_trigger_r2": case "switch_button_zr": case "controller_button_r2": case "steamdeck_button_r2": return One("<Gamepad>/rightTrigger");
                case "xbox_ls": case "playstation_button_l3": case "switch_button_gl": return One("<Gamepad>/leftStickPress");
                case "xbox_rs": case "playstation_button_r3": case "switch_button_gr": return One("<Gamepad>/rightStickPress");
                case "xbox_button_start": case "xbox_button_menu": case "playstation4_button_options": case "playstation5_button_options": case "switch_button_plus": return One("<Gamepad>/start");
                case "xbox_button_back": case "xbox_button_view": case "playstation3_button_select": case "playstation4_button_share": case "playstation5_button_create": case "switch_button_minus": return One("<Gamepad>/select");
                case "xbox_guide": case "switch_button_home": return One("<Gamepad>/systemButton");
                default: return InferDirectionalGamepadPaths(name, assetName);
            }
        }

        private static string[] InferDirectionalGamepadPaths(string name, string assetName)
        {
            if (name.EndsWith("_dpad_up", StringComparison.Ordinal)) return One("<Gamepad>/dpad/up");
            if (name.EndsWith("_dpad_down", StringComparison.Ordinal)) return One("<Gamepad>/dpad/down");
            if (name.EndsWith("_dpad_left", StringComparison.Ordinal)) return One("<Gamepad>/dpad/left");
            if (name.EndsWith("_dpad_right", StringComparison.Ordinal)) return One("<Gamepad>/dpad/right");
            if (name.EndsWith("_dpad", StringComparison.Ordinal) || name.EndsWith("_dpad_all", StringComparison.Ordinal)) return One("<Gamepad>/dpad");
            if (name.EndsWith("_stick_l_up", StringComparison.Ordinal)) return One("<Gamepad>/leftStick/up");
            if (name.EndsWith("_stick_l_down", StringComparison.Ordinal)) return One("<Gamepad>/leftStick/down");
            if (name.EndsWith("_stick_l_left", StringComparison.Ordinal)) return One("<Gamepad>/leftStick/left");
            if (name.EndsWith("_stick_l_right", StringComparison.Ordinal)) return One("<Gamepad>/leftStick/right");
            if (name.EndsWith("_stick_r_up", StringComparison.Ordinal)) return One("<Gamepad>/rightStick/up");
            if (name.EndsWith("_stick_r_down", StringComparison.Ordinal)) return One("<Gamepad>/rightStick/down");
            if (name.EndsWith("_stick_r_left", StringComparison.Ordinal)) return One("<Gamepad>/rightStick/left");
            if (name.EndsWith("_stick_r_right", StringComparison.Ordinal)) return One("<Gamepad>/rightStick/right");
            if (name.EndsWith("_stick_l", StringComparison.Ordinal)) return One("<Gamepad>/leftStick");
            if (name.EndsWith("_stick_r", StringComparison.Ordinal)) return One("<Gamepad>/rightStick");
            return One($"glyph:{assetName}");
        }

        private static bool TryGetKeyboardPaths(string name, out string[] paths)
        {
            if (!name.StartsWith("keyboard_", StringComparison.Ordinal))
            {
                paths = null;
                return false;
            }

            string key = name["keyboard_".Length..];
            if (key.Length == 1 && char.IsLetterOrDigit(key[0]))
            {
                paths = One($"<Keyboard>/{key}");
                return true;
            }

            paths = key switch
            {
                "enter" or "return" => Two("<Keyboard>/enter", "<Keyboard>/numpadEnter"),
                "escape" => One("<Keyboard>/escape"),
                "space" => One("<Keyboard>/space"),
                "tab" => One("<Keyboard>/tab"),
                "backspace" => One("<Keyboard>/backspace"),
                "delete" => One("<Keyboard>/delete"),
                "insert" => One("<Keyboard>/insert"),
                "home" => One("<Keyboard>/home"),
                "end" => One("<Keyboard>/end"),
                "page_up" => One("<Keyboard>/pageUp"),
                "page_down" => One("<Keyboard>/pageDown"),
                "arrow_up" => One("<Keyboard>/upArrow"),
                "arrow_down" => One("<Keyboard>/downArrow"),
                "arrow_left" => One("<Keyboard>/leftArrow"),
                "arrow_right" => One("<Keyboard>/rightArrow"),
                "shift" => Two("<Keyboard>/leftShift", "<Keyboard>/rightShift"),
                "ctrl" => Two("<Keyboard>/leftCtrl", "<Keyboard>/rightCtrl"),
                "alt" or "option" => Two("<Keyboard>/leftAlt", "<Keyboard>/rightAlt"),
                "command" or "win" => Two("<Keyboard>/leftMeta", "<Keyboard>/rightMeta"),
                "capslock" => One("<Keyboard>/capsLock"),
                "numlock" => One("<Keyboard>/numLock"),
                "scroll_lock" => One("<Keyboard>/scrollLock"),
                "printscreen" => One("<Keyboard>/printScreen"),
                "pause" or "pause_break" => One("<Keyboard>/pause"),
                "minus" => One("<Keyboard>/minus"),
                "equals" => One("<Keyboard>/equals"),
                "comma" => One("<Keyboard>/comma"),
                "period" => One("<Keyboard>/period"),
                "semicolon" => One("<Keyboard>/semicolon"),
                "apostrophe" or "quote" => One("<Keyboard>/quote"),
                "slash_forward" => One("<Keyboard>/slash"),
                "slash_back" => One("<Keyboard>/backslash"),
                "bracket_open" => One("<Keyboard>/leftBracket"),
                "bracket_close" => One("<Keyboard>/rightBracket"),
                _ => null
            };
            return paths != null;
        }
    }
}
