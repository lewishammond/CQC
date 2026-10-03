using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CQC.Game.GameModes;
using CQC.Game.ShipDefinition;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build.Reporting;

namespace CQC.Editor.DemoBuild.Tests
{
    /// <summary>
    /// Builds a real Windows player with CQC_DEMO and checks non-demo content never reaches it: not in the player
    /// data and not in the Addressables catalog. Slow, so it only runs when selected (e.g. --filter DemoBuild).
    /// The build output and Addressables build cache are deleted afterwards.
    /// </summary>
    [TestFixture, Explicit("Builds a full Demo player; run with --filter DemoBuild"), Category("DemoBuild")]
    public sealed class DemoBuildContentTests
    {
        private const string BuildFolder = "Temp/DemoBuildTest";
        private const string ExeName = "CQC.exe";

        private readonly List<string> demoIdentifiers = new();
        private readonly List<string> strippedIdentifiers = new();
        private readonly List<string> strippedPlayerPaths = new();
        private readonly List<string> strippedShipPaths = new();

        private readonly Dictionary<string, byte[]> sourceFiles = new();

        private BuildReport report;
        private string catalogText;

        [OneTimeSetUp]
        public void BuildDemoPlayer()
        {
            DeleteBuildOutput();
            AssetDatabase.SaveAssets();
            CollectContent();

            foreach (var path in LoadAll<ShipDatabase>().Cast<UnityEngine.Object>()
                         .Concat(LoadAll<ShipRoster>())
                         .Concat(LoadAll<GameModeDescription>())
                         .Select(AssetDatabase.GetAssetPath))
                sourceFiles[path] = File.ReadAllBytes(path);

            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = Path.Combine(BuildFolder, ExeName),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { DemoContentStripper.DemoDefine }
            });

            catalogText = ReadCatalogs();
        }

        [OneTimeTearDown]
        public void CleanUp()
        {
            DemoContentStripper.Restore();
            DeleteBuildOutput();
            AddressableAssetSettings.CleanPlayerContent();
        }

        [Test]
        public void DemoBuild_Succeeds()
        {
            Assert.AreEqual(BuildResult.Succeeded, report.summary.result, $"Demo build failed with {report.summary.totalErrors} error(s)");
        }

        [Test]
        public void DemoBuild_PlayerDataExcludesNonDemoContent()
        {
            RequireStrippedContent();

            var included = new HashSet<string>(report.packedAssets
                .SelectMany(packed => packed.contents)
                .Select(info => info.sourceAssetPath));

            foreach (var path in strippedPlayerPaths)
                Assert.IsFalse(included.Contains(path), $"Non-demo asset '{path}' was packed into the Demo player.");
        }

        [Test]
        public void DemoBuild_AddressablesCatalogExcludesNonDemoShips()
        {
            RequireStrippedContent();
            Assert.IsNotEmpty(catalogText, "No Addressables catalog found in the built player's StreamingAssets/aa.");

            // Guard against a catalog format we can't read as text: demo content must be findable.
            if (demoIdentifiers.Count > 0)
                Assert.IsTrue(demoIdentifiers.Any(catalogText.Contains),
                    "No demo ship identifier found in the catalog; the catalog check can't be trusted.");

            foreach (var identifier in strippedIdentifiers)
                Assert.IsFalse(catalogText.Contains(identifier), $"Non-demo content '{identifier}' is in the Demo catalog.");
        }

        [Test]
        public void DemoBuild_RestoresSourceAssetsAfterBuild()
        {
            Assert.IsFalse(DemoContentStripper.IsStripped, "Stripped content was not restored after the build.");

            var databaseShips = AssetDatabase.FindAssets("t:ShipDatabase")
                .Select(guid => AssetDatabase.LoadAssetAtPath<ShipDatabase>(AssetDatabase.GUIDToAssetPath(guid)))
                .SelectMany(database => database.AllShips)
                .Select(AssetDatabase.GetAssetPath)
                .ToHashSet();

            foreach (var path in strippedShipPaths)
                Assert.IsTrue(databaseShips.Contains(path), $"'{path}' is missing from the Ship Database after the build.");

            foreach (var (path, before) in sourceFiles)
                CollectionAssert.AreEqual(before, File.ReadAllBytes(path), $"'{path}' changed on disk after the Demo build.");
        }

        private void RequireStrippedContent()
        {
            Assume.That(report.summary.result, Is.EqualTo(BuildResult.Succeeded), "Demo build failed.");
            if (strippedPlayerPaths.Count == 0 && strippedIdentifiers.Count == 0)
                Assert.Inconclusive("No non-demo ships or game modes exist, so there is nothing to verify.");
        }

        private void CollectContent()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;

            foreach (var ship in LoadAll<ShipDefinition>())
            {
                var targets = ship.IncludeInDemo ? demoIdentifiers : strippedIdentifiers;
                foreach (var guid in DemoContentStripper.ContentGuids(ship))
                {
                    var entry = settings != null ? settings.FindAssetEntry(guid) : null;
                    if (entry == null)
                        continue;

                    targets.Add(guid);
                    targets.Add(entry.address);
                    targets.Add(AssetDatabase.GUIDToAssetPath(guid));
                    if (!ship.IncludeInDemo)
                        strippedPlayerPaths.Add(AssetDatabase.GUIDToAssetPath(guid));
                }

                if (!ship.IncludeInDemo)
                {
                    strippedShipPaths.Add(AssetDatabase.GetAssetPath(ship));
                    strippedPlayerPaths.Add(AssetDatabase.GetAssetPath(ship));
                }
            }

            // Content shared with a demo ship legitimately stays in the build.
            strippedIdentifiers.RemoveAll(demoIdentifiers.Contains);
            strippedPlayerPaths.RemoveAll(demoIdentifiers.Contains);

            foreach (var mode in LoadAll<GameModeDescription>())
            {
                if ((mode.InRelease & IGameModeDescription.AllowInReleaseFlags.Demo) != 0)
                    continue;

                var implementation = new SerializedObject(mode).FindProperty("implementation").objectReferenceValue;
                if (implementation != null)
                    strippedPlayerPaths.Add(AssetDatabase.GetAssetPath(implementation));
            }

            strippedIdentifiers.RemoveAll(string.IsNullOrEmpty);
            demoIdentifiers.RemoveAll(string.IsNullOrEmpty);
        }

        private static string ReadCatalogs()
        {
            var dataFolder = Path.Combine(BuildFolder, Path.GetFileNameWithoutExtension(ExeName) + "_Data", "StreamingAssets", "aa");
            if (!Directory.Exists(dataFolder))
                return string.Empty;

            // Read as Latin-1 so binary catalogs survive as searchable ASCII strings.
            var builder = new StringBuilder();
            foreach (var file in Directory.GetFiles(dataFolder, "catalog*.*", SearchOption.AllDirectories))
                builder.Append(File.ReadAllBytes(file).Select(b => (char)b).ToArray());

            return builder.ToString();
        }

        private static void DeleteBuildOutput()
        {
            if (Directory.Exists(BuildFolder))
                Directory.Delete(BuildFolder, true);
        }

        private static IEnumerable<T> LoadAll<T>() where T : UnityEngine.Object =>
            AssetDatabase.FindAssets($"t:{typeof(T).Name}")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<T>)
                .Where(asset => asset != null);
    }
}
