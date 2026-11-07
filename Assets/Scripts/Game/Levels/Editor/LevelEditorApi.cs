using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CQC.Game.Arena;
using CQC.Game.Destruction;
using CQC.Game.Fracture;
using CQC.Game.GameModes;
using CQC.Game.Loading.Editor;
using CQC.Game.Maps;
using CQC.Game.Physics;
using CQC.Game.Props;
using CQC.Game.ShipSpawner;
using CQC.Game.Teams;
using CQC.Game.UI.Palette;
using Unity.Scripting.LifecycleManagement;
using Unity.U2D.Physics;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace CQC.Game.Levels.Editor
{
    /// <summary>
    /// Everything the Level Editor can do, as plain static calls. The window, its Scene-view tools, the level tests
    /// and agents (through <c>unity command eval</c>) all use this, so there is one way to change a level.
    /// Calls work on the active scene and record Undo. Positions are world units on the XY plane; sizes for props
    /// are in ships (<see cref="PropUnits.ShipSize"/> units).
    /// </summary>
    [NoAutoStaticsCleanup]
    public static partial class LevelEditorApi
    {
        public const string LevelsAddressablesGroup = "Levels";
        public const string BackgroundPrefabPath = "Assets/Prefabs/Background.prefab";
        public const string ArenaJuicePath = "Assets/Data/Arena/ArenaBoundsJuice.asset";

        private const string ArenaGroup = "Arena";
        private const string SpawnerGroup = "Spawners";
        private const string MarkerGroup = "Markers";
        private const string PropGroup = "Props";
        private const float PropGap = 0.15f;

        private static readonly Regex s_ArtName = new(@"^(?<name>.+?)(?:_(?<index>\d+))?$");

        /// <summary>Raised after any call that changes props or the level, so open windows refresh.</summary>
        public static event Action Changed;

        // ---------------------------------------------------------------- Level structure

        /// <summary>
        /// The level root of the active scene, created if missing. Existing arena, spawners, markers, props and fields
        /// at the top of the scene are moved under it into Arena / Spawners / Markers / Props groups.
        /// </summary>
        public static LevelRoot EnsureLevelRoot()
        {
            Scene scene = SceneManager.GetActiveScene();
            LevelRoot root = FindLevelRoot(scene);
            if (root != null)
                return root;

            var rootObject = new GameObject("Level");
            SceneManager.MoveGameObjectToScene(rootObject, scene);
            Undo.RegisterCreatedObjectUndo(rootObject, "Create Level Root");
            root = Undo.AddComponent<LevelRoot>(rootObject);

            foreach (GameObject top in scene.GetRootGameObjects())
            {
                if (top == rootObject)
                    continue;
                if (top.GetComponentInChildren<ArenaBounds>(true) != null)
                    Undo.SetTransformParent(top.transform, Group(root, ArenaGroup), "Adopt Arena");
                else if (top.GetComponent<ShipSpawner.ShipSpawner>() != null)
                    Undo.SetTransformParent(top.transform, Group(root, SpawnerGroup), "Adopt Spawner");
                else if (top.GetComponent<LevelMarker>() != null)
                    Undo.SetTransformParent(top.transform, Group(root, MarkerGroup), "Adopt Marker");
                else if (top.GetComponent<LevelProp>() != null || top.GetComponent<AsteroidField>() != null)
                    Undo.SetTransformParent(top.transform, Group(root, PropGroup), "Adopt Prop");
            }

            MarkDirty(rootObject);
            RaiseChanged();
            return root;
        }

        public static LevelRoot FindLevelRoot(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;
            foreach (GameObject top in scene.GetRootGameObjects())
            {
                var root = top.GetComponentInChildren<LevelRoot>(true);
                if (root != null)
                    return root;
            }

            return null;
        }

        /// <summary>The active scene's level root, or null.</summary>
        public static LevelRoot CurrentLevel => FindLevelRoot(SceneManager.GetActiveScene());

        public const string BackgroundThemeFolder = "Assets/Data/Backgrounds";

        /// <summary>The sky theme the open level's background uses, or null.</summary>
        public static CQC.Game.Background.SpaceBackgroundTheme GetBackgroundTheme() =>
            CurrentLevel != null && CurrentLevel.Arena != null && CurrentLevel.Arena.Background != null
                ? CurrentLevel.Arena.Background.Theme
                : null;

        /// <summary>Every sky theme asset in the project.</summary>
        public static List<CQC.Game.Background.SpaceBackgroundTheme> GetBackgroundThemes() =>
            AssetDatabase.FindAssets("t:SpaceBackgroundTheme")
                .Select(guid => AssetDatabase.LoadAssetAtPath<CQC.Game.Background.SpaceBackgroundTheme>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(theme => theme != null)
                .OrderBy(theme => theme.name)
                .ToList();

        /// <summary>Points the open level's background at <paramref name="theme"/> (saved with the scene).</summary>
        public static bool SetBackgroundTheme(CQC.Game.Background.SpaceBackgroundTheme theme)
        {
            LevelRoot root = CurrentLevel;
            CQC.Game.Background.SpaceBackground background = root != null && root.Arena != null ? root.Arena.Background : null;
            if (background == null)
                return false;
            var serialized = new SerializedObject(background);
            serialized.FindProperty("theme").objectReferenceValue = theme;
            serialized.ApplyModifiedProperties();
            background.Theme = theme;
            MarkDirty(background);
            RaiseChanged();
            return true;
        }

        /// <summary>
        /// Creates a new sky theme asset in <see cref="BackgroundThemeFolder"/> as a copy of <paramref name="basedOn"/>
        /// (or the defaults) and returns it. Does not assign it.
        /// </summary>
        public static CQC.Game.Background.SpaceBackgroundTheme CreateBackgroundTheme(string name, CQC.Game.Background.SpaceBackgroundTheme basedOn = null)
        {
            if (!AssetDatabase.IsValidFolder(BackgroundThemeFolder))
                Directory.CreateDirectory(BackgroundThemeFolder);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{BackgroundThemeFolder}/{(string.IsNullOrWhiteSpace(name) ? "NewTheme" : name.Trim())}.asset");
            var theme = ScriptableObject.CreateInstance<CQC.Game.Background.SpaceBackgroundTheme>();
            if (basedOn != null)
                EditorUtility.CopySerialized(basedOn, theme);
            AssetDatabase.CreateAsset(theme, path);
            AssetDatabase.SaveAssetIfDirty(theme);
            return theme;
        }

        /// <summary>Sets the arena radius, creating the arena (with its background) if the level has none.</summary>
        public static ArenaBounds EnsureArena(float radius)
        {
            LevelRoot root = EnsureLevelRoot();
            ArenaBounds arena = root.Arena;
            if (arena == null)
            {
                var arenaObject = new GameObject("Arena Bounds");
                Undo.RegisterCreatedObjectUndo(arenaObject, "Create Arena");
                Undo.SetTransformParent(arenaObject.transform, Group(root, ArenaGroup), "Create Arena");
                arenaObject.transform.localPosition = Vector3.zero;
                arena = Undo.AddComponent<ArenaBounds>(arenaObject);
                Undo.AddComponent<ArenaBoundsEnforcer>(arenaObject);

                var serialized = new SerializedObject(arena);
                serialized.FindProperty("juice").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ArenaBoundsJuice>(ArenaJuicePath);
                var backgroundPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BackgroundPrefabPath);
                if (backgroundPrefab != null)
                {
                    var background = (GameObject)PrefabUtility.InstantiatePrefab(backgroundPrefab, arenaObject.transform);
                    Undo.RegisterCreatedObjectUndo(background, "Create Arena");
                    serialized.FindProperty("background").objectReferenceValue =
                        background.GetComponentInChildren<CQC.Game.Background.SpaceBackground>(true);
                }

                serialized.ApplyModifiedProperties();
                root.Arena = arena;
            }

            Undo.RecordObject(arena, "Set Arena Radius");
            arena.Radius = radius;
            MarkDirty(arena);
            RaiseChanged();
            return arena;
        }

        /// <summary>
        /// Adds a starting spawner for <paramref name="playerId"/> (the next free id when 0), facing
        /// <paramref name="facing"/> or, by default, the arena centre.
        /// </summary>
        /// <summary>
        /// Adds a respawn point: a plain spawner ships respawn at (not tied to a player, any number allowed), facing
        /// <paramref name="facing"/> or the arena centre.
        /// </summary>
        public static ShipSpawner.ShipSpawner AddRespawnPoint(Vector2 position, Vector2? facing = null, TeamId team = TeamId.None)
        {
            LevelRoot root = EnsureLevelRoot();
            var existing = new List<ShipSpawner.ShipSpawner>();
            root.GetRespawnPoints(existing);

            var spawnerObject = new GameObject($"Respawn Point {existing.Count + 1}");
            Undo.RegisterCreatedObjectUndo(spawnerObject, "Add Respawn Point");
            Undo.SetTransformParent(spawnerObject.transform, Group(root, SpawnerGroup), "Add Respawn Point");
            spawnerObject.transform.SetPositionAndRotation(position, FacingRotation(root, position, facing));
            var spawner = Undo.AddComponent<ShipSpawner.ShipSpawner>(spawnerObject);
            WriteTeam(spawner, team);
            MarkDirty(spawnerObject);
            RaiseChanged();
            return spawner;
        }

        /// <summary>
        /// Makes <paramref name="spawner"/> (starting spawner or respawn point) a base for <paramref name="team"/> in team
        /// modes, or shared by every team with <see cref="TeamId.None"/>. Free-for-all modes ignore it.
        /// </summary>
        public static void SetSpawnerTeam(ShipSpawner.ShipSpawner spawner, TeamId team)
        {
            if (spawner == null)
                return;
            WriteTeam(spawner, team);
            MarkDirty(spawner.gameObject);
            RaiseChanged();
        }

        private static void WriteTeam(ShipSpawner.ShipSpawner spawner, TeamId team)
        {
            var serialized = new SerializedObject(spawner);
            serialized.FindProperty("team").enumValueIndex = (int)team;
            serialized.ApplyModifiedProperties();
        }

        private static Quaternion FacingRotation(LevelRoot root, Vector2 position, Vector2? facing)
        {
            Vector2 centre = root.Arena != null ? root.Arena.Center : Vector2.zero;
            Vector2 direction = facing ?? (centre - position);
            if (direction.sqrMagnitude < 1e-6f)
                direction = Vector2.up;
            return Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }

        /// <param name="team">Team modes: the team whose base this is. None = any team may start here.</param>
        public static StartingSpawner AddSpawner(Vector2 position, Vector2? facing = null, int playerId = 0,
            TeamId team = TeamId.None)
        {
            LevelRoot root = EnsureLevelRoot();
            var spawners = new List<StartingSpawner>();
            root.GetSpawners(spawners);
            if (playerId <= 0)
            {
                playerId = 1;
                while (spawners.Any(s => s.StartingId == playerId) && playerId < 8)
                    playerId++;
            }

            var spawnerObject = new GameObject($"Spawner P{playerId}");
            Undo.RegisterCreatedObjectUndo(spawnerObject, "Add Spawner");
            Undo.SetTransformParent(spawnerObject.transform, Group(root, SpawnerGroup), "Add Spawner");
            spawnerObject.transform.SetPositionAndRotation(position, FacingRotation(root, position, facing));

            var spawner = Undo.AddComponent<StartingSpawner>(spawnerObject);
            var serialized = new SerializedObject(spawner);
            serialized.FindProperty("startingSpawnerForPlayerId").intValue = Mathf.Clamp(playerId, 1, 8);
            serialized.ApplyModifiedProperties();
            WriteTeam(spawner, team);
            MarkDirty(spawnerObject);
            RaiseChanged();
            return spawner;
        }

        /// <summary>
        /// Places <paramref name="count"/> spawners evenly on a ring at <paramref name="ringFraction"/> of the arena
        /// radius, all facing the centre, replacing the existing ones. Handy for a fair first layout.
        /// </summary>
        public static List<StartingSpawner> LayOutSpawnersOnRing(int count, float ringFraction = 0.6f, float startAngle = 90f)
        {
            LevelRoot root = EnsureLevelRoot();
            var existing = new List<StartingSpawner>();
            root.GetSpawners(existing);
            foreach (StartingSpawner spawner in existing)
                Undo.DestroyObjectImmediate(spawner.gameObject);

            Vector2 centre = root.Arena != null ? root.Arena.Center : Vector2.zero;
            float radius = (root.Arena != null ? root.Arena.Radius : 30f) * Mathf.Clamp01(ringFraction);
            var placed = new List<StartingSpawner>();
            for (int i = 0; i < count; i++)
            {
                float angle = (startAngle + 360f * i / count) * Mathf.Deg2Rad;
                placed.Add(AddSpawner(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, null, i + 1));
            }

            return placed;
        }

        /// <summary>Adds a game-mode marker, e.g. the King of the Hill zone (<see cref="LevelMarkerRole.ObjectiveZone"/>).</summary>
        public static LevelMarker AddMarker(LevelMarkerRole role, Vector2 position, float radius = 6f, int index = 0)
        {
            LevelRoot root = EnsureLevelRoot();
            var markerObject = new GameObject(ObjectNames.NicifyVariableName(role.ToString()) + (index > 0 ? $" {index}" : string.Empty));
            Undo.RegisterCreatedObjectUndo(markerObject, "Add Marker");
            Undo.SetTransformParent(markerObject.transform, Group(root, MarkerGroup), "Add Marker");
            markerObject.transform.position = position;
            var marker = Undo.AddComponent<LevelMarker>(markerObject);
            marker.Role = role;
            marker.Radius = radius;
            marker.Index = index;
            MarkDirty(markerObject);
            RaiseChanged();
            return marker;
        }

        /// <summary>
        /// Adds a Capture the Flag base for <paramref name="team"/>: a <see cref="LevelMarkerRole.FlagBase"/> marker
        /// whose index is the team (1 = A, 2 = B). <paramref name="radius"/> is the capture radius.
        /// </summary>
        public static LevelMarker AddFlagBase(Vector2 position, TeamId team, float radius = 6f)
        {
            if (team == TeamId.None)
                throw new ArgumentException("A flag base needs team A or B.", nameof(team));
            LevelMarker marker = AddMarker(LevelMarkerRole.FlagBase, position, radius, (int)team);
            Undo.RecordObject(marker.gameObject, "Add Flag Base");
            marker.gameObject.name = $"Flag Base {team}";
            return marker;
        }

        /// <summary>
        /// Adds a King of the Hill zone: a <see cref="LevelMarkerRole.ObjectiveZone"/> marker numbered with the next
        /// free index (0, 1, 2…). <paramref name="radius"/> is the zone's scoring radius. Fixed hill selection uses the
        /// lowest-numbered hill.
        /// </summary>
        public static LevelMarker AddHill(Vector2 position, float radius = 8f)
        {
            LevelRoot root = EnsureLevelRoot();
            int index = NextFreeHillIndex(root);
            LevelMarker marker = AddMarker(LevelMarkerRole.ObjectiveZone, position, radius, index);
            Undo.RecordObject(marker.gameObject, "Add Hill");
            marker.gameObject.name = LevelMarker.MarkerLabel(LevelMarkerRole.ObjectiveZone, index);
            return marker;
        }

        /// <summary>The lowest Objective Zone index no hill under <paramref name="root"/> uses yet.</summary>
        public static int NextFreeHillIndex(LevelRoot root)
        {
            if (root == null)
                return 0;
            var hills = new List<LevelMarker>();
            root.GetMarkers(LevelMarkerRole.ObjectiveZone, hills, includeInactive: true);
            int index = 0;
            while (hills.Any(h => h.Index == index))
                index++;
            return index;
        }

        // ---------------------------------------------------------------- Validation, play, summary

        /// <summary>Checks the active scene's level. See <see cref="Validate(LevelRoot, MapVariant)"/>.</summary>
        public static LevelValidationReport Validate()
        {
            Scene scene = SceneManager.GetActiveScene();
            return Validate(FindLevelRoot(scene), FindMapVariant(scene.path), scene.name);
        }

        /// <summary>
        /// Checks a level: it has a root and an arena, enough spawners (inside the arena and clear of props), the
        /// markers its game modes need, baked and up-to-date props, and (for a map) an Addressables entry.
        /// </summary>
        public static LevelValidationReport Validate(LevelRoot root, MapVariant variant, string levelName = null)
        {
            var report = new LevelValidationReport(levelName ?? (root != null ? root.gameObject.scene.name : "?"));
            if (root == null)
            {
                report.Add(LevelIssueSeverity.Error, "No Level Root. Press 'Make Level' to create one and gather the level's objects.");
                return report;
            }

            ArenaBounds arena = root.Arena;
            if (arena == null)
                report.Add(LevelIssueSeverity.Error, "No arena. Add one so ships have a playable area.", root);

            var spawners = new List<StartingSpawner>();
            root.GetSpawners(spawners);
            int needed = variant != null && variant.Map != null ? variant.Map.MaxPlayers : 2;
            if (spawners.Count < needed)
                report.Add(LevelIssueSeverity.Error, $"{spawners.Count} spawners, needs {needed} (the map's most players).", root);
            foreach (IGrouping<int, StartingSpawner> duplicate in spawners.GroupBy(s => s.StartingId).Where(g => g.Count() > 1))
                report.Add(LevelIssueSeverity.Warning, $"{duplicate.Count()} spawners share player {duplicate.Key}.", duplicate.First());

            // A level with team bases should give both teams somewhere to start: their own base or a shared spawner.
            if (spawners.Any(s => s.Team != TeamId.None) && !spawners.Any(s => s.Team == TeamId.None))
            {
                foreach (TeamId team in new[] { TeamId.A, TeamId.B })
                {
                    if (!spawners.Any(s => s.Team == team))
                        report.Add(LevelIssueSeverity.Warning,
                            $"Team {team} has no starting spawner and there are no shared ones; it will start at the other team's base.", root);
                }
            }

            var props = new List<LevelProp>();
            root.GetProps(props);
            var respawnPoints = new List<ShipSpawner.ShipSpawner>();
            root.GetRespawnPoints(respawnPoints);
            foreach (ShipSpawner.ShipSpawner spawner in spawners.Concat(respawnPoints))
            {
                if (arena != null && !arena.Contains(spawner.Position))
                    report.Add(LevelIssueSeverity.Error, $"{spawner.name} is outside the arena.", spawner);
                LevelProp blocking = props.FirstOrDefault(p => p.Behaviour.IsSolid &&
                    ((Vector2)p.transform.position - spawner.Position).magnitude < FootprintRadius(p) + spawner.OccupiedRadius);
                if (blocking != null)
                    report.Add(LevelIssueSeverity.Warning, $"{spawner.name} overlaps {blocking.name}; ships would spawn inside it.", spawner);
            }

            bool flagBasesRequired = false;
            bool hillsRequired = false;
            if (variant != null)
            {
                foreach (GameModeDescription mode in ModesUsing(variant))
                {
                    foreach (LevelMarkerRole role in mode.RequiredMarkerRoles)
                    {
                        if (role == LevelMarkerRole.FlagBase)
                            flagBasesRequired = true;
                        if (role == LevelMarkerRole.ObjectiveZone)
                            hillsRequired = true;
                        if (root.FindMarker(role) == null)
                            report.Add(LevelIssueSeverity.Error,
                                $"{mode.name} needs a {ObjectNames.NicifyVariableName(role.ToString())} marker.", root);
                    }
                }

                if (!IsInLevelsGroup(variant.Scene?.Path))
                    report.Add(LevelIssueSeverity.Error, $"The scene is not in the Addressables '{LevelsAddressablesGroup}' group, so builds can't load it.", root);
            }
            else
            {
                report.Add(LevelIssueSeverity.Info, "No Map Variant points at this scene yet, so it can't be picked in menus.", root);
            }

            ValidateFlagBases(root, spawners, flagBasesRequired, report);
            ValidateHills(root, spawners.Concat(respawnPoints).ToList(), props, hillsRequired, report);

            int placeholders = 0;
            int outsideCount = 0;
            LevelProp firstOutside = null;
            var stalePrefabs = new HashSet<LevelProp>(); // one check per prefab, not per placed copy
            var checkedPrefabs = new HashSet<LevelProp>();
            foreach (LevelProp prop in props)
            {
                LevelProp prefab = PrefabOf(prop);
                if (prefab == null)
                    report.Add(LevelIssueSeverity.Warning, $"{prop.name} isn't an instance of a prop prefab, so prefab edits won't reach it.", prop);
                else if (checkedPrefabs.Add(prefab) && PropBaker.IsStale(prefab))
                    stalePrefabs.Add(prefab);
                if (PropBaker.IsPlaceholder(prop))
                    placeholders++;
                if (arena != null && !arena.Contains(prop.transform.position))
                {
                    outsideCount++;
                    firstOutside ??= prop;
                }
            }

            if (outsideCount > 0)
                report.Add(LevelIssueSeverity.Warning, $"Some objects are outside the arena ({outsideCount}).", firstOutside);

            foreach (LevelProp prefab in stalePrefabs)
                report.Add(LevelIssueSeverity.Error, $"{prefab.name}'s maps are out of date with its art. Press 'Bake Stale'.", prefab);
            if (placeholders > 0)
                report.Add(LevelIssueSeverity.Info, $"{placeholders} props still use placeholder art.", root);

            return report;
        }

        /// <summary>
        /// Capture the Flag needs exactly one Flag Base for team A and one for team B. Problems are errors when a mode
        /// using the map needs flag bases, and warnings when the level just has some. Also warns when a base sits nearer
        /// the other team's spawners than its own.
        /// </summary>
        private static void ValidateFlagBases(LevelRoot root, List<StartingSpawner> spawners, bool required, LevelValidationReport report)
        {
            var bases = new List<LevelMarker>();
            root.GetMarkers(LevelMarkerRole.FlagBase, bases);
            if (!required && bases.Count == 0)
                return;

            LevelIssueSeverity severity = required ? LevelIssueSeverity.Error : LevelIssueSeverity.Warning;
            foreach (LevelMarker marker in bases.Where(m => m.Index is not ((int)TeamId.A or (int)TeamId.B)))
                report.Add(severity, $"{marker.name} has no team. Set its Team to A or B.", marker);

            foreach (TeamId team in new[] { TeamId.A, TeamId.B })
            {
                LevelMarker[] own = bases.Where(m => m.Index == (int)team).ToArray();
                if (own.Length == 0)
                    report.Add(severity, $"No Flag Base for team {team}. Capture the Flag needs one per team.", root);
                else if (own.Length > 1)
                    report.Add(severity, $"{own.Length} Flag Bases for team {team}. Capture the Flag needs exactly one.", own[1]);
            }

            ArenaBounds arena = root.Arena;
            foreach (LevelMarker marker in bases)
            {
                if (arena != null && !arena.Contains(marker.Position))
                    report.Add(severity, $"{marker.name} is outside the arena.", marker);

                var team = (TeamId)marker.Index;
                TeamId other = team == TeamId.A ? TeamId.B : TeamId.A;
                if (team is not (TeamId.A or TeamId.B) || !TryTeamSpawnCentre(spawners, team, out Vector2 ownCentre) ||
                    !TryTeamSpawnCentre(spawners, other, out Vector2 otherCentre))
                    continue;
                if ((marker.Position - ownCentre).sqrMagnitude > (marker.Position - otherCentre).sqrMagnitude)
                    report.Add(LevelIssueSeverity.Warning,
                        $"{marker.name} is nearer team {other}'s spawners than team {team}'s. Move it towards its own team's start.", marker);
            }
        }

        /// <summary>
        /// King of the Hill hills (Objective Zone markers). Errors when a mode using the map needs hills (warnings when
        /// the level just has some): at least one hill, unique numbers, each fully inside the arena. Always warnings:
        /// fewer than two hills (Random selection can't move), hills overlapping each other or a spawner, and a solid
        /// static prop on a hill's centre.
        /// </summary>
        public static void ValidateHills(LevelRoot root, IReadOnlyList<ShipSpawner.ShipSpawner> spawners, IReadOnlyList<LevelProp> props,
            bool required, LevelValidationReport report)
        {
            var hills = new List<LevelMarker>();
            root.GetMarkers(LevelMarkerRole.ObjectiveZone, hills);
            if (!required && hills.Count == 0)
                return;

            LevelIssueSeverity severity = required ? LevelIssueSeverity.Error : LevelIssueSeverity.Warning;
            if (hills.Count == 0)
            {
                report.Add(severity, "No hills. King of the Hill needs at least one (Objectives tab, or AddHill).", root);
                return;
            }

            foreach (IGrouping<int, LevelMarker> duplicate in hills.GroupBy(h => h.Index).Where(g => g.Count() > 1))
                report.Add(severity, $"{duplicate.Count()} hills share number {duplicate.Key + 1}. Each hill needs its own.", duplicate.ElementAt(1));

            ArenaBounds arena = root.Arena;
            foreach (LevelMarker hill in hills)
            {
                if (arena != null && Vector2.Distance(hill.Position, arena.Center) + hill.Radius > arena.Radius)
                    report.Add(severity, $"{hill.name} isn't fully inside the arena.", hill);
            }

            if (hills.Count < 2)
                report.Add(LevelIssueSeverity.Warning, "Only one hill, so Random hill selection can't move it. Add more hills.", hills[0]);

            for (int i = 0; i < hills.Count; i++)
            {
                for (int j = i + 1; j < hills.Count; j++)
                {
                    if (Vector2.Distance(hills[i].Position, hills[j].Position) < hills[i].Radius + hills[j].Radius)
                        report.Add(LevelIssueSeverity.Warning, $"{hills[i].name} overlaps {hills[j].name}.", hills[j]);
                }
            }

            foreach (LevelMarker hill in hills)
            {
                if (spawners != null)
                {
                    ShipSpawner.ShipSpawner inside = spawners.FirstOrDefault(s => s != null && hill.Contains(s.Position));
                    if (inside != null)
                        report.Add(LevelIssueSeverity.Warning, $"{hill.name} overlaps {inside.name}; ships would spawn on the hill.", hill);
                }

                if (props != null)
                {
                    LevelProp blocking = props.FirstOrDefault(p => p != null && p.Behaviour.body == CQC.Game.Props.PropBody.Static &&
                        ((Vector2)p.transform.position - hill.Position).magnitude < FootprintRadius(p));
                    if (blocking != null)
                        report.Add(LevelIssueSeverity.Warning, $"{blocking.name} blocks the centre of {hill.name}.", hill);
                }
            }
        }

        private static bool TryTeamSpawnCentre(List<StartingSpawner> spawners, TeamId team, out Vector2 centre)
        {
            centre = Vector2.zero;
            int count = 0;
            foreach (StartingSpawner spawner in spawners)
            {
                if (spawner.Team != team)
                    continue;
                centre += spawner.Position;
                count++;
            }

            if (count == 0)
                return false;
            centre /= count;
            return true;
        }

        /// <summary>Opens <paramref name="variant"/>'s scene if needed, validates it and closes it again.</summary>
        public static LevelValidationReport ValidateMap(MapVariant variant)
        {
            string path = variant.Scene?.Path;
            if (string.IsNullOrEmpty(path))
            {
                var missing = new LevelValidationReport(variant.name);
                missing.Add(LevelIssueSeverity.Error, "The map variant has no scene.", variant);
                return missing;
            }

            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                return Validate(FindLevelRoot(scene), variant, $"{variant.name} ({scene.name})");
            }
            finally
            {
                if (opened)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>
        /// Saves open scenes, then plays the active level with <paramref name="humans"/> players and
        /// <paramref name="bots"/> bots, in <paramref name="mode"/> if it supports the map. False if the scene isn't a map.
        /// </summary>
        public static bool PlayLevel(int humans = 1, int bots = LevelPlayLauncher.DefaultBotCount, GameModeDescription mode = null)
        {
            string path = SceneManager.GetActiveScene().path;
            if (!LevelPlayLauncher.CanPlay(path))
                return false;
            EditorSceneManager.SaveOpenScenes();
            return LevelPlayLauncher.Play(path, humans, bots, mode);
        }

        /// <summary>
        /// Draws the active level's map-select preview (480×270, palette colours, from the real layout) and sets it on
        /// its map variant. Returns the asset path, or null when the scene has no level root or map variant.
        /// </summary>
        public static string GeneratePreview()
        {
            Scene scene = SceneManager.GetActiveScene();
            LevelRoot root = FindLevelRoot(scene);
            MapVariant variant = FindMapVariant(scene.path);
            if (root == null || variant == null)
                return null;

            Sprite sprite = LevelPreviewRenderer.RenderToAsset(root, variant);
            RaiseChanged();
            return sprite != null ? AssetDatabase.GetAssetPath(sprite) : null;
        }

        /// <summary>
        /// Sets the area the map preview shows: <paramref name="centre"/> and <paramref name="width"/> in world units,
        /// height 16:9 of the width. A width of 0 goes back to framing the arena. Undoable.
        /// </summary>
        public static void SetPreviewArea(Vector2 centre, float width)
        {
            LevelRoot root = CurrentLevel;
            if (root == null)
                return;

            var serialized = new SerializedObject(root);
            serialized.FindProperty("previewCentre").vector2Value = centre;
            serialized.FindProperty("previewWidth").floatValue = Mathf.Max(0f, width);
            serialized.ApplyModifiedProperties();
        }

        /// <summary>A plain-text overview of the active level for agents and logs: arena, spawners, markers, props and issues.</summary>
        public static string Describe()
        {
            LevelRoot root = CurrentLevel;
            var text = new StringBuilder();
            Scene scene = SceneManager.GetActiveScene();
            text.AppendLine($"Scene: {scene.path}");
            if (root == null)
                return text.AppendLine("No Level Root.").ToString();

            ArenaBounds arena = root.Arena;
            text.AppendLine(arena != null ? $"Arena: centre {arena.Center}, radius {arena.Radius:0.#}" : "Arena: none");
            var spawners = new List<StartingSpawner>();
            root.GetSpawners(spawners);
            text.AppendLine($"Spawners ({spawners.Count}): " + string.Join(", ", spawners.Select(s => $"P{s.StartingId} {s.Position}")));
            var markers = new List<LevelMarker>();
            root.GetMarkers(markers);
            text.AppendLine($"Markers ({markers.Count}): " + string.Join(", ", markers.Select(m => $"{m.Role}#{m.Index} {m.Position} r{m.Radius:0.#}")));
            var props = new List<LevelProp>();
            root.GetProps(props);
            text.AppendLine($"Props ({props.Count}): " + string.Join(", ",
                props.GroupBy(p => PrefabOf(p) != null ? PrefabOf(p).name : p.name).Select(g => $"{g.Key} x{g.Count()}")));
            text.Append(Validate());
            return text.ToString();
        }

        // ---------------------------------------------------------------- Lookups

        public static List<MapVariant> GetMapVariants() =>
            AssetDatabase.FindAssets($"t:{nameof(MapVariant)}")
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapVariant>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(v => v != null).ToList();

        /// <summary>The map variant whose scene is <paramref name="scenePath"/>, or null.</summary>
        public static MapVariant FindMapVariant(string scenePath) =>
            string.IsNullOrEmpty(scenePath) ? null : GetMapVariants().FirstOrDefault(v => v.Scene?.Path == scenePath);

        /// <summary>Game modes that list <paramref name="variant"/> as a playable map.</summary>
        public static List<GameModeDescription> ModesUsing(MapVariant variant) =>
            AssetDatabase.FindAssets($"t:{nameof(GameModeDescription)}")
                .Select(guid => AssetDatabase.LoadAssetAtPath<GameModeDescription>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(m => m != null && m.GetSupportedMapVariants().Contains(variant)).ToList();

        public static bool IsInLevelsGroup(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath) || AddressableAssetSettingsDefaultObject.Settings == null)
                return false;
            var entry = AddressableAssetSettingsDefaultObject.Settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(scenePath));
            return entry != null && entry.parentGroup != null && entry.parentGroup.Name == LevelsAddressablesGroup;
        }

        /// <summary>Half the width of a placed prop's art, in world units.</summary>
        public static float FootprintRadius(LevelProp prop)
        {
            Sprite sprite = prop.Sprite;
            float scale = Mathf.Abs(prop.transform.lossyScale.x);
            return sprite != null ? Mathf.Max(sprite.bounds.extents.x, sprite.bounds.extents.y) * scale : 0.5f;
        }

        public static PropCategory ParseCategory(string folder)
        {
            string trimmed = folder.Replace(" ", string.Empty);
            if (Enum.TryParse(trimmed, true, out PropCategory category))
                return category;
            if (trimmed.EndsWith("s", StringComparison.OrdinalIgnoreCase) &&
                Enum.TryParse(trimmed.Substring(0, trimmed.Length - 1), true, out category))
                return category;
            return PropCategory.Other;
        }

        /// <summary>Splits <c>RockLarge_03</c> into <c>RockLarge</c> and 3 (index 0 when there is no number).</summary>
        public static void ParseArtName(string fileName, out string name, out int index)
        {
            Match match = s_ArtName.Match(fileName);
            name = match.Groups["name"].Value;
            index = match.Groups["index"].Success ? int.Parse(match.Groups["index"].Value) : 0;
        }

        // ---------------------------------------------------------------- Helpers

        private static Transform Group(LevelRoot root, string name)
        {
            Transform group = root.transform.Find(name);
            if (group != null)
                return group;

            var groupObject = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(groupObject, "Create Group");
            Undo.SetTransformParent(groupObject.transform, root.transform, "Create Group");
            groupObject.transform.localPosition = Vector3.zero;
            return groupObject.transform;
        }

        private static void MarkDirty(Object target)
        {
            GameObject gameObject = target as GameObject ?? (target as Component)?.gameObject;
            if (gameObject != null && gameObject.scene.IsValid() && !Application.isPlaying)
                EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }

        private static void RaiseChanged() => Changed?.Invoke();
    }
}
