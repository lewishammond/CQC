using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CQC.Game.Maps;
using CQC.Game.Props;
using CQC.Game.ShipSpawner;
using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace CQC.Game.Levels.Editor
{
    // Props: a prop is any prefab with a LevelProp on its root. The level editor lists, places and scatters them and
    // bakes their art; everything else about a prop is edited on its prefab like any other prefab.
    public static partial class LevelEditorApi
    {
        private static List<LevelProp> s_PropCache;

        // ---------------------------------------------------------------- Prop prefabs

        /// <summary>Every prop prefab in the project, optionally only one category or names containing <paramref name="search"/>.</summary>
        public static List<LevelProp> GetProps(PropCategory? category = null, string search = null)
        {
            s_PropCache ??= LoadAllProps();
            s_PropCache.RemoveAll(p => p == null);
            return s_PropCache
                .Where(p => !category.HasValue || p.Category == category.Value)
                .Where(p => string.IsNullOrWhiteSpace(search) || p.name.IndexOf(search.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();
        }

        /// <summary>Forgets the cached prop list; the art importer calls this when prefabs change.</summary>
        public static void InvalidatePropCache() => s_PropCache = null;

        private static List<LevelProp> LoadAllProps()
        {
            var props = new List<LevelProp>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (prefab != null && prefab.TryGetComponent(out LevelProp prop))
                    props.Add(prop);
            }

            props.Sort((a, b) => a.Category != b.Category ? a.Category.CompareTo(b.Category) : string.CompareOrdinal(a.name, b.name));
            return props;
        }

        /// <summary>The prop prefab with this name, or null.</summary>
        public static LevelProp FindProp(string name) =>
            GetProps().FirstOrDefault(p => p.name.Equals(name, StringComparison.OrdinalIgnoreCase));

        /// <summary>The name a prop's looks share: <c>RockLarge_02</c> → <c>RockLarge</c>.</summary>
        public static string LookGroup(LevelProp prop)
        {
            ParseArtName(prop.name, out string name, out _);
            return name;
        }

        /// <summary>Every look of <paramref name="prop"/>: the prefabs in its folder named after the same prop.</summary>
        public static List<LevelProp> GetLooks(LevelProp prop)
        {
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(prop));
            string group = LookGroup(prop);
            List<LevelProp> looks = GetProps(prop.Category)
                .Where(p => LookGroup(p) == group && Path.GetDirectoryName(AssetDatabase.GetAssetPath(p)) == folder)
                .ToList();
            return looks.Count > 0 ? looks : new List<LevelProp> { prop };
        }

        /// <summary>
        /// Makes a prop prefab drawn as a placeholder: a generated pixel sprite in
        /// <c>Assets/Art/Props/_Placeholders</c>, with the category's components. Drop real art named after it to replace
        /// the placeholder. Returns the existing prefab if the name is taken.
        /// </summary>
        public static LevelProp CreatePlaceholderProp(string name, PropCategory category, PlaceholderSpec? spec = null)
        {
            LevelProp existing = FindProp(name);
            if (existing != null)
                return existing;

            Sprite sprite = PropBaker.DrawPlaceholder(name, spec ?? PropCategoryDefaults.Placeholder(category));
            LevelProp prop = PropBaker.CreatePrefab(name, category, sprite);
            InvalidatePropCache();
            RaiseChanged();
            return prop;
        }

        /// <summary>
        /// Uses a PNG under <c>Assets/Art/Props/&lt;Category&gt;/</c>: re-bakes the prefabs that show it; otherwise
        /// replaces the placeholder of the prop it is named after (<c>RockLarge_01</c> → <c>RockLarge</c>), adds it as a
        /// new look (a Prefab Variant) of that prop, or makes a new prop prefab. The art importer calls this on save.
        /// </summary>
        public static LevelProp ImportArt(string artPath)
        {
            artPath = artPath.Replace('\\', '/');
            if (!PropArtPostprocessor.IsPropArt(artPath))
            {
                Debug.LogWarning($"Level Editor: '{artPath}' is not prop art. Save PNGs under {PropBaker.ArtRoot}/<Category>/.");
                return null;
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(artPath);
            if (sprite == null)
            {
                PropBaker.ConfigureArt(artPath, null);
                sprite = AssetDatabase.LoadAssetAtPath<Sprite>(artPath);
            }

            List<LevelProp> users = GetProps().Where(p => p.Sprite == sprite).ToList();
            if (users.Count > 0)
            {
                foreach (LevelProp user in users)
                    PropBaker.Bake(user);
                RaiseChanged();
                return users[0];
            }

            PropCategory category = ParseCategory(artPath.Substring(PropBaker.ArtRoot.Length + 1).Split('/')[0]);
            ParseArtName(Path.GetFileNameWithoutExtension(artPath), out string group, out _);
            LevelProp groupBase = GetProps(category).FirstOrDefault(p => LookGroup(p) == group);

            LevelProp result;
            if (groupBase != null && PropBaker.IsPlaceholder(groupBase))
                result = ReplaceArt(groupBase, sprite);
            else if (groupBase != null)
                result = PropBaker.CreateLook(GetLooks(groupBase)[0], sprite, Path.GetFileNameWithoutExtension(artPath));
            else
                result = PropBaker.CreatePrefab(Path.GetFileNameWithoutExtension(artPath), category, sprite);

            InvalidatePropCache();
            RaiseChanged();
            return result;
        }

        /// <summary>
        /// Shows <paramref name="sprite"/> on <paramref name="prefab"/> and re-bakes it (collider too, unless it is a
        /// custom one). A placeholder sprite nothing uses any more is deleted with its maps.
        /// </summary>
        public static LevelProp ReplaceArt(LevelProp prefab, Sprite sprite)
        {
            Sprite old = prefab.Sprite;
            PropBaker.SetSprite(prefab, sprite);
            if (old != null && PropBaker.IsPlaceholderSprite(old) && GetProps().All(p => p.Sprite != old))
                PropBaker.DeleteArt(old);
            RaiseChanged();
            return prefab;
        }

        /// <summary>Adds a LevelProp to <paramref name="prefab"/> so it shows in the palette, and bakes it.</summary>
        public static LevelProp MakeProp(GameObject prefab, PropCategory category = PropCategory.Other)
        {
            LevelProp prop = PropBaker.AddLevelProp(prefab, category);
            InvalidatePropCache();
            RaiseChanged();
            return prop;
        }

        /// <summary>Re-bakes a prop prefab's maps, mass and collider (only when stale unless <paramref name="force"/>).</summary>
        public static void Bake(LevelProp prefab, bool force = false)
        {
            PropBaker.Bake(prefab, force);
            RaiseChanged();
        }

        /// <summary>Re-bakes every stale prop prefab. Returns how many were baked.</summary>
        public static int BakeAllStale()
        {
            int baked = 0;
            foreach (LevelProp prefab in GetProps())
            {
                if (!PropBaker.IsStale(prefab))
                    continue;
                PropBaker.Bake(prefab);
                baked++;
            }

            RaiseChanged();
            return baked;
        }

        /// <summary>Sets the generated height map's shape on every look of <paramref name="prefab"/> and re-bakes them.</summary>
        public static void SetHeightMap(LevelProp prefab, float roundness, float bumps)
        {
            foreach (LevelProp look in GetLooks(prefab))
                PropBaker.SetHeightSettings(look, roundness, bumps);
            RaiseChanged();
        }

        // ---------------------------------------------------------------- Props in the level

        /// <summary>The prefab a placed prop is an instance of, or null.</summary>
        public static LevelProp PrefabOf(LevelProp placed)
        {
            if (PrefabUtility.IsPartOfPrefabAsset(placed))
                return placed;
            var source = PrefabUtility.GetCorrespondingObjectFromSource(placed.gameObject);
            return source != null ? source.GetComponent<LevelProp>() : null;
        }

        /// <summary>
        /// Places an instance of <paramref name="prefab"/>. <paramref name="look"/> -1 picks one of its looks at random;
        /// <paramref name="flip"/> null flips at random. <paramref name="keyColour"/> colours the key (magenta) pixels.
        /// </summary>
        public static LevelProp PlaceProp(LevelProp prefab, Vector2 position, float rotationDegrees = 0f,
            int look = -1, bool? flip = null, Color? keyColour = null, Transform parent = null)
        {
            if (prefab == null)
                throw new ArgumentNullException(nameof(prefab));

            var random = new Random(Environment.TickCount ^ position.GetHashCode());
            List<LevelProp> looks = GetLooks(prefab);
            LevelProp chosen = look < 0 ? (looks.Count > 1 ? looks[random.Next(looks.Count)] : prefab) : looks[((look % looks.Count) + looks.Count) % looks.Count];
            if (PropBaker.IsStale(chosen))
                PropBaker.Bake(chosen);

            LevelRoot root = EnsureLevelRoot();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(chosen.gameObject, root.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(instance, "Place Prop");
            Undo.SetTransformParent(instance.transform, parent != null ? parent : Group(root, PropGroup), "Place Prop");
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, rotationDegrees));

            var placed = instance.GetComponent<LevelProp>();
            placed.SetPlacement(flip ?? random.Next(2) == 0, keyColour ?? chosen.KeyColour);
            MarkDirty(instance);
            RaiseChanged();
            return placed;
        }

        /// <summary>Swaps a placed prop for another look of the same prop (<paramref name="step"/> forward or back), keeping its overrides.</summary>
        public static LevelProp ChangeLook(LevelProp placed, int step)
        {
            LevelProp prefab = PrefabOf(placed);
            if (prefab == null)
                return placed;
            List<LevelProp> looks = GetLooks(prefab);
            int index = looks.IndexOf(prefab);
            LevelProp next = looks[(((index + step) % looks.Count) + looks.Count) % looks.Count];
            if (next == prefab)
                return placed;

            PrefabUtility.ReplacePrefabAssetOfPrefabInstance(placed.gameObject, next.gameObject, InteractionMode.UserAction);
            MarkDirty(placed);
            RaiseChanged();
            return placed;
        }

        /// <summary>Sets the key colour (e.g. a gate's team) of placed props.</summary>
        public static void SetKeyColour(LevelProp placed, Color colour)
        {
            Undo.RecordObjects(new Object[] { placed, placed.GetComponent<SpriteRenderer>() }, "Change Key Colour");
            placed.SetPlacement(placed.Flip, colour);
            PrefabUtility.RecordPrefabInstancePropertyModifications(placed);
            MarkDirty(placed);
            RaiseChanged();
        }

        /// <summary>Mirrors a placed prop left to right, or back.</summary>
        public static void SetFlip(LevelProp placed, bool flip)
        {
            var spriteRenderer = placed.GetComponent<SpriteRenderer>();
            Undo.RecordObjects(new Object[] { placed, spriteRenderer }, "Flip Prop");
            placed.SetPlacement(flip, placed.KeyColour);
            PrefabUtility.RecordPrefabInstancePropertyModifications(placed);
            PrefabUtility.RecordPrefabInstancePropertyModifications(spriteRenderer);
            MarkDirty(placed);
            RaiseChanged();
        }

        /// <summary>
        /// Scatters props from <paramref name="prefabs"/> (and their other looks) inside a circle until
        /// <paramref name="density"/> of it is covered, without overlapping other props or crowding spawners and
        /// markers. Only props between <paramref name="minShips"/> and <paramref name="maxShips"/> wide are used (all of
        /// them if none fit). The same seed gives the same layout. Returns the placed props.
        /// </summary>
        public static List<LevelProp> Scatter(IReadOnlyList<LevelProp> prefabs, Vector2 centre, float radius,
            float density = 0.2f, float minShips = 0.5f, float maxShips = 3f, int seed = 1, float keepClearShips = 2f,
            Transform parent = null)
        {
            var placed = new List<LevelProp>();
            if (prefabs == null || prefabs.Count == 0)
                return placed;

            List<LevelProp> all = prefabs.Where(p => p != null).SelectMany(GetLooks).Distinct().ToList();
            List<LevelProp> pool = all.Where(p => SizeInShips(p) >= minShips - 1e-3f && SizeInShips(p) <= maxShips + 1e-3f).ToList();
            if (pool.Count == 0)
                pool = all;

            LevelRoot root = EnsureLevelRoot();
            var occupied = new List<(Vector2 centre, float radius)>();
            var props = new List<LevelProp>();
            root.GetProps(props);
            foreach (LevelProp prop in props)
                occupied.Add((prop.transform.position, FootprintRadius(prop)));

            float keepClear = keepClearShips * PropUnits.ShipSize;
            var spawners = new List<StartingSpawner>();
            root.GetSpawners(spawners);
            foreach (StartingSpawner spawner in spawners)
                occupied.Add((spawner.Position, keepClear));
            var markers = new List<LevelMarker>();
            root.GetMarkers(markers);
            foreach (LevelMarker marker in markers)
                occupied.Add((marker.Position, keepClear + marker.Radius)); // keep the whole zone clear, not just its centre

            var random = new Random(seed);
            float target = Mathf.Clamp01(density) * Mathf.PI * radius * radius;
            float covered = 0f;
            for (int attempt = 0; attempt < 600 && covered < target; attempt++)
            {
                LevelProp prefab = pool[random.Next(pool.Count)];
                float footprint = PropUnits.ShipsToUnits(SizeInShips(prefab)) * 0.5f;
                float distance = Mathf.Sqrt((float)random.NextDouble()) * Mathf.Max(0f, radius - footprint);
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                Vector2 position = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                if (occupied.Any(o => (o.centre - position).magnitude < o.radius + footprint + PropGap))
                    continue;

                LevelProp prop = PlaceProp(prefab, position, (float)random.NextDouble() * 360f,
                    GetLooks(prefab).IndexOf(prefab), random.Next(2) == 0, null, parent);
                placed.Add(prop);
                occupied.Add((position, footprint));
                covered += Mathf.PI * footprint * footprint;
            }

            return placed;
        }

        /// <summary>Width of a prop prefab's art in ships.</summary>
        public static float SizeInShips(LevelProp prop)
        {
            Sprite sprite = prop.Sprite;
            return sprite != null ? PropUnits.UnitsToShips(sprite.rect.width / sprite.pixelsPerUnit * Mathf.Abs(prop.transform.localScale.x)) : 1f;
        }

        /// <summary>Replaces an <see cref="AsteroidField"/>'s props with a fresh scatter from its settings.</summary>
        public static List<LevelProp> BakeField(AsteroidField field)
        {
            ClearField(field);
            return Scatter(field.Props, field.Centre, field.Radius, field.Density, field.MinSizeInShips,
                field.MaxSizeInShips, field.Seed, field.KeepClearShips, field.transform);
        }

        /// <summary>Deletes the props an <see cref="AsteroidField"/> placed.</summary>
        public static void ClearField(AsteroidField field)
        {
            foreach (LevelProp prop in field.GetComponentsInChildren<LevelProp>(true))
                Undo.DestroyObjectImmediate(prop.gameObject);
            RaiseChanged();
        }

        /// <summary>Adds an asteroid field to the level; bake it to fill it.</summary>
        public static AsteroidField AddField(Vector2 centre, float radius, IEnumerable<LevelProp> prefabs)
        {
            LevelRoot root = EnsureLevelRoot();
            var fieldObject = new GameObject("Asteroid Field");
            Undo.RegisterCreatedObjectUndo(fieldObject, "Add Asteroid Field");
            Undo.SetTransformParent(fieldObject.transform, Group(root, PropGroup), "Add Asteroid Field");
            fieldObject.transform.position = centre;
            var field = Undo.AddComponent<AsteroidField>(fieldObject);
            field.Radius = radius;
            field.Props.AddRange(prefabs);
            MarkDirty(fieldObject);
            RaiseChanged();
            return field;
        }

        /// <summary>Deletes props whose centre is within <paramref name="radius"/> of <paramref name="centre"/>. Returns how many.</summary>
        public static int EraseProps(Vector2 centre, float radius)
        {
            LevelRoot root = CurrentLevel;
            if (root == null)
                return 0;

            var props = new List<LevelProp>();
            root.GetProps(props);
            int erased = 0;
            foreach (LevelProp prop in props)
            {
                if (((Vector2)prop.transform.position - centre).magnitude > radius + FootprintRadius(prop) * 0.5f)
                    continue;
                Undo.DestroyObjectImmediate(prop.gameObject);
                erased++;
            }

            if (erased > 0)
                RaiseChanged();
            return erased;
        }

        /// <summary>The placed prop under <paramref name="point"/>, or null.</summary>
        public static LevelProp PropAt(Vector2 point)
        {
            LevelRoot root = CurrentLevel;
            if (root == null)
                return null;

            var props = new List<LevelProp>();
            root.GetProps(props);
            LevelProp best = null;
            float bestDistance = float.MaxValue;
            foreach (LevelProp prop in props)
            {
                float distance = ((Vector2)prop.transform.position - point).magnitude;
                if (distance < FootprintRadius(prop) && distance < bestDistance)
                {
                    best = prop;
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>Default team colours for key-coloured props.</summary>
        public static readonly Color[] KeyColours =
        {
            Superficial35Palette.Blue, Superficial35Palette.Red, Superficial35Palette.Green,
            Superficial35Palette.Gold, Superficial35Palette.Petal, Superficial35Palette.White,
        };
    }
}
