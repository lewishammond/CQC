using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CQC.Game.Destruction;
using NUnit.Framework;
using Unity.Collections;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.TestTools;

namespace CQC.Game.Fracture.Tests
{
    /// <summary>
    /// Pixel destruction and fracture keep PixelLight2D height maps aligned with the sprites they rebuild.
    /// </summary>
    public sealed class HeightLitDestructionPlayModeTests
    {
        private const string HeightLitShader = "PixelLight2D/PixelHeightLit2D";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const byte SourceHeight = 200;
        private static readonly Color32 SourceColor = new(240, 170, 60, 255);

        private readonly List<Object> m_Objects = new();

        [TearDown]
        public void TearDown()
        {
            for (int i = m_Objects.Count - 1; i >= 0; i--)
            {
                if (m_Objects[i] != null)
                    Object.DestroyImmediate(m_Objects[i]);
            }

            m_Objects.Clear();
        }

        private T Track<T>(T value) where T : Object
        {
            m_Objects.Add(value);
            return value;
        }

        // ---------- Fracture ----------

        [UnityTest]
        public IEnumerator Break_SpriteHeightMap_IsCroppedIntoEveryFragment()
        {
            const int size = 24;
            Texture2D height = CreateHeightTexture(size, size, SourceHeight);
            Sprite sprite = CreateSprite(CreateSolidTexture(size, size), height);

            FractureBreakResult result = null;
            yield return PrepareAndBreak(CreateBreakable(sprite, null), value => result = value);

            AssertFragmentHeightsFollowAlbedo(result, size * size, 0.25f);
        }

        [UnityTest]
        public IEnumerator Break_MaterialHeightMap_IsCroppedIntoEveryFragment()
        {
            const int size = 24;
            Texture2D height = CreateHeightTexture(size, size, SourceHeight);
            Sprite sprite = CreateSprite(CreateSolidTexture(size, size), null);

            FractureBreakResult result = null;
            yield return PrepareAndBreak(CreateBreakable(sprite, CreateHeightLitMaterial(height)), value => result = value);

            AssertFragmentHeightsFollowAlbedo(result, size * size, 0.25f);
        }

