using System.IO;
using CQC.Game.AI.Editor;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.AI.Bots.Editor
{
    /// <summary>
    /// Makes the game's bot assets if they're missing: the Standard Pilot brain, the Easy/Normal/Hard difficulty
    /// profiles and the table the loading scene uses. Safe to run again; it never overwrites what's there.
    /// </summary>
    internal static class BotDefaultAssets
    {
        public const string Folder = "Assets/Data/AI";
        public const string BrainPath = Folder + "/Standard Pilot.botbrain";
        public const string TablePath = Folder + "/Bot Difficulties.asset";

        [MenuItem("CQC/AI/Create Default Bot Assets", priority = 300)]
        public static void CreateMissing()
        {
            Directory.CreateDirectory(Folder);
            if (!File.Exists(BrainPath)) {
                BuildStandardPilot(BrainPath);
                AssetDatabase.ImportAsset(BrainPath, ImportAssetOptions.ForceUpdate);
            }
            var brain = AssetDatabase.LoadAssetAtPath<BotBrain>(BrainPath);

            var easy = Profile("Bot Easy", brain, BotSkill.Easy, ("FleeHealth", 0.45f), ("PreferredRange", 18f));
            var normal = Profile("Bot Normal", brain, BotSkill.Normal);
            var hard = Profile("Bot Hard", brain, BotSkill.Hard, ("FleeHealth", 0.2f), ("PreferredRange", 11f));

            var table = AssetDatabase.LoadAssetAtPath<BotDifficultyTable>(TablePath);
            if (table == null) {
                table = ScriptableObject.CreateInstance<BotDifficultyTable>();
                table.Set(easy, normal, hard);
                AssetDatabase.CreateAsset(table, TablePath);
            }
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(table);
        }

        /// <summary>
        /// Rebuilds the Standard Pilot graph from code, keeping the asset (and every reference to it). Throws away hand
        /// edits to it, so it asks first.
        /// </summary>
        [MenuItem("CQC/AI/Rebuild Standard Pilot Brain", priority = 301)]
        public static void RebuildStandardPilot()
        {
            if (File.Exists(BrainPath) && !EditorUtility.DisplayDialog("Rebuild Standard Pilot",
                    "Replace Standard Pilot.botbrain with the built-in version? Any changes made to it in the graph editor are lost.",
                    "Rebuild", "Cancel"))
                return;
            RebuildStandardPilotNow();
        }

        internal static void RebuildStandardPilotNow()
        {
            BuildStandardPilot(BrainGraphBuilder.Replace(BrainPath));
            AssetDatabase.ImportAsset(BrainPath, ImportAssetOptions.ForceUpdate);
        }

        private static BotDifficultyProfile Profile(string name, BotBrain brain, BotSkill skill, params (string Name, float Value)[] overrides)
        {
            string path = $"{Folder}/{name}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<BotDifficultyProfile>(path);
            if (profile != null)
                return profile;

            profile = ScriptableObject.CreateInstance<BotDifficultyProfile>();
            var list = new BrainParameterOverride[overrides.Length];
            for (int i = 0; i < overrides.Length; i++)
                list[i] = new BrainParameterOverride { Name = overrides[i].Name, Value = overrides[i].Value };
            profile.Set(brain, skill, list);
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        /// <summary>
        /// The default deathmatch pilot: picks the nearest enemy it's sure about, chases it to Preferred Range, circles
        /// it, searches where it was last seen, runs away below Flee Health, and shoots whenever it can hit.
        /// </summary>
        internal static void BuildStandardPilot(string path) => BuildStandardPilot(BrainGraphBuilder.Create(path));

        private static void BuildStandardPilot(BrainGraphBuilder b)
        {
            var preferredRange = b.Variable("PreferredRange", 14f);
            var fleeHealth = b.Variable("FleeHealth", 0.3f);

            // Targeting: the nearest enemy I'm sure about.
            var pick = b.Action("targeting.select", "Pick Nearest Enemy", minCommit: 1f);
            b.Consider(pick, "Closer is better", b.Input("target.distance", ("Range", 80f)), invert: true);
            b.Consider(pick, "Sure where it is", b.Input("target.confidence"));
            b.Action("targeting.clear", "No Enemy", weight: 0.05f);

            // Movement: chase when far, circle when close, search when lost, flee when hurt, else wander.
            var range = b.Read(preferredRange);
            b.Action("move.wander", "Wander", weight: 0.1f);

            var chase = b.Action("move.chase", "Chase", minCommit: 0.5f);
            b.Wire(range, chase, "Distance");
            var far = b.Formula("clamp((distance - range) / range + 0.5, 0, 1)",
                ("distance", b.Input("target.distance", ("Range", 200f))), ("range", range));
            b.Consider(chase, "Further than I like", far);
            b.Consider(chase, "Can see it", b.Input("target.visible"));

            var orbit = b.Action("move.orbit", "Circle Strafe", weight: 0.9f, minCommit: 1.5f);
            b.Wire(range, orbit, "Distance");
            var near = b.Formula("1 - clamp((distance - range) / range, 0, 1)",
                ("distance", b.Input("target.distance", ("Range", 200f))), ("range", range));
            b.Consider(orbit, "Close enough", near);
            b.Consider(orbit, "Can see it", b.Input("target.visible"));

            var search = b.Action("move.investigate", "Search Last Seen", weight: 0.6f);
            b.Consider(search, "Lost sight of it", b.Input("target.since-seen", ("Window", 1f)),
                ResponseCurveType.Step, xShift: 0.25f);
            b.Consider(search, "Still worth looking", b.Input("target.confidence"));

            var flee = b.Action("move.evade", "Run Away", weight: 1.2f, minCommit: 2f);
            var hurt = b.Formula("health < flee",
                ("health", b.Input("self.health")), ("flee", b.Read(fleeHealth)));
            b.Consider(flee, "Badly hurt", hurt);
            b.Consider(flee, "It's close", b.Input("target.distance", ("Range", 40f)), invert: true);

            // Weapons: shoot when it can hit, otherwise keep the nose on the target.
            var shoot = b.Action("weapons.fire", "Shoot");
            b.Consider(shoot, "Can hit it", b.Input("target.firing-solution"));
            b.Consider(shoot, "Can see it", b.Input("target.visible"));
            var track = b.Action("weapons.track", "Aim At Target", weight: 0.4f);
            b.Consider(track, "Sure where it is", b.Input("target.confidence"));
            b.Action("weapons.face-velocity", "Face Where I'm Going", weight: 0.05f);

            b.Layout();
            b.Save();
        }
    }
}
