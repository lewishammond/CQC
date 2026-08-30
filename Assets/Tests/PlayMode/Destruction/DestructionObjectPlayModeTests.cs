using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CQC.Game.Destruction.Tests.PlayMode
{
    public sealed class DestructionObjectPlayModeTests
    {
        private readonly List<Object> objectsToDestroy = new();

        [TearDown]
        public void TearDown()
        {
            for (int i = objectsToDestroy.Count - 1; i >= 0; i--)
            {
                if (objectsToDestroy[i] != null)
                    Object.DestroyImmediate(objectsToDestroy[i]);
            }

            objectsToDestroy.Clear();
        }

        [UnityTest]
        public IEnumerator MultipleImpacts_AreChainedAndCompletedTogetherInLateUpdate()
        {
            TestObject testObject = CreateTestObject(typeof(BoxCollider2D));
            Texture2D sourceTexture = testObject.SourceSprite.texture;

            testObject.Destruction.ScheduleDestruction(new Vector2(-0.25f, 0f));
            testObject.Destruction.ScheduleDestruction(new Vector2(0.25f, 0f));

            Assert.That(testObject.Destruction.TextureCollisionPoints, Is.Empty,
                "Results should not be completed before LateUpdate.");

            yield return null;

            Assert.That(testObject.Destruction.TextureCollisionPoints.Count, Is.EqualTo(2));
            Texture2D runtimeTexture = testObject.Renderer.sprite.texture;

            for (int i = 0; i < testObject.Destruction.TextureCollisionPoints.Count; i++)
            {
                TextureCollisionPoint hit = testObject.Destruction.TextureCollisionPoints[i];
                Assert.That(hit.IsInsideSprite, Is.True);
                Assert.That(hit.Color.a, Is.EqualTo(byte.MaxValue),
                    "Each separated hit should sample the pixel before destroying it.");
                Assert.That(runtimeTexture.GetPixelData<Color32>(0)[hit.PixelIndex].a, Is.Zero);
            }

            Assert.That(sourceTexture.GetPixelData<Color32>(0)[0].a, Is.EqualTo(byte.MaxValue),
                "Destruction must not mutate the shared source texture.");
            Assert.That(testObject.SourceCollider.enabled, Is.False);
            Assert.That(testObject.GameObject.GetComponent<CustomCollider2D>().customShapeCount, Is.GreaterThan(0));
        }

        [UnityTest]
        public IEnumerator DestructionSettings_ControlAlphaAndGeneratedColliderHole()
        {
            TestObject testObject = CreateTestObject(
                typeof(CircleCollider2D),
                radius: 0,
                strength: 0.5f,
                hardness: 1f,
                colliderCellSize: 1);

            testObject.Destruction.ScheduleDestruction(Vector2.zero);
            yield return null;

            TextureCollisionPoint hit = testObject.Destruction.TextureCollisionPoints[0];
            Color32 changedPixel = testObject.Renderer.sprite.texture.GetPixelData<Color32>(0)[hit.PixelIndex];
            Assert.That(changedPixel.a, Is.EqualTo(127),
                "A half-strength, zero-radius brush should remove half the hit pixel's alpha.");

            SetPrivateField(testObject.Destruction, "destructionRadius", 3);
            SetPrivateField(testObject.Destruction, "destructionStrength", 1f);
            testObject.Destruction.ScheduleDestruction(Vector2.zero);
            yield return null;

            var generatedCollider = testObject.GameObject.GetComponent<CustomCollider2D>();
            Physics2D.SyncTransforms();
            Assert.That(generatedCollider.OverlapPoint(Vector2.zero), Is.False,
                "The fully erased centre should become a collider hole.");
            Assert.That(generatedCollider.OverlapPoint(new Vector2(0.45f, 0.45f)), Is.True,
                "Opaque pixels away from the brush should remain collidable.");
        }

        [UnityTest]
        public IEnumerator InitialCollider_CanBeAnyCollider2D()
        {
            Type[] colliderTypes =
            {
                typeof(BoxCollider2D),
                typeof(CircleCollider2D),
                typeof(CapsuleCollider2D),
                typeof(PolygonCollider2D),
                typeof(EdgeCollider2D),
                typeof(CustomCollider2D)
            };

            foreach (Type colliderType in colliderTypes)
            {
                TestObject testObject = CreateTestObject(colliderType);
                testObject.Destruction.ScheduleDestruction(Vector2.zero);
                yield return null;

                var generatedCollider = testObject.GameObject.GetComponent<CustomCollider2D>();
                Assert.That(generatedCollider, Is.Not.Null, colliderType.Name);
                Assert.That(generatedCollider.customShapeCount, Is.GreaterThan(0), colliderType.Name);

                if (testObject.SourceCollider != generatedCollider)
                    Assert.That(testObject.SourceCollider.enabled, Is.False, colliderType.Name);

                DestroyTestObject(testObject);
            }
        }

        private TestObject CreateTestObject(
            Type colliderType,
            int radius = 2,
            float strength = 1f,
            float hardness = 1f,
            int colliderCellSize = 1)
        {
            Texture2D texture = CreateOpaqueTexture(32, 32);
            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                texture.width,
                0,
                SpriteMeshType.FullRect);
            sprite.name = "Destruction Test Source Sprite";
            objectsToDestroy.Add(sprite);
            objectsToDestroy.Add(texture);

            var gameObject = new GameObject($"Destruction Test ({colliderType.Name})");
            gameObject.SetActive(false);
            objectsToDestroy.Add(gameObject);

            SpriteRenderer renderer = gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            Collider2D sourceCollider = (Collider2D)gameObject.AddComponent(colliderType);
            var destruction = gameObject.AddComponent<DestructionObject>();

            SetPrivateField(destruction, "spriteRenderer", renderer);
            SetPrivateField(destruction, "sourceCollider", sourceCollider);
            SetPrivateField(destruction, "destructionRadius", radius);
            SetPrivateField(destruction, "destructionStrength", strength);
            SetPrivateField(destruction, "destructionHardness", hardness);
            SetPrivateField(destruction, "colliderCellSize", colliderCellSize);
            SetPrivateField(destruction, "colliderAlphaThreshold", 0.1f);

            gameObject.SetActive(true);
            return new TestObject(gameObject, renderer, sourceCollider, destruction, sprite);
        }

        private Texture2D CreateOpaqueTexture(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(255, 255, 255, 255);

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private void DestroyTestObject(TestObject testObject)
        {
            Texture2D sourceTexture = testObject.SourceSprite == null ? null : testObject.SourceSprite.texture;

            if (testObject.GameObject != null)
            {
                objectsToDestroy.Remove(testObject.GameObject);
                Object.DestroyImmediate(testObject.GameObject);
            }

            if (testObject.SourceSprite != null)
            {
                objectsToDestroy.Remove(testObject.SourceSprite);
                Object.DestroyImmediate(testObject.SourceSprite);
            }

            if (sourceTexture != null)
            {
                objectsToDestroy.Remove(sourceTexture);
                Object.DestroyImmediate(sourceTexture);
            }
        }

        private static void SetPrivateField<T>(DestructionObject target, string fieldName, T value)
        {
            FieldInfo field = typeof(DestructionObject).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Missing test configuration field '{fieldName}'.");
            field.SetValue(target, value);
        }

        private readonly struct TestObject
        {
            public readonly GameObject GameObject;
            public readonly SpriteRenderer Renderer;
            public readonly Collider2D SourceCollider;
            public readonly DestructionObject Destruction;
            public readonly Sprite SourceSprite;

            public TestObject(
                GameObject gameObject,
                SpriteRenderer renderer,
                Collider2D sourceCollider,
                DestructionObject destruction,
                Sprite sourceSprite)
            {
                GameObject = gameObject;
                Renderer = renderer;
                SourceCollider = sourceCollider;
                Destruction = destruction;
                SourceSprite = sourceSprite;
            }
        }
    }
}
