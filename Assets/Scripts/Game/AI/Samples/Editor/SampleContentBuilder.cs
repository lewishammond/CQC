using System.IO;
using System.Linq;
using CQC.Game.AI.Bots;
using CQC.Game.AI.Editor;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CQC.Game.AI.Samples.Editor
{
    /// <summary>
    /// Builds the AI samples: the Threat Level brain part, the Starter Bot brain, its difficulty profile and the AI
    /// Sandbox scene. Rebuilding replaces the sample assets with the originals (handy after experimenting on them).
    /// </summary>
    internal static class SampleContentBuilder
    {
        public const string Folder = "Assets/Scripts/Game/AI/Samples/Content";
        public const string PartPath = Folder + "/Threat Level.botbrainpart";
        public const string BrainPath = Folder + "/Starter Bot.botbrain";
        public const string ProfilePath = Folder + "/Starter Bot Profile.asset";
        public const string ScenePath = Folder + "/AI Sandbox.unity";
        private const string TemplateScenePath = "Assets/Scenes/Devs/ShipMovementHarness.unity";
        private const string ShipPrefabPath = "Assets/Prefabs/Ships/Ship-Aries.prefab";

        [MenuItem("CQC/AI/Samples/Build AI Samples", priority = 320)]
        public static void BuildAll()
        {
            if (!EditorUtility.DisplayDialog("Build AI Samples",
                    "Create (or reset) the Starter Bot brain, Threat Level part and AI Sandbox scene in\n" + Folder + "?",
                    "Build", "Cancel"))
                return;
            BuildAllNow();
        }

        internal static void BuildAllNow()
        {
            Directory.CreateDirectory(Folder);
            // Empty the brain first so nothing uses the part while it's rebuilt.
            if (File.Exists(BrainPath))
                BrainGraphBuilder.Replace(BrainPath).Save();
            BuildThreatLevel();
            BuildStarterBot();
            var profile = BuildProfile();
            BuildScene(profile);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// A brain part: "how dangerous is this enemy?" from how close it is and whether it's pointing at me, so any
        /// brain can reuse the same idea. "Range" is an input the brain using it can change.
        /// </summary>
        private static void BuildThreatLevel()
        {
            // Rebuilt in place: brains using the part keep pointing at it.
            var b = BrainGraphBuilder.Replace<BotBrainPartGraph>(PartPath);
            var range = b.PartVariable("Range", 40f, VariableKind.Input);
            var threat = b.PartVariable("Threat", 0f, VariableKind.Output);
            var distance = b.Input("target.distance");
            b.Wire(b.Read(range), distance.GetNode(), "Range");
            // Close counts most; pointing at me makes it up to twice as dangerous.
            b.Output(threat, b.Formula("(1 - distance) * (0.5 + 0.5 * facing)",
                ("distance", distance), ("facing", b.Input("target.facing-me"))));
            b.Layout();
            b.Save();
            AssetDatabase.ImportAsset(PartPath, ImportAssetOptions.ForceUpdate);
        }

        /// <summary>
        /// The tutorial brain: one or two actions per channel, each named to say what it's for. Open it next to the
        /// README and the AI Debugger.
        /// </summary>
        private static void BuildStarterBot()
        {
            var b = BrainGraphBuilder.Replace(BrainPath);
            var preferredRange = b.Variable("PreferredRange", 12f);
            var fleeHealth = b.Variable("FleeHealth", 0.25f);

            // TARGETING — score every enemy I know about; the most threatening one I'm sure about wins.
            var part = b.Part(GraphDatabase.LoadGraph<BotBrainPartGraph>(PartPath));
            var pick = b.Action("targeting.select", "Pick Most Dangerous Enemy", minCommit: 1f);
            b.Consider(pick, "Threat (from the Threat Level part)", BrainGraphBuilder.PartOutput(part, "Threat"),
                ResponseCurveType.Polynomial, exponent: 0.5f);
            b.Consider(pick, "Sure where it is", b.Input("target.confidence"));

            // MOVEMENT — wander when bored, chase when I have a target, run when badly hurt.
            b.Action("move.wander", "Wander (when nothing better to do)", weight: 0.1f);
            var chase = b.Action("move.chase", "Chase Target", minCommit: 0.5f);
            b.Wire(b.Read(preferredRange), chase, "Distance");
            b.Consider(chase, "Sure where it is", b.Input("target.confidence"));
            var flee = b.Action("move.evade", "Run Away When Hurt", weight: 1.5f, minCommit: 2f);
            b.Consider(flee, "Health below Flee Health", b.Formula("health < flee",
                ("health", b.Input("self.health")), ("flee", b.Read(fleeHealth))));

            // WEAPONS — shoot when a shot could land, otherwise don't waste ammo.
            var shoot = b.Action("weapons.fire", "Shoot When It Can Hit");
            b.Consider(shoot, "Can hit it", b.Input("target.firing-solution"));
            b.Action("weapons.hold", "Hold Fire", weight: 0.1f);

            // ABILITIES — the sample Boost: boost away when in danger and it's charged.
            var boost = b.Action("sample.boost", "Boost Out Of Danger (sample action)");
            b.Consider(boost, "In danger (sample input)", b.Input("sample.danger"), ResponseCurveType.Step, xShift: 0.5f);
            var ready = b.Input("self.mechanic-ready");
            BrainGraphBuilder.SetOption(ready.GetNode(), "Button", "Sample Boost");
            b.Consider(boost, "Boost is charged", ready);
            b.Action("abilities.idle", "Don't Use Abilities", weight: 0.2f);

            b.Layout();
            b.Save();
            AssetDatabase.ImportAsset(BrainPath, ImportAssetOptions.ForceUpdate);
        }

        private static BotDifficultyProfile BuildProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<BotDifficultyProfile>(ProfilePath);
            if (profile == null) {
                profile = ScriptableObject.CreateInstance<BotDifficultyProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            profile.Set(AssetDatabase.LoadAssetAtPath<BotBrain>(BrainPath), BotSkill.Normal);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>The sandbox starts from the ship movement harness (camera, lighting, pools, walls) minus its ship.</summary>
        private static void BuildScene(BotDifficultyProfile starterProfile)
        {
            if (!File.Exists(ScenePath))
                AssetDatabase.CopyAsset(TemplateScenePath, ScenePath);

            var existing = EditorSceneManager.GetSceneByPath(ScenePath);
            bool wasOpen = existing.IsValid() && existing.isLoaded;
            var scene = wasOpen ? existing : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

            foreach (var root in scene.GetRootGameObjects()) {
                // Drop the harness's own ship and its driver; the sandbox spawns its own.
                if (root.GetComponentInChildren<CQC.Game.Ship.Playtest.ShipPlaytestDriver>(true) != null ||
                    root.GetComponentInChildren<CQC.Game.Ship.ShipMovement>(true) != null)
                    Object.DestroyImmediate(root);
            }

            var camera = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
            if (camera != null) {
                foreach (var follow in camera.GetComponents<CQC.Game.Ship.Playtest.ShipPlaytestCamera>())
                    Object.DestroyImmediate(follow);
                if (!camera.TryGetComponent(out SampleArenaCamera _))
                    camera.gameObject.AddComponent<SampleArenaCamera>();
            }

            var bootstrap = scene.GetRootGameObjects().Select(r => r.GetComponent<SampleArenaBootstrap>()).FirstOrDefault(c => c != null);
            if (bootstrap == null) {
                var go = new GameObject("AI Sandbox");
                EditorSceneManager.MoveGameObjectToScene(go, scene);
                bootstrap = go.AddComponent<SampleArenaBootstrap>();
            }
            var serialized = new SerializedObject(bootstrap);
            serialized.FindProperty("shipPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(ShipPrefabPath);
            var bots = serialized.FindProperty("bots");
            var standard = AssetDatabase.LoadAssetAtPath<BotDifficultyProfile>("Assets/Data/AI/Bot Normal.asset");
            (string name, BotDifficultyProfile profile, bool boost)[] roster = {
                ("Starter A", starterProfile, true),
                ("Starter B", starterProfile, true),
                ("Standard Pilot", standard, false),
            };
            bots.arraySize = roster.Length;
            for (int i = 0; i < roster.Length; i++) {
                var element = bots.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Name").stringValue = roster[i].name;
                element.FindPropertyRelative("Profile").objectReferenceValue = roster[i].profile;
                element.FindPropertyRelative("GiveBoost").boolValue = roster[i].boost;
            }
            serialized.FindProperty("targetDummies").intValue = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene);
            if (!wasOpen)
                EditorSceneManager.CloseScene(scene, true);
        }
    }
}
