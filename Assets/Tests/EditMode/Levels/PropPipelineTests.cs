using CQC.Game.Destruction;
using CQC.Game.Levels.Editor;
using CQC.Game.Props;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CQC.Game.Levels.Tests
{
    public sealed class PropPipelineTests
    {
        /// <summary>Props own Physics Core bodies; unload them so later tests don't collide with leftover rocks.</summary>
        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void PlaceholderArt_SameSpecDrawsSamePixels()
        {
            var spec = PlaceholderSpec.Default;
            spec.seed = 42;

            Color32[] first = PlaceholderArt.Draw(spec, out int width, out int height);
            Color32[] second = PlaceholderArt.Draw(spec, out _, out _);

            Assert.AreEqual(PropUnits.ShipPixels, width, "One ship wide.");
            Assert.AreEqual(width, height);
            CollectionAssert.AreEqual(first, second);
        }

        [Test]
        public void PlaceholderArt_KeyColourTopPaintsMagentaOnlyAtTheTop()
        {
            var spec = PlaceholderSpec.Default;
            spec.shape = PlaceholderShape.Box;
            spec.keyColourTop = true;

            Color32[] pixels = PlaceholderArt.Draw(spec, out int width, out int height);

            Assert.AreEqual(PlaceholderArt.KeyColour, pixels[(height - 10) * width + width / 2]);
            Assert.AreNotEqual(PlaceholderArt.KeyColour, pixels[(height / 4) * width + width / 2]);
        }

        [TestCase("RockLarge_03", "RockLarge", 3)]
        [TestCase("Gate", "Gate", 0)]
        [TestCase("Orbis_Pad_2", "Orbis_Pad", 2)]
        public void ArtNames_SplitIntoPropAndLook(string file, string name, int index)
        {
            LevelEditorApi.ParseArtName(file, out string parsedName, out int parsedIndex);

            Assert.AreEqual(name, parsedName);
            Assert.AreEqual(index, parsedIndex);
        }

        [TestCase("Asteroids", PropCategory.Asteroid)]
        [TestCase("NavBeacon", PropCategory.NavBeacon)]
        [TestCase("Nav Beacons", PropCategory.NavBeacon)]
        [TestCase("Whatever", PropCategory.Other)]
        public void ArtFolders_MapToCategories(string folder, PropCategory expected)
        {
            Assert.AreEqual(expected, LevelEditorApi.ParseCategory(folder));
        }

        [Test]
        public void NoBody_TurnsOffDestructionAndFracture()
        {
            var behaviour = new PropBehaviour { pixelDestruction = true, fracture = true, body = PropBody.None };

            Assert.IsFalse(behaviour.IsSolid);
            Assert.IsFalse(behaviour.HasPixelDestruction);
            Assert.IsFalse(behaviour.HasFracture);
        }

        [Test]
        public void PropPrefabs_AreBakedWithMapsMatchingTheirArt()
        {
            foreach (LevelProp prefab in LevelEditorApi.GetProps())
            {
                Sprite sprite = prefab.Sprite;
                Assert.IsNotNull(sprite, prefab.name);
                Assert.IsFalse(PropBaker.IsStale(prefab), $"{prefab.name} needs baking.");
                Assert.AreEqual(1, sprite.GetSecondaryTextureCount(), $"{prefab.name} sprite carries its _HeightMap.");
                if (prefab.TryGetComponent(out DestructionObject destruction))
                {
                    Assert.AreEqual(sprite.texture.width, destruction.DestructionMapTexture.width, prefab.name);
                    Assert.AreEqual(sprite.texture.height, destruction.DestructionMapTexture.height, prefab.name);
                }

                if (prefab.Behaviour.IsSolid)
                    Assert.Greater(prefab.GetComponent<OutlineArea>().PathCount, 0, $"{prefab.name} has a collider.");
            }
        }

        [Test]
        public void PlacedProps_AreInstancesOfTheirPrefab()
        {
            // A new single scene unloads unused assets, so load the prefab after it.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LevelProp prefab = LevelEditorApi.GetProps().Find(p => p.UsesKeyColour) ?? LevelEditorApi.GetProps()[0];

            LevelProp placed = LevelEditorApi.PlaceProp(prefab, Vector2.zero, 0f, 0, false);
            LevelEditorApi.SetFlip(placed, true);

            Assert.AreSame(LevelEditorApi.GetLooks(prefab)[0], LevelEditorApi.PrefabOf(placed));
            Assert.IsTrue(placed.Flip);
            Assert.IsTrue(placed.GetComponent<SpriteRenderer>().flipX);
            Assert.IsFalse(prefab.Flip, "Flipping a copy is an override; the prefab is unchanged.");
        }

        [Test]
        public void CategoryDefaults_GiveTheArtListComponents()
        {
            Assert.AreEqual(PropBody.Static, PropCategoryDefaults.Behaviour(PropCategory.Gate).body);
            Assert.IsTrue(PropCategoryDefaults.Behaviour(PropCategory.Cargo).fracture);
            Assert.IsFalse(PropCategoryDefaults.Behaviour(PropCategory.Pickup).IsSolid);
        }

        [Test]
        public void Scatter_SameSeedGivesSameLayoutWithoutOverlaps()
        {
            Assume.That(LevelEditorApi.GetProps(PropCategory.Asteroid).Count, Is.GreaterThan(0));

            Vector2[] first = ScatterOnce(7);
            Vector2[] second = ScatterOnce(7);

            Assert.Greater(first.Length, 3);
            CollectionAssert.AreEqual(first, second);
        }

        private static Vector2[] ScatterOnce(int seed)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rocks = LevelEditorApi.GetProps(PropCategory.Asteroid);
            var placed = LevelEditorApi.Scatter(rocks, Vector2.zero, 15f, 0.3f, 0.5f, 3f, seed);
            for (int a = 0; a < placed.Count; a++)
            {
                for (int b = a + 1; b < placed.Count; b++)
                {
                    float gap = Vector2.Distance(placed[a].transform.position, placed[b].transform.position);
                    Assert.Greater(gap, LevelEditorApi.FootprintRadius(placed[a]) + LevelEditorApi.FootprintRadius(placed[b]) - 0.01f);
                }
            }

            return placed.ConvertAll(p => (Vector2)p.transform.position).ToArray();
        }
    }
}