        [UnityTest]
        public IEnumerator Break_SpriteWithoutHeightMap_MakesFragmentsWithoutOne()
        {
            const int size = 24;
            Sprite sprite = CreateSprite(CreateSolidTexture(size, size), null);

            FractureBreakResult result = null;
            yield return PrepareAndBreak(CreateBreakable(sprite, null), value => result = value);

            Assert.That(result, Is.Not.Null);
            foreach (GameObject fragment in result.Fragments)
            {
                m_Objects.Add(fragment);
                Assert.That(fragment.GetComponent<SpriteRenderer>().sprite.GetSecondaryTextureCount(), Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator Break_FragmentHeightMapsAreReleasedWithTheirFragments()
        {
            const int size = 24;
            Sprite sprite = CreateSprite(CreateSolidTexture(size, size), CreateHeightTexture(size, size, SourceHeight));
            BreakableObject breakable = CreateBreakable(sprite, null);
            breakable.FragmentBehaviours = FragmentBehaviours.Despawn;
            breakable.FragmentLifetime = 0.05f;

            FractureBreakResult result = null;
            yield return PrepareAndBreak(breakable, value => result = value);
            var heightTextures = new List<Texture2D>();
            foreach (GameObject fragment in result.Fragments)
                heightTextures.Add(FindHeightMap(fragment.GetComponent<SpriteRenderer>().sprite));
            Assert.That(heightTextures.Exists(texture => texture == null), Is.False);

            float timeout = Time.time + 5f;
            while (Time.time < timeout && heightTextures.Exists(texture => texture != null))
                yield return null;

            // Unity's == null, not NUnit's Is.Null: destroyed textures are still managed objects.
            Assert.That(heightTextures.Exists(texture => texture != null), Is.False, "Fragment height maps leaked after despawn.");
        }

        private BreakableObject CreateBreakable(Sprite sprite, Material material)
        {
            var camera = Track(new GameObject("Height Fracture Camera")).AddComponent<Camera>();
            camera.orthographic = true;
            camera.transform.position = new Vector3(0f, 0f, -10f);

            GameObject source = Track(new GameObject("Height-Lit Breakable"));
            SpriteRenderer renderer = source.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            if (material != null)
                renderer.sharedMaterial = material;
            PhysicsPose pose = source.AddComponent<PhysicsPose>();
            PhysicsBodyDefinition definition = pose.definition;
            definition.type = PhysicsBody.BodyType.Dynamic;
            definition.gravityScale = 0f;
            pose.definition = definition;
            pose.ApplyDefinition();
            source.AddComponent<PhysicsAreaPolygon>();

            BreakableObject breakable = source.AddComponent<BreakableObject>();
            breakable.PieceCount = 4;
            breakable.DestroyOriginalObject = false;
            breakable.ExposedEdgeDarkening = 0.25f;
            breakable.ExposedEdgeWidthPixels = 1;
            breakable.FragmentBehaviours = FragmentBehaviours.Despawn;
            breakable.FragmentLifetime = 10f;
            return breakable;
        }

        private IEnumerator PrepareAndBreak(BreakableObject breakable, System.Action<FractureBreakResult> onBroken)
        {
            breakable.Broken += (_, value) => onBroken(value);
            Awaitable preparation = breakable.LoadBeforePlayAsync();
            var awaiter = preparation.GetAwaiter();
            while (!awaiter.IsCompleted)
                yield return null;
            awaiter.GetResult();
            Assert.That(breakable.IsLoaded, Is.True);

            GameObject manager = GameObject.Find("Runtime Fracture Manager");
            if (manager != null)
                m_Objects.Add(manager);
            Assert.That(breakable.TryBreak(), Is.True);
        }

        private void AssertFragmentHeightsFollowAlbedo(FractureBreakResult result, int sourceOpaquePixels, float darkening)
        {
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Fragments.Count, Is.GreaterThan(1));
            byte darkenedRed = (byte)Mathf.RoundToInt(SourceColor.r * (1f - darkening));
            byte sunkHeight = (byte)Mathf.RoundToInt(SourceHeight * (1f - darkening));
            int opaque = 0;
            int sunk = 0;

            foreach (GameObject fragment in result.Fragments)
            {
                m_Objects.Add(fragment);
                Sprite sprite = fragment.GetComponent<SpriteRenderer>().sprite;
                Texture2D height = FindHeightMap(sprite);
                Assert.That(height, Is.Not.Null, $"{fragment.name} has no _HeightMap.");
                Assert.That(sprite.GetSecondaryTextureCount(), Is.EqualTo(1));
                Assert.That(height.width, Is.EqualTo(sprite.texture.width));
                Assert.That(height.height, Is.EqualTo(sprite.texture.height));
                Assert.That(height.isDataSRGB, Is.False);

                Color32[] albedo = Read(sprite.texture, false);
                Color32[] heights = Read(height, true);
                for (int i = 0; i < albedo.Length; i++)
                {
                    if (albedo[i].a == 0)
                    {
                        Assert.That(heights[i].r, Is.Zero, $"{fragment.name} pixel {i} is empty but has height.");
                        continue;
                    }

                    opaque++;
                    bool cutEdge = Mathf.Abs(albedo[i].r - darkenedRed) <= 1;
                    Assert.That(cutEdge || Mathf.Abs(albedo[i].r - SourceColor.r) <= 1, Is.True, $"Unexpected albedo {albedo[i]}");
                    Assert.That(heights[i].r, Is.EqualTo(cutEdge ? sunkHeight : SourceHeight), $"{fragment.name} pixel {i}");
                    if (cutEdge)
                        sunk++;
                }
            }

            Assert.That(opaque, Is.EqualTo(sourceOpaquePixels));
            Assert.That(sunk, Is.GreaterThan(0), "No cut edge sank.");
        }

        // ---------- Pixel destruction ----------

        [Test]
        public void Destruction_HoleClearsAndCratersTheRuntimeHeightMap()
        {
            const int size = 32;
            DestructionObject destruction = CreateDestructionObject(
                CreateSprite(CreateSolidTexture(size, size), CreateHeightTexture(size, size, SourceHeight)),
                null);
            SpriteRenderer renderer = destruction.GetComponent<SpriteRenderer>();

            ScheduleAndCompleteHole(destruction, Vector2.zero);
            ReplaceSprite(destruction);

            Texture2D height = FindHeightMap(renderer.sprite);
            Assert.That(height, Is.Not.Null);
            Color32[] albedo = Read(renderer.sprite.texture, false);
            Color32[] heights = Read(height, true);
            int destroyed = 0;
            int sunk = 0;
            for (int i = 0; i < albedo.Length; i++)
            {
                if (albedo[i].a == 0)
                {
                    destroyed++;
                    Assert.That(heights[i].r, Is.Zero, $"Destroyed pixel {i} kept its height.");
                }
                else
                {
                    Assert.That(heights[i].r, Is.LessThanOrEqualTo(SourceHeight));
                    if (heights[i].r < SourceHeight)
                        sunk++;
                }
            }

            Assert.That(destroyed, Is.GreaterThan(0));
            Assert.That(sunk, Is.GreaterThan(0), "The crater rim did not sink.");
            DisposeJobs(destruction);
        }

        [Test]
        public void Destruction_MaterialHeightMapIsCarriedOntoTheRuntimeSprite()
        {
            const int size = 32;
            Texture2D materialHeight = CreateHeightTexture(size, size, SourceHeight);
            DestructionObject destruction = CreateDestructionObject(
                CreateSprite(CreateSolidTexture(size, size), null),
                CreateHeightLitMaterial(materialHeight));
            SpriteRenderer renderer = destruction.GetComponent<SpriteRenderer>();

            ScheduleAndCompleteHole(destruction, Vector2.zero);
            ReplaceSprite(destruction);

            Texture2D height = FindHeightMap(renderer.sprite);
            Assert.That(height, Is.Not.Null);
            Assert.That(height, Is.Not.SameAs(materialHeight));
            Assert.That(renderer.sharedMaterial.GetTexture(HeightMapSource.HeightMapName), Is.SameAs(materialHeight),
                "The shared material must not be modified.");
            DisposeJobs(destruction);
        }

        [Test]
        public void Destruction_LaterBatchesReuseTheRuntimeTextures()
        {
            const int size = 32;
            DestructionObject destruction = CreateDestructionObject(
                CreateSprite(CreateSolidTexture(size, size), CreateHeightTexture(size, size, SourceHeight)),
                null);
            SpriteRenderer renderer = destruction.GetComponent<SpriteRenderer>();

            ScheduleAndCompleteHole(destruction, new Vector2(-0.5f, 0f));
            ReplaceSprite(destruction);
            DisposeJobs(destruction);
            Sprite firstSprite = renderer.sprite;
            Texture2D firstAlbedo = firstSprite.texture;
            Texture2D firstHeight = FindHeightMap(firstSprite);
            int firstDestroyed = CountTransparent(Read(firstAlbedo, false));

            ScheduleAndCompleteHole(destruction, new Vector2(0.5f, 0f));
            ReplaceSprite(destruction);

            Assert.That(renderer.sprite, Is.SameAs(firstSprite));
            Assert.That(renderer.sprite.texture, Is.SameAs(firstAlbedo));
            Assert.That(FindHeightMap(renderer.sprite), Is.SameAs(firstHeight));
            Color32[] albedo = Read(firstAlbedo, false);
            Color32[] heights = Read(firstHeight, true);
            Assert.That(CountTransparent(albedo), Is.GreaterThan(firstDestroyed), "The second hole was not uploaded.");
            for (int i = 0; i < albedo.Length; i++)
            {
                if (albedo[i].a == 0)
                    Assert.That(heights[i].r, Is.Zero, $"Destroyed pixel {i} kept its height after the second hole.");
            }

            DisposeJobs(destruction);
        }

        [Test]
        public void Destruction_SpriteWithoutHeightMapStaysWithoutOne()
        {
            const int size = 32;
            DestructionObject destruction = CreateDestructionObject(
                CreateSprite(CreateSolidTexture(size, size), null),
                null);
            SpriteRenderer renderer = destruction.GetComponent<SpriteRenderer>();
            Sprite original = renderer.sprite;

            ScheduleAndCompleteHole(destruction, Vector2.zero);
            ReplaceSprite(destruction);

            Assert.That(renderer.sprite, Is.Not.SameAs(original));
            Assert.That(renderer.sprite.GetSecondaryTextureCount(), Is.Zero);
            Assert.That(CountTransparent(Read(renderer.sprite.texture, false)), Is.GreaterThan(0));
            DisposeJobs(destruction);
        }

        [UnityTest]
        public IEnumerator Destruction_RuntimeHeightMapIsDestroyedWithTheObject()
        {
            const int size = 32;
            DestructionObject destruction = CreateDestructionObject(
                CreateSprite(CreateSolidTexture(size, size), CreateHeightTexture(size, size, SourceHeight)),
                null);
            SpriteRenderer renderer = destruction.GetComponent<SpriteRenderer>();
            ScheduleAndCompleteHole(destruction, Vector2.zero);
            ReplaceSprite(destruction);
            DisposeJobs(destruction);
            Texture2D height = FindHeightMap(renderer.sprite);
            Assert.That(height, Is.Not.Null);

            Object.Destroy(destruction.gameObject);
            yield return null;
            yield return null;

            Assert.That(height == null, Is.True, "The runtime height map leaked.");
        }

        private DestructionObject CreateDestructionObject(Sprite sprite, Material material)
        {
            if (Object.FindAnyObjectByType<DestructionObjectGlobalSettings>() == null)
            {
                var settingsObject = Track(new GameObject("Destruction Settings"));
                settingsObject.SetActive(false);
                DestructionObjectGlobalSettings global = settingsObject.AddComponent<DestructionObjectGlobalSettings>();
                typeof(DestructionObjectGlobalSettings)
                    .GetField("settings", Private)
                    .SetValue(global, Track(ScriptableObject.CreateInstance<DestructionObjectSettings>()));
                settingsObject.SetActive(true);
            }

            GameObject gameObject = Track(new GameObject("Height-Lit Destruction"));
            gameObject.SetActive(false);
            SpriteRenderer renderer = gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            if (material != null)
                renderer.sharedMaterial = material;
            DestructionObject destruction = gameObject.AddComponent<DestructionObject>();
            gameObject.SetActive(true);
            return destruction;
        }

        private static void ScheduleAndCompleteHole(DestructionObject destruction, Vector2 worldPoint)
        {
            Invoke(destruction, "ScheduleDestruction", worldPoint, Vector2.right, Vector2.zero, 1f, false);
            Assert.That((bool)Invoke(destruction, "CompleteScheduledDestruction"), Is.True, "No destruction was scheduled.");
        }

        private static void ReplaceSprite(DestructionObject destruction)
        {
            object pixels = typeof(DestructionObject).GetField("workingPixels", Private).GetValue(destruction);
            Invoke(destruction, "ReplaceSprite", destruction.GetComponent<SpriteRenderer>().sprite, pixels);
        }

        private static void DisposeJobs(DestructionObject destruction)
        {
            Invoke(destruction, "DisposeDestructionJobs");
        }

        private static object Invoke(DestructionObject destruction, string method, params object[] arguments)
        {
            MethodInfo info = typeof(DestructionObject).GetMethod(method, Private);
            Assert.That(info, Is.Not.Null, $"DestructionObject.{method} was not found.");
            return info.Invoke(destruction, arguments);
        }

        private static int CountTransparent(Color32[] pixels)
        {
            int count = 0;
            foreach (Color32 pixel in pixels)
            {
                if (pixel.a == 0)
                    count++;
            }

            return count;
        }

        // ---------- Shared helpers ----------

        private Texture2D CreateSolidTexture(int width, int height)
        {
            var texture = Track(new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point });
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = SourceColor;
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private Texture2D CreateHeightTexture(int width, int height, byte value)
        {
            var texture = Track(new Texture2D(width, height, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point });
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(value, value, value, 255);
            texture.SetPixels32(pixels);
            // Imported height maps are not Read/Write enabled, so exercise the GPU read path.
            texture.Apply(false, true);
            return texture;
        }

        private Sprite CreateSprite(Texture2D albedo, Texture2D height)
        {
            SecondarySpriteTexture[] secondaries = height != null
                ? new[] { new SecondarySpriteTexture { name = HeightMapSource.HeightMapName, texture = height } }
                : null;
            return Track(Sprite.Create(
                albedo,
                new Rect(0f, 0f, albedo.width, albedo.height),
                new Vector2(0.5f, 0.5f),
                16f,
                0,
                SpriteMeshType.FullRect,
                Vector4.zero,
                false,
                secondaries));
        }

        private Material CreateHeightLitMaterial(Texture2D height)
        {
            Shader shader = Shader.Find(HeightLitShader);
            Assert.That(shader, Is.Not.Null, $"{HeightLitShader} shader is missing.");
            var material = Track(new Material(shader));
            material.SetTexture(HeightMapSource.HeightMapName, height);
            return material;
        }

        private static Texture2D FindHeightMap(Sprite sprite)
        {
            var secondaries = new SecondarySpriteTexture[sprite.GetSecondaryTextureCount()];
            sprite.GetSecondaryTextures(secondaries);
            foreach (SecondarySpriteTexture secondary in secondaries)
            {
                if (secondary.name == HeightMapSource.HeightMapName)
                    return secondary.texture;
            }

            return null;
        }

        private static Color32[] Read(Texture2D texture, bool linear)
        {
            using var pixels = new NativeArray<Color32>(texture.width * texture.height, Allocator.Temp);
            Assert.That(TexturePixelReader.CopyTo(texture, pixels, linear), Is.True, $"Could not read {texture.name}.");
            return pixels.ToArray();
        }
    }
}
