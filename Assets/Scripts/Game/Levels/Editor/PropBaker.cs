using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CQC.Game.Destruction;
using CQC.Game.Destruction.Editor;
using CQC.Game.Fracture;
using CQC.Game.Physics;
using CQC.Game.Props;
using PixelLight.HeightLit2D;
using Unity.Scripting.LifecycleManagement;
using Unity.U2D.Physics;
using UnityEditor;
using UnityEngine;
using DateTime = System.DateTime;

namespace CQC.Game.Levels.Editor
{
    /// <summary>
    /// Bakes a prop prefab's art into the prefab: the sprite's height map (generated, or your own
    /// <c>&lt;art&gt;_Height.png</c>) attached as its <c>_HeightMap</c>, the destruction map, the body mass from the
    /// opaque pixels, and the collider from the sprite's physics shape (when the art changed and the prop doesn't keep
    /// a custom collider). Also makes new prop prefabs and placeholder art.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class PropBaker
    {
        public const string ArtRoot = "Assets/Art/Props";
        public const string PrefabRoot = "Assets/Prefabs/Props";
        public const string PlaceholderRoot = ArtRoot + "/_Placeholders";
        public const string DefaultMaterialPath = "Assets/Materials/Props/LevelPropLit.mat";
        public const string LitShaderName = "PixelLight2D/PixelHeightLit2D";

        /// <summary>A hand-made height map next to the art; used instead of a generated one.</summary>
        public const string CustomHeightSuffix = "_Height";
        /// <summary>The generated height map.</summary>
        public const string BakedHeightSuffix = "_HeightBaked";
        public const string DestructionMapSuffix = "_DestructionMap";

        private const string HeightMapName = "_HeightMap";
        private const string KeyVersion = "prefab1";

        // Staleness checks run on every hierarchy change, so a file is only re-hashed when its write time changes.
        private static readonly Dictionary<string, (DateTime written, string hash)> s_FileHashes = new();

        /// <summary>True while a bake is writing assets, so the art importer ignores the imports it causes.</summary>
        public static bool IsBaking { get; private set; }

        /// <summary>True when an art file name is a bake output or helper map rather than prop art.</summary>
        public static bool IsGeneratedOrHelperName(string fileNameWithoutExtension) =>
            fileNameWithoutExtension.EndsWith(CustomHeightSuffix) ||
            fileNameWithoutExtension.EndsWith(BakedHeightSuffix) ||
            fileNameWithoutExtension.EndsWith(DestructionMapSuffix);

        /// <summary>True when the prop (prefab or placed copy) shows generated placeholder art.</summary>
        public static bool IsPlaceholder(LevelProp prop) => prop != null && IsPlaceholderSprite(prop.Sprite);

        public static bool IsPlaceholderSprite(Sprite sprite) =>
            sprite != null && AssetDatabase.GetAssetPath(sprite.texture).StartsWith(PlaceholderRoot + "/");

        // ---------------------------------------------------------------- Baking

        /// <summary>The prefab's maps, mass or collider were made from different art or settings, or are missing.</summary>
        public static bool IsStale(LevelProp prefab)
        {
            if (prefab == null || prefab.Sprite == null)
                return false;
            if (prefab.TryGetComponent(out DestructionObject destruction) && destruction.DestructionMapTexture == null)
                return true;
            return prefab.EditorBakeKey != BakeKey(prefab);
        }

        /// <summary>Bakes a prop prefab asset (only when stale unless <paramref name="force"/>) and saves it.</summary>
        public static void Bake(LevelProp prefab, bool force = false)
        {
            if (prefab == null || (!force && !IsStale(prefab)))
                return;
            Edit(prefab, _ => { });
        }

        /// <summary>Points a prop prefab at <paramref name="sprite"/> and bakes it.</summary>
        public static void SetSprite(LevelProp prefab, Sprite sprite) =>
            Edit(prefab, prop => prop.GetComponent<SpriteRenderer>().sprite = sprite);

        /// <summary>Sets the generated height map's shape on a prop prefab and bakes it.</summary>
        public static void SetHeightSettings(LevelProp prefab, float roundness, float bumps) =>
            Edit(prefab, prop => prop.EditorSetHeight(roundness, bumps));

        /// <summary>Adds a <see cref="LevelProp"/> to any prefab (it needs a sprite) and bakes it.</summary>
        public static LevelProp AddLevelProp(GameObject prefab, PropCategory category)
        {
            string path = AssetDatabase.GetAssetPath(prefab);
            IsBaking = true;
            try
            {
                using var scope = new PrefabUtility.EditPrefabContentsScope(path);
                GameObject root = scope.prefabContentsRoot;
                if (!root.TryGetComponent(out LevelProp prop))
                {
                    prop = root.AddComponent<LevelProp>();
                    prop.EditorSetCategory(category);
                }

                BakeContents(prop);
            }
            finally
            {
                IsBaking = false;
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<LevelProp>();
        }

        // Opens the prefab, applies the change, bakes and saves.
        private static void Edit(LevelProp prefab, System.Action<LevelProp> change)
        {
            string path = AssetDatabase.GetAssetPath(prefab);
            IsBaking = true;
            try
            {
                using var scope = new PrefabUtility.EditPrefabContentsScope(path);
                var prop = scope.prefabContentsRoot.GetComponent<LevelProp>();
                change(prop);
                BakeContents(prop);
            }
            finally
            {
                IsBaking = false;
            }
        }

        // Bakes into an open prefab's contents.
        private static void BakeContents(LevelProp prop)
        {
            var spriteRenderer = prop.GetComponent<SpriteRenderer>();
            Sprite sprite = spriteRenderer.sprite;
            if (sprite == null)
                return;

            string artPath = AssetDatabase.GetAssetPath(sprite.texture);
            if (!HeightMapBuilder.TryReadPixels(sprite.texture, out Color32[] pixels, out int width, out int height, out string error))
            {
                Debug.LogWarning($"Prop bake: {error}", prop);
                return;
            }

            int opaque = 0;
            foreach (Color32 pixel in pixels)
            {
                if (pixel.a > 0)
                    opaque++;
            }

            Texture2D heightMap = BakeHeight(prop, artPath, pixels, width, height);
            ConfigureArt(artPath, heightMap);
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(artPath);
            spriteRenderer.sprite = sprite;

            if (prop.TryGetComponent(out PhysicsPose pose))
            {
                PhysicsBodyDefinition body = pose.definition;
                body.massOverride = PhysicsBody.MassOverride.Mass;
                PhysicsBody.MassConfiguration mass = body.massConfiguration;
                mass.mass = Mathf.Max(1f, opaque * prop.MassPerPixel * Mathf.Abs(prop.transform.localScale.x * prop.transform.localScale.y));
                body.massConfiguration = mass;
                pose.definition = body;
            }

            OutlineArea area = prop.GetComponent<OutlineArea>();
            if (area != null && !prop.CustomCollider && (prop.EditorBakedSprite != sprite || area.PathCount == 0))
                LevelProp.ApplyOutline(area, sprite);

            if (prop.TryGetComponent(out DestructionObject destruction))
            {
                Texture2D map = EdgeDepthMapBaker.Bake(sprite, destruction.EdgeFalloff, destruction.IndestructibleCore, prop);
                destruction.Configure(spriteRenderer, area, map, destruction.EdgeFalloff, destruction.IndestructibleCore);
            }

            prop.EditorSetBaked(sprite, BakeKey(prop));
        }

        private static Texture2D BakeHeight(LevelProp prop, string artPath, Color32[] pixels, int width, int height)
        {
            string custom = SiblingPath(artPath, CustomHeightSuffix);
            if (File.Exists(custom))
                return AssetDatabase.LoadAssetAtPath<Texture2D>(custom);

            var settings = new HeightMapSettings { Roundness = prop.HeightRoundness, BumpStrength = prop.HeightBumps };
            float[] heights = HeightMapBuilder.Build(pixels, width, height, settings);
            string baked = SiblingPath(artPath, BakedHeightSuffix);
            HeightMapBuilder.Save(heights, width, height, baked);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(baked);
        }

        /// <summary>What a prop's bake depends on: the art file, a custom height map, and the bake settings.</summary>
        public static string BakeKey(LevelProp prop)
        {
            Sprite sprite = prop.Sprite;
            if (sprite == null)
                return null;

            string artPath = AssetDatabase.GetAssetPath(sprite.texture);
            string custom = SiblingPath(artPath, CustomHeightSuffix);
            return string.Join("|",
                KeyVersion,
                AssetDatabase.AssetPathToGUID(artPath),
                FileHash(artPath),
                File.Exists(custom) ? FileHash(custom) : "-",
                prop.TryGetComponent(out DestructionObject destruction) ? EdgeDepthMapBaker.SettingsKey(destruction) : "-",
                string.Format(CultureInfo.InvariantCulture, "h:{0:R};{1:R};m:{2:R};c:{3}",
                    prop.HeightRoundness, prop.HeightBumps, prop.MassPerPixel, prop.CustomCollider));
        }

        // ---------------------------------------------------------------- New props

        /// <summary>
        /// Makes a prop prefab at <c>Assets/Prefabs/Props/&lt;Category&gt;/&lt;name&gt;.prefab</c> showing
        /// <paramref name="sprite"/>, with the category's starting components (body, collider, destruction), and bakes it.
        /// </summary>
        public static LevelProp CreatePrefab(string name, PropCategory category, Sprite sprite)
        {
            string folder = $"{PrefabRoot}/{category}";
            Directory.CreateDirectory(folder);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{name}.prefab");

            var root = new GameObject(name);
            try
            {
                var spriteRenderer = root.AddComponent<SpriteRenderer>();
                spriteRenderer.sprite = sprite;
                Material material = DefaultMaterial();
                if (material != null)
                    spriteRenderer.sharedMaterial = material;

                var prop = root.AddComponent<LevelProp>();
                prop.EditorSetCategory(category);
                PropCategoryDefaults.Apply(prop, category);
                AddComponents(root, PropCategoryDefaults.Behaviour(category), PropCategoryDefaults.IndestructibleCore(category));
                PropCategoryDefaults.ApplyComponents(root, category);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<LevelProp>();
            Bake(saved, true);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<LevelProp>();
        }

        /// <summary>
        /// Makes another look of a prop: a Prefab Variant of <paramref name="basePrefab"/> named <paramref name="name"/>
        /// showing <paramref name="sprite"/>, so components and scripts on the base reach it. Bakes it.
        /// </summary>
        public static LevelProp CreateLook(LevelProp basePrefab, Sprite sprite, string name)
        {
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(basePrefab)).Replace('\\', '/');
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{name}.prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab.gameObject);
            try
            {
                instance.name = name;
                instance.GetComponent<SpriteRenderer>().sprite = sprite;
                PrefabUtility.SaveAsPrefabAsset(instance, path);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<LevelProp>();
            Bake(saved, true);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<LevelProp>();
        }

        // The starting components for a new prop: body and collider when solid, then destruction and fracture.
        private static void AddComponents(GameObject root, PropBehaviour behaviour, float indestructibleCore)
        {
            if (!behaviour.IsSolid)
                return;

            var pose = root.AddComponent<PhysicsPose>();
            PhysicsBodyDefinition body = pose.definition;
            bool dynamic = behaviour.body == PropBody.Dynamic;
            body.type = dynamic ? PhysicsBody.BodyType.Dynamic : PhysicsBody.BodyType.Static;
            body.gravityScale = 0f;
            body.linearDamping = 1.5f;
            body.angularDamping = 1.5f;
            body.transformWriteMode = dynamic ? PhysicsBody.TransformWriteMode.Interpolate : PhysicsBody.TransformWriteMode.Current;
            pose.definition = body;

            var area = root.AddComponent<OutlineArea>();
            area.definition = PhysicsDefaults2D.ShapeDefinition;

            if (behaviour.HasPixelDestruction)
                root.AddComponent<DestructionObject>().Configure(root.GetComponent<SpriteRenderer>(), area, null, 0.3f, indestructibleCore);
            if (behaviour.HasFracture)
                root.AddComponent<BreakableObject>();
            if (behaviour.HasFracture && !behaviour.HasPixelDestruction)
                root.AddComponent<ImpactReceiver>();
        }

        /// <summary>
        /// Draws placeholder art for <paramref name="name"/> into <c>Assets/Art/Props/_Placeholders</c> and returns its
        /// sprite. The file is deleted once real art replaces it everywhere.
        /// </summary>
        public static Sprite DrawPlaceholder(string name, PlaceholderSpec spec)
        {
            string path = $"{PlaceholderRoot}/{name}.png";
            Directory.CreateDirectory(PlaceholderRoot);
            Color32[] pixels = PlaceholderArt.Draw(spec, out int width, out int height);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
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
            ConfigureArt(path, null);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Deletes an art file and the maps baked next to it.</summary>
        public static void DeleteArt(Sprite sprite)
        {
            string artPath = AssetDatabase.GetAssetPath(sprite.texture);
            AssetDatabase.DeleteAsset(SiblingPath(artPath, BakedHeightSuffix));
            AssetDatabase.DeleteAsset(SiblingPath(artPath, DestructionMapSuffix));
            AssetDatabase.DeleteAsset(artPath);
        }

        // ---------------------------------------------------------------- Import settings

        /// <summary>
        /// Attaches <paramref name="heightMap"/> as the sprite's _HeightMap. Art in the prop art folders also gets the
        /// shared pixel-art sprite settings; art elsewhere keeps its own.
        /// </summary>
        public static void ConfigureArt(string path, Texture2D heightMap)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                return;

            if (path.StartsWith(ArtRoot + "/"))
                ApplyArtSettings(importer);
            importer.secondarySpriteTextures = heightMap != null
                ? new[] { new SecondarySpriteTexture { name = HeightMapName, texture = heightMap } }
                : System.Array.Empty<SecondarySpriteTexture>();
            importer.SaveAndReimport();
        }

        /// <summary>Applies the shared sprite settings without saving; the art importer calls this before import.</summary>
        public static void ApplyArtSettings(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PropUnits.PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsOutline = true;
            importer.SetTextureSettings(settings);

            // Always RGBA32: fully opaque art would otherwise import as RGB24, which pixel destruction can't read or
            // recreate at runtime (it works in Color32).
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            // Set on the Default platform so every platform without its own override inherits it.
            TextureImporterPlatformSettings platform = importer.GetDefaultPlatformTextureSettings();
            platform.format = TextureImporterFormat.RGBA32;
            importer.SetPlatformTextureSettings(platform);
        }

        /// <summary>The shared lit material for props, created on first use.</summary>
        public static Material DefaultMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
            if (material != null)
                return material;

            Shader shader = Shader.Find(LitShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"Prop bake: shader '{LitShaderName}' not found; props keep the sprite default material.");
                return null;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(DefaultMaterialPath));
            material = new Material(shader) { name = "LevelPropLit" };
            AssetDatabase.CreateAsset(material, DefaultMaterialPath);
            return material;
        }

        public static string SiblingPath(string artPath, string suffix) =>
            $"{Path.GetDirectoryName(artPath)}/{Path.GetFileNameWithoutExtension(artPath)}{suffix}.png".Replace('\\', '/');

        private static string FileHash(string path)
        {
            if (!File.Exists(path))
                return "missing";
            DateTime written = File.GetLastWriteTimeUtc(path);
            if (s_FileHashes.TryGetValue(path, out var cached) && cached.written == written)
                return cached.hash;
            string hash = Hash128.Compute(File.ReadAllBytes(path)).ToString();
            s_FileHashes[path] = (written, hash);
            return hash;
        }
    }
}
