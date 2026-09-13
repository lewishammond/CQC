using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CQC.Game.Destruction;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CQC.Game.Fracture.Tests
{
    public sealed class FracturePlayModeTests
    {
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

        [UnityTest]
        public IEnumerator Break_ThinNeckWinsAndCreatesObservableIndependentPieces()
        {
            CreateCamera();
            const int width = 32;
            const int height = 16;
            Color32[] sourcePixels = CreateThinNeckPixels(width, height);
            Sprite sourceSprite = CreateSprite(sourcePixels, width, height, 16f);
            var source = Track(new GameObject("Observable Thin-Neck Fracture"));
            SpriteRenderer renderer = source.AddComponent<SpriteRenderer>();
            renderer.sprite = sourceSprite;
            source.AddComponent<PolygonCollider2D>();
            var breakable = source.AddComponent<BreakableObject>();
            breakable.PieceCount = 3;
            breakable.CrackJaggedness = 1f;
            breakable.FragmentBehaviours = FragmentBehaviours.None;
            breakable.DestroyOriginalObject = false;
            breakable.CreateRigidbodies = true;
            breakable.SeparationImpulse = 0.2f;
            breakable.BreakEffectPositionSpacing = 0.2f;

            FractureBreakResult result = null;
            breakable.Broken += (_, value) => result = value;

            Assert.That(breakable.TryBreak(), Is.True);
            Assert.That(result, Is.Not.Null);
            // Fragments is exposed as an IReadOnlyList but is backed by an array. Assert on
            // the interface member so this stays valid regardless of the concrete collection.
            Assert.That(result.Fragments.Count, Is.EqualTo(3));
            Assert.That(result.BreakEffectPositions, Is.Not.Empty);

            for (int i = 0; i < result.Fragments.Count; i++)
            {
                GameObject fragment = result.Fragments[i];
                m_Objects.Add(fragment);
                Assert.That(fragment.transform.position, Is.EqualTo(source.transform.position));
                Assert.That(fragment.GetComponent<Rigidbody2D>(), Is.Not.Null);
                PolygonCollider2D collider = fragment.GetComponent<PolygonCollider2D>();
                Assert.That(collider, Is.Not.Null);
                Assert.That(collider.pathCount, Is.GreaterThan(0));
            }

            AssertFragmentsReconstructExactly(
                sourcePixels,
                result.Fragments,
                width,
                height);
            AssertThinNeckSeparatesLobes(result.Fragments, width, height);
            AssertEffectSpacing(result.BreakEffectPositions, 0.2f);

            // Keep the generated pieces visible while physics separates them.
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return new WaitForSeconds(0.2f);
        }

        [UnityTest]
        [Explicit("Unity 6000.6 PlayMode test execution currently hangs in this project; run manually after the runner issue is resolved.")]
        public IEnumerator PixelDestruction_OptInSeverDetectionInvokesCallback()
        {
            CreateCamera();
            DestructionObjectSettings settings =
                Track(ScriptableObject.CreateInstance<DestructionObjectSettings>());
            SetPrivateField(settings, "destructionRadius", 0.7f);
            SetPrivateField(settings, "destructionPixelSize", 0.04f);
            SetPrivateField(settings, "collisionSearchRadius", 0.2f);
            SetPrivateField(settings, "browningStrength", 0f);

            var globalObject = Track(new GameObject("Test Destruction Settings"));
            DestructionObjectGlobalSettings global =
                globalObject.AddComponent<DestructionObjectGlobalSettings>();
            SetPrivateField(global, "settings", settings);

            const int width = 32;
            const int height = 16;
            Color32[] pixels = CreateSolidPixels(width, height);
            Sprite sprite = CreateSprite(pixels, width, height, 16f);
            var target = Track(new GameObject("Observable Pixel Sever"));
            SpriteRenderer renderer = target.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            target.AddComponent<BoxCollider2D>();
            DestructionObject destruction = target.AddComponent<DestructionObject>();
            destruction.DetectSevering = true;

            int callbackCount = 0;
            destruction.Severed += _ => callbackCount++;
            MethodInfo schedule = typeof(DestructionObject).GetMethod(
                "ScheduleDestruction",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(schedule, Is.Not.Null);
            schedule.Invoke(destruction, new object[] { Vector2.zero, Vector2.up });

            for (int frame = 0; frame < 8 && callbackCount == 0; frame++)
                yield return new WaitForFixedUpdate();

            Assert.That(callbackCount, Is.EqualTo(1));
            Assert.That(destruction.OnSevered, Is.Not.Null);
            yield return new WaitForSeconds(0.2f);
        }

        private void CreateCamera()
        {
            var cameraObject = Track(new GameObject("Fracture Test Camera"));
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 2f;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.03f, 0.04f, 0.07f);
        }

        private Sprite CreateSprite(
            Color32[] pixels,
            int width,
            int height,
            float pixelsPerUnit)
        {
            var texture = Track(new Texture2D(
                width,
                height,
                TextureFormat.RGBA32,
                false));
            texture.filterMode = FilterMode.Point;
            texture.SetPixels32(pixels);
            texture.Apply();
            var sprite = Track(Sprite.Create(
                texture,
                new Rect(0f, 0f, width, height),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect));
            return sprite;
        }

        private static Color32[] CreateThinNeckPixels(int width, int height)
        {
            var pixels = new Color32[width * height];
            for (int y = 2; y < height - 2; y++)
            {
                for (int x = 1; x < width - 1; x++)
                {
                    bool neck = x >= width / 2 - 2 && x <= width / 2 + 1;
                    if (!neck || (y >= height / 2 - 1 && y <= height / 2))
                    {
                        pixels[y * width + x] = new Color32(
                            (byte)(80 + x * 5),
                            (byte)(110 + y * 7),
                            255,
                            255);
                    }
                }
            }

            return pixels;
        }

        private static Color32[] CreateSolidPixels(int width, int height)
        {
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(240, 170, 60, 255);

            return pixels;
        }

        private static void AssertFragmentsReconstructExactly(
            Color32[] source,
            IReadOnlyList<GameObject> fragments,
            int width,
            int height)
        {
            var reconstructed = new Color32[source.Length];
            var ownership = new int[source.Length];
            for (int fragmentIndex = 0;
                 fragmentIndex < fragments.Count;
                 fragmentIndex++)
            {
                Color32[] fragmentPixels = fragments[fragmentIndex]
                    .GetComponent<SpriteRenderer>()
                    .sprite.texture.GetPixels32();
                Assert.That(fragmentPixels, Has.Length.EqualTo(width * height));
                for (int i = 0; i < fragmentPixels.Length; i++)
                {
                    if (fragmentPixels[i].a == 0)
                        continue;

                    ownership[i]++;
                    reconstructed[i] = fragmentPixels[i];
                }
            }

            for (int i = 0; i < source.Length; i++)
            {
                Assert.That(
                    ownership[i],
                    Is.EqualTo(source[i].a > 0 ? 1 : 0),
                    $"Unexpected fragment ownership at pixel {i}.");
                Assert.That(reconstructed[i], Is.EqualTo(source[i]));
            }
        }

        private static void AssertThinNeckSeparatesLobes(
            IReadOnlyList<GameObject> fragments,
            int width,
            int height)
        {
            int leftOwner = FindOwner(fragments, 3, height / 2, width);
            int rightOwner = FindOwner(fragments, width - 4, height / 2, width);
            Assert.That(leftOwner, Is.GreaterThanOrEqualTo(0));
            Assert.That(rightOwner, Is.GreaterThanOrEqualTo(0));
            Assert.That(rightOwner, Is.Not.EqualTo(leftOwner));
        }

        private static int FindOwner(
            IReadOnlyList<GameObject> fragments,
            int x,
            int y,
            int width)
        {
            int index = y * width + x;
            for (int i = 0; i < fragments.Count; i++)
            {
                Color32[] pixels = fragments[i]
                    .GetComponent<SpriteRenderer>()
                    .sprite.texture.GetPixels32();
                if (pixels[index].a > 0)
                    return i;
            }

            return -1;
        }

        private static void AssertEffectSpacing(
            IReadOnlyList<Vector3> positions,
            float minimumSpacing)
        {
            for (int i = 0; i < positions.Count; i++)
            {
                for (int j = i + 1; j < positions.Count; j++)
                {
                    Assert.That(
                        Vector3.Distance(positions[i], positions[j]),
                        Is.GreaterThanOrEqualTo(minimumSpacing - 0.001f));
                }
            }
        }

        private static void SetPrivateField(
            object target,
            string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(target, value);
        }

        private T Track<T>(T value) where T : Object
        {
            m_Objects.Add(value);
            return value;
        }
    }
}
