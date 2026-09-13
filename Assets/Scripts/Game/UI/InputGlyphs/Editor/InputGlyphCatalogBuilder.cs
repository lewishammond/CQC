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
        private const string TextAtlasPath = GeneratedRoot + "/ControllerGlyphsTMP.png";
        private const string TextSpriteAssetPath = GeneratedRoot + "/ControllerGlyphsTMP.asset";
        private const int TileSize = 128;
        private const int HighQualityTileSize = 256;

        [MenuItem("CQC/UI/Rebuild Input Glyph Catalog")]
        public static void Rebuild() => Rebuild(TileSize);

        [MenuItem("CQC/UI/Rebuild Input Glyph Catalog (High Quality 256px)")]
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

            List<GlyphSource> sources = new();
            foreach (string file in Directory.GetFiles(Root, "*.*", SearchOption.AllDirectories))
            {
                string extension = Path.GetExtension(file).ToLowerInvariant();
                if (extension is not (".svg" or ".png")) continue;
                string path = file.Replace('\\', '/');
                string guid = AssetDatabase.AssetPathToGUID(path);
                if (string.IsNullOrEmpty(guid)) continue;

                string name = Path.GetFileNameWithoutExtension(path);
                InputGlyphSet set = InferSet(path);
                sources.Add(new GlyphSource(path, guid, set, name, MakeSpriteTag(set, name)));
            }

            TMP_SpriteAsset textSpriteAsset = BuildTextSpriteAsset(sources, tileSize);
            List<GlyphEntry> entries = new();
            foreach (GlyphSource source in sources)
            {
                foreach (string controlPath in InferControlPaths(source.Name))
                {
                    entries.Add(GlyphEntry.Create(
                        source.Set,
                        controlPath,
                        AssetDatabase.LoadAssetAtPath<Sprite>(source.Path),
                        textSpriteAsset,
                        source.SpriteTag));
                }
            }

            catalog.ReplaceEntries(entries);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"Built {entries.Count} input glyph catalog entries.");
        }

        private static TMP_SpriteAsset BuildTextSpriteAsset(IReadOnlyList<GlyphSource> sources, int tileSize)
        {
            Directory.CreateDirectory(GeneratedRoot);
            int columns = Mathf.CeilToInt(Mathf.Sqrt(sources.Count));
            int rows = Mathf.CeilToInt(sources.Count / (float)columns);
            Texture2D atlas = new Texture2D(columns * tileSize, rows * tileSize, TextureFormat.RGBA32, false, true);
            atlas.SetPixels(new Color[atlas.width * atlas.height]);

            Material rasterMaterial = new Material(Shader.Find("Unlit/Transparent"));
            try
            {
                for (int index = 0; index < sources.Count; index++)
                {
                    Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(sources[index].Path);
                    if (sprite == null) throw new InvalidOperationException($"Input glyph is not a Sprite: {sources[index].Path}");

                    Texture2D tile = VectorUtils.RenderSpriteToTexture2D(sprite, tileSize, tileSize, rasterMaterial, 4);
                    int x = index % columns * tileSize;
                    int y = index / columns * tileSize;
                    atlas.SetPixels(x, y, tileSize, tileSize, tile.GetPixels());
                    UnityEngine.Object.DestroyImmediate(tile);
                }

                File.WriteAllBytes(TextAtlasPath, atlas.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rasterMaterial);
                UnityEngine.Object.DestroyImmediate(atlas);
            }

            AssetDatabase.ImportAsset(TextAtlasPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(TextAtlasPath);
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            // The atlas is larger than Unity's default 2048px import cap.  Its glyph rects are
            // authored in source pixels, so downscaling would make TMP sample the wrong UVs.
            importer.maxTextureSize = 8192;
            importer.SaveAndReimport();

            Texture2D spriteSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(TextAtlasPath);
            TMP_SpriteAsset spriteAsset = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(TextSpriteAssetPath);
            if (spriteAsset == null)
            {
                spriteAsset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                AssetDatabase.CreateAsset(spriteAsset, TextSpriteAssetPath);
            }

            spriteAsset.spriteSheet = spriteSheet;
            SerializedObject serializedSpriteAsset = new SerializedObject(spriteAsset);
            serializedSpriteAsset.FindProperty("m_GlyphTable").arraySize = 0;
            serializedSpriteAsset.FindProperty("m_SpriteCharacterTable").arraySize = 0;
            serializedSpriteAsset.ApplyModifiedPropertiesWithoutUndo();
            spriteAsset.spriteGlyphTable.Clear();
            spriteAsset.spriteCharacterTable.Clear();
            for (int index = 0; index < sources.Count; index++)
            {
                int x = index % columns * tileSize;
                int y = index / columns * tileSize;
                TMP_SpriteGlyph glyph = new TMP_SpriteGlyph
                {
                    index = (uint)index,
                    // TMP positions a glyph from its baseline. This keeps the icon's visual
                    // centre aligned with the adjacent font glyph rather than its source tile.
                    metrics = new GlyphMetrics(tileSize, tileSize, 0, tileSize * 0.875f, tileSize),
                    glyphRect = new GlyphRect(x, y, tileSize, tileSize),
                    scale = 1f
                };
                spriteAsset.spriteGlyphTable.Add(glyph);
                spriteAsset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, glyph) { name = sources[index].SpriteTag, scale = 1f });
            }

            Material material = spriteAsset.material;
            if (material == null)
            {
                material = new Material(Shader.Find("TextMeshPro/Sprite")) { name = spriteAsset.name + " Material" };
                AssetDatabase.AddObjectToAsset(material, spriteAsset);
                spriteAsset.material = material;
            }
            material.SetTexture(ShaderUtilities.ID_MainTex, spriteSheet);
            spriteAsset.UpdateLookupTables();
            EditorUtility.SetDirty(material);
            EditorUtility.SetDirty(spriteAsset);
            AssetDatabase.SaveAssets();
            return spriteAsset;
        }

        private static string MakeSpriteTag(InputGlyphSet set, string name) => $"{set}_{name}".ToLowerInvariant();

        private static string[] One(string value) => new[] { value };
        private static string[] Two(string first, string second) => new[] { first, second };

        private readonly struct GlyphSource
        {
            public GlyphSource(string path, string guid, InputGlyphSet set, string name, string spriteTag)
            {
                Path = path;
                Guid = guid;
                Set = set;
                Name = name;
                SpriteTag = spriteTag;
            }

            public string Path { get; }
            public string Guid { get; }
            public InputGlyphSet Set { get; }
            public string Name { get; }
            public string SpriteTag { get; }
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
