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
    public sealed class FracturePlayModeTests
    {
        private readonly List<Object> m_Objects = new();

        private static PhysicsPose AddDynamicPose(GameObject gameObject, float mass)
        {
            PhysicsPose pose = gameObject.AddComponent<PhysicsPose>();
            PhysicsBodyDefinition definition = pose.definition;
            definition.type = PhysicsBody.BodyType.Dynamic;
            definition.gravityScale = 0f;
            definition.massOverride = PhysicsBody.MassOverride.Mass;
            PhysicsBody.MassConfiguration massConfiguration = definition.massConfiguration;
            massConfiguration.mass = mass;
            definition.massConfiguration = massConfiguration;
            pose.definition = definition;
            pose.ApplyDefinition();
            return pose;
        }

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
            PhysicsPose sourceBody = AddDynamicPose(source, 9f);
            source.AddComponent<PhysicsAreaSprite>();
            var breakable = source.AddComponent<BreakableObject>();
            breakable.PieceCount = 3;
            breakable.CrackJaggedness = 1f;
            breakable.FragmentBehaviours = FragmentBehaviours.Despawn;
            breakable.FragmentLifetime = 3.15f;
            breakable.DestroyOriginalObject = false;
            breakable.CreateRigidbodies = true;
            breakable.SeparationImpulse = 0.2f;
            breakable.ScatterAngleDegrees = 70f;
            breakable.ScatterImpulseVariation = 0.35f;
            breakable.ExposedEdgeDarkening = 0.25f;
            breakable.ExposedEdgeWidthPixels = 1;
            breakable.BreakEffectPositionSpacing = 0.2f;

            FractureBreakResult result = null;
            breakable.Broken += (_, value) => result = value;

            Awaitable preparation = breakable.LoadBeforePlayAsync();
            var preparationAwaiter = preparation.GetAwaiter();
            while (!preparationAwaiter.IsCompleted)
                yield return null;
            preparationAwaiter.GetResult();
            Assert.That(breakable.IsLoaded, Is.True);
            GameObject fragmentManager =
                GameObject.Find("Runtime Fracture Manager");
            Assert.That(fragmentManager, Is.Not.Null);
            m_Objects.Add(fragmentManager);
            Transform preparedRoot = fragmentManager.transform.Find(
                "Prepared Fragments");
            Assert.That(preparedRoot, Is.Not.Null);
            Assert.That(preparedRoot.childCount, Is.EqualTo(1));
            Transform preparedGroup = preparedRoot.GetChild(0);
            Assert.That(preparedGroup.gameObject.activeSelf, Is.False);
            Assert.That(breakable.TryBreak(), Is.True);
            Assert.That(result, Is.Not.Null);
            Assert.That(preparedGroup.gameObject.activeSelf, Is.True);
            // Fragments is exposed as an IReadOnlyList but is backed by an array. Assert on
            // the interface member so this stays valid regardless of the concrete collection.
            Assert.That(result.Fragments.Count, Is.EqualTo(3));
            Assert.That(result.BreakEffectPositions, Is.Not.Empty);

            for (int i = 0; i < result.Fragments.Count; i++)
            {
                GameObject fragment = result.Fragments[i];
                m_Objects.Add(fragment);
                Assert.That(fragment.transform.parent, Is.EqualTo(preparedGroup));
                Assert.That(
                    fragment.GetComponent("RuntimeFractureFragment"),
                    Is.Null);
                Assert.That(fragment.GetComponent<PhysicsPose>(), Is.Not.Null);
                Assert.That(
                    fragment.GetComponent<PhysicsPose>().body.linearVelocity.sqrMagnitude,
                    Is.GreaterThan(0f));
                Sprite fragmentSprite =
                    fragment.GetComponent<SpriteRenderer>().sprite;
                Assert.That(fragmentSprite.texture.isReadable, Is.False);
                Assert.That(fragmentSprite.texture.width, Is.LessThanOrEqualTo(width));
                Assert.That(fragmentSprite.texture.height, Is.LessThanOrEqualTo(height));
                OutlineArea collider = fragment.GetComponent<OutlineArea>();
                Assert.That(collider, Is.Not.Null);
                Assert.That(collider.PathCount, Is.GreaterThan(0));
                Assert.That(collider.enabled, Is.True);
            }

            AssertFragmentsReconstructCoverageAndTintCutEdges(
                sourcePixels,
                source,
                sourceSprite,
                result.Fragments,
                width,
                height);
            AssertThinNeckSeparatesLobes(
                source,
                sourceSprite,
                result.Fragments,
                width,
                height);
            AssertFragmentMassesMatchPixelArea(
                sourcePixels,
                result.Fragments,
                sourceBody.body.mass);
            AssertFragmentsScatterBeyondRadialPath(
                source,
                result.Fragments,
                30f);
            AssertEffectSpacing(result.BreakEffectPositions, 0.2f);

            // Keep the generated pieces visible while physics separates them.
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return new WaitForSeconds(0.2f);

            for (int i = 0; i < result.Fragments.Count; i++)
            {
                GameObject fragment = result.Fragments[i];
                Assert.That(fragment.GetComponent<PhysicsArea>().enabled, Is.False);
                Assert.That(
                    fragment.GetComponent<SpriteRenderer>().color.a,
                    Is.LessThan(1f).And.GreaterThan(0f));
            }
        }

        [UnityTest]
        public IEnumerator MultipleBreakablesBatchPreparationAndVaryScatter()
        {
            CreateCamera();
            const int size = 24;
            Sprite sprite = CreateSprite(
                CreateSolidPixels(size, size),
                size,
                size,
                16f);
            var sources = new GameObject[2];
            var breakables = new BreakableObject[2];
            var results = new FractureBreakResult[2];
            for (int i = 0; i < sources.Length; i++)
            {
                GameObject source = Track(new GameObject($"Batched Fracture {i}"));
                source.transform.position = new Vector3(i * 3f, 0f, 0f);
                source.AddComponent<SpriteRenderer>().sprite = sprite;
                AddDynamicPose(source, 1f);
                source.AddComponent<PhysicsAreaPolygon>();
                BreakableObject breakable = source.AddComponent<BreakableObject>();
                breakable.PieceCount = 9;
                breakable.DestroyOriginalObject = false;
                breakable.SeparationImpulse = 0.5f;
                breakable.ScatterAngleDegrees = 70f;
                breakable.ScatterImpulseVariation = 0.35f;
                int resultIndex = i;
                breakable.Broken += (_, result) => results[resultIndex] = result;
                sources[i] = source;
                breakables[i] = breakable;
            }

            // Both worker jobs are scheduled before either object performs its
            // main-thread texture, collider, and GameObject completion work.
            breakables[0].ScheduleLoadBeforePlay();
            breakables[1].ScheduleLoadBeforePlay();
            Assert.That(breakables[0].LoadProgress, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(breakables[1].LoadProgress, Is.GreaterThan(0f).And.LessThan(1f));

            for (int i = 0; i < breakables.Length; i++)
            {
                Awaitable completion = breakables[i].CompleteLoadBeforePlayAsync();
                var awaiter = completion.GetAwaiter();
                while (!awaiter.IsCompleted)
                    yield return null;
                awaiter.GetResult();
                Assert.That(breakables[i].IsLoaded, Is.True);
            }

            GameObject fragmentManager = GameObject.Find("Runtime Fracture Manager");
            Assert.That(fragmentManager, Is.Not.Null);
            m_Objects.Add(fragmentManager);
            Assert.That(breakables[0].TryBreak(), Is.True);
            Assert.That(breakables[1].TryBreak(), Is.True);
            Assert.That(results[0], Is.Not.Null);
            Assert.That(results[1], Is.Not.Null);

            bool foundDifferentScatter = false;
            int comparisonCount = Mathf.Min(
                results[0].Fragments.Count,
                results[1].Fragments.Count);
            for (int i = 0; i < comparisonCount; i++)
            {
                GameObject first = results[0].Fragments[i];
                GameObject second = results[1].Fragments[i];
                m_Objects.Add(first);
                m_Objects.Add(second);
                Vector2 firstVelocity = first.GetComponent<PhysicsPose>().body.linearVelocity;
                Vector2 secondVelocity = second.GetComponent<PhysicsPose>().body.linearVelocity;
                if (Vector2.Angle(firstVelocity, secondVelocity) > 1f ||
                    Mathf.Abs(firstVelocity.magnitude - secondVelocity.magnitude) > 0.01f)
                {
                    foundDifferentScatter = true;
                }
            }

            Assert.That(
                foundDifferentScatter,
                Is.True,
                "Separate destructibles should not reuse one scatter pattern.");
        }

        [UnityTest]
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
            target.AddComponent<PhysicsPose>();
            target.AddComponent<PhysicsAreaPolygon>();
            DestructionObject destruction = target.AddComponent<DestructionObject>();
            destruction.DetectSevering = true;

            int callbackCount = 0;
            destruction.Severed += _ => callbackCount++;
            MethodInfo schedule = typeof(DestructionObject).GetMethod(
                "ScheduleDestruction",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(schedule, Is.Not.Null);
            schedule.Invoke(destruction, new object[] { Vector2.zero, Vector2.up, Vector2.zero, 1f, false });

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

        private static void AssertFragmentsReconstructCoverageAndTintCutEdges(
            Color32[] source,
            GameObject sourceObject,
            Sprite sourceSprite,
            IReadOnlyList<GameObject> fragments,
            int width,
            int height)
        {
            var reconstructed = new Color32[source.Length];
            var ownership = new int[source.Length];
            int darkenedPixelCount = 0;
            for (int fragmentIndex = 0;
                 fragmentIndex < fragments.Count;
                 fragmentIndex++)
            {
                Color32[] fragmentPixels = ReadPixels(fragments[fragmentIndex]
                    .GetComponent<SpriteRenderer>()
                    .sprite.texture);
                Sprite fragmentSprite = fragments[fragmentIndex]
                    .GetComponent<SpriteRenderer>().sprite;
                Vector2Int offset = GetFragmentPixelOffset(
                    sourceObject,
                    sourceSprite,
                    fragments[fragmentIndex],
                    fragmentSprite);
                for (int y = 0; y < fragmentSprite.texture.height; y++)
                {
                    for (int x = 0; x < fragmentSprite.texture.width; x++)
                    {
                        int fragmentPixelIndex =
                            y * fragmentSprite.texture.width + x;
                        if (fragmentPixels[fragmentPixelIndex].a == 0)
                            continue;

                        int sourceX = offset.x + x;
                        int sourceY = offset.y + y;
                        Assert.That(sourceX, Is.InRange(0, width - 1));
                        Assert.That(sourceY, Is.InRange(0, height - 1));
                        int sourcePixelIndex = sourceY * width + sourceX;
                        ownership[sourcePixelIndex]++;
                        reconstructed[sourcePixelIndex] =
                            fragmentPixels[fragmentPixelIndex];
                    }
                }
            }

            for (int i = 0; i < source.Length; i++)
            {
                Assert.That(
                    ownership[i],
                    Is.EqualTo(source[i].a > 0 ? 1 : 0),
                    $"Unexpected fragment ownership at pixel {i}.");
                Assert.That(reconstructed[i].a, Is.EqualTo(source[i].a));
                if (source[i].a == 0)
                    continue;

                Assert.That(reconstructed[i].r, Is.LessThanOrEqualTo(source[i].r));
                Assert.That(reconstructed[i].g, Is.LessThanOrEqualTo(source[i].g));
                Assert.That(reconstructed[i].b, Is.LessThanOrEqualTo(source[i].b));
                if (!reconstructed[i].Equals(source[i]))
                    darkenedPixelCount++;
            }

            Assert.That(
                darkenedPixelCount,
                Is.GreaterThan(0),
                "Newly exposed cut edges should receive a darker tint.");
        }

        private static void AssertThinNeckSeparatesLobes(
            GameObject sourceObject,
            Sprite sourceSprite,
            IReadOnlyList<GameObject> fragments,
            int width,
            int height)
        {
            int leftOwner = FindOwner(
                sourceObject,
                sourceSprite,
                fragments,
                3,
                height / 2);
            int rightOwner = FindOwner(
                sourceObject,
                sourceSprite,
                fragments,
                width - 4,
                height / 2);
            Assert.That(leftOwner, Is.GreaterThanOrEqualTo(0));
            Assert.That(rightOwner, Is.GreaterThanOrEqualTo(0));
            Assert.That(rightOwner, Is.Not.EqualTo(leftOwner));
        }

        private static int FindOwner(
            GameObject sourceObject,
            Sprite sourceSprite,
            IReadOnlyList<GameObject> fragments,
            int x,
            int y)
        {
            for (int i = 0; i < fragments.Count; i++)
            {
                Sprite fragmentSprite = fragments[i]
                    .GetComponent<SpriteRenderer>().sprite;
                Vector2Int offset = GetFragmentPixelOffset(
                    sourceObject,
                    sourceSprite,
                    fragments[i],
                    fragmentSprite);
                int localX = x - offset.x;
                int localY = y - offset.y;
                if (localX < 0 ||
                    localX >= fragmentSprite.texture.width ||
                    localY < 0 ||
                    localY >= fragmentSprite.texture.height)
                {
                    continue;
                }

                Color32[] pixels = ReadPixels(fragmentSprite.texture);
                if (pixels[localY * fragmentSprite.texture.width + localX].a > 0)
                    return i;
            }

            return -1;
        }

        private static Vector2Int GetFragmentPixelOffset(
            GameObject sourceObject,
            Sprite sourceSprite,
            GameObject fragment,
            Sprite fragmentSprite)
        {
            Vector2 localCenter = sourceObject.transform.InverseTransformPoint(
                fragment.transform.position);
            SpriteRenderer sourceRenderer =
                sourceObject.GetComponent<SpriteRenderer>();
            if (sourceRenderer.flipX)
                localCenter.x = -localCenter.x;
            if (sourceRenderer.flipY)
                localCenter.y = -localCenter.y;

            Vector2 centerPixel = sourceSprite.pivot +
                localCenter * sourceSprite.pixelsPerUnit;
            return new Vector2Int(
                Mathf.RoundToInt(
                    centerPixel.x - fragmentSprite.texture.width * 0.5f),
                Mathf.RoundToInt(
                    centerPixel.y - fragmentSprite.texture.height * 0.5f));
        }

        private static void AssertFragmentMassesMatchPixelArea(
            Color32[] sourcePixels,
            IReadOnlyList<GameObject> fragments,
            float sourceMass)
        {
            int sourceOpaquePixelCount = 0;
            for (int i = 0; i < sourcePixels.Length; i++)
            {
                if (sourcePixels[i].a > 0)
                    sourceOpaquePixelCount++;
            }

            float fragmentMassTotal = 0f;
            float minimumMass = float.MaxValue;
            float maximumMass = 0f;
            for (int i = 0; i < fragments.Count; i++)
            {
                Color32[] pixels = ReadPixels(fragments[i]
                    .GetComponent<SpriteRenderer>()
                    .sprite.texture);
                int opaquePixelCount = 0;
                for (int pixelIndex = 0;
                     pixelIndex < pixels.Length;
                     pixelIndex++)
                {
                    if (pixels[pixelIndex].a > 0)
                        opaquePixelCount++;
                }

                float expectedMass = sourceMass * opaquePixelCount /
                    sourceOpaquePixelCount;
                float actualMass = fragments[i].GetComponent<PhysicsPose>().body.mass;
                Assert.That(actualMass, Is.EqualTo(expectedMass).Within(0.0001f));
                fragmentMassTotal += actualMass;
                minimumMass = Mathf.Min(minimumMass, actualMass);
                maximumMass = Mathf.Max(maximumMass, actualMass);
            }

            Assert.That(fragmentMassTotal, Is.EqualTo(sourceMass).Within(0.0001f));
            Assert.That(maximumMass, Is.GreaterThan(minimumMass));
        }

        private static void AssertFragmentsScatterBeyondRadialPath(
            GameObject source,
            IReadOnlyList<GameObject> fragments,
            float minimumAngle)
        {
            int offCenterFragmentCount = 0;
            for (int i = 0; i < fragments.Count; i++)
            {
                Vector2 radialDirection =
                    fragments[i].transform.position - source.transform.position;
                if (radialDirection.sqrMagnitude < 0.0001f)
                    continue;

                offCenterFragmentCount++;
                Vector2 velocity = fragments[i]
                    .GetComponent<PhysicsPose>().body.linearVelocity;
                Assert.That(
                    Vector2.Angle(radialDirection, velocity),
                    Is.GreaterThanOrEqualTo(minimumAngle));
            }

            Assert.That(offCenterFragmentCount, Is.GreaterThan(0));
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

        private static Color32[] ReadPixels(Texture2D texture)
        {
            using var pixels = new NativeArray<Color32>(
                texture.width * texture.height,
                Allocator.Temp);
            Assert.That(TexturePixelReader.CopyTo(texture, pixels), Is.True);
            return pixels.ToArray();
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
