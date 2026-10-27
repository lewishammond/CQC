using System.Collections.Generic;
using CQC.Game.Arena;
using CQC.Game.Loading;
using CQC.Game.Maps;
using CQC.Game.Props;
using CQC.Game.ShipSpawner;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Levels
{
    /// <summary>
    /// The top object of a level scene. Everything the level is made of sits under it: the arena, the starting
    /// spawners, markers and props. Game modes ask it for markers; the Level Editor and level tests read it to check
    /// the level. When the match loads it scales the level to the number of ships.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("CQC/Level/Level Root")]
    [AutoStaticsCleanup]
    public partial class LevelRoot : MonoBehaviour, IRequiresCombatantCountSetup
    {
        /// <summary>Half the height one player sees full-screen at default zoom (PlayerCinemachineCamera: FOV 38.2 at 29.4).</summary>
        public const float DefaultPlayerViewHalfHeight = 10.2f;

        /// <summary>Width of one ship (Aries is 128 px at 100 PPU). Level tools measure sizes in ships.</summary>
        public const float ShipSize = PropUnits.ShipSize;

        private static readonly List<LevelRoot> s_Active = new();

        [SerializeField, Tooltip("This level's arena. Found under this object when empty.")]
        private ArenaBounds arena;

        [Header("Player Count")]
        [SerializeField, Tooltip("Grow the arena with the number of ships.")]
        private bool scaleArenaWithPlayers;
        [SerializeField, Min(1f), Tooltip("Arena radius with 2 ships.")]
        private float arenaRadiusAtTwo = 40f;
        [SerializeField, Min(1f), Tooltip("Arena radius with 8 ships.")]
        private float arenaRadiusAtEight = 70f;

        [Header("Editor Overlays")]
        [SerializeField, Min(1f), Tooltip("Half the height of one player's full-screen view, for the view-size overlay.")]
        private float playerViewHalfHeight = DefaultPlayerViewHalfHeight;
        [SerializeField, Tooltip("Show one player's view around each spawner and the selection in the Scene view.")]
        private bool showViewOverlay = true;

        [Header("Map Preview")]
        [SerializeField, Tooltip("Centre of the area the map-select picture shows, in world units.")]
        private Vector2 previewCentre;
        [SerializeField, Min(0f), Tooltip("Width of that area in world units; its height follows the picture's 16:9 shape. 0 frames the arena.")]
        private float previewWidth;

        /// <summary>The level roots in loaded scenes; normally just one.</summary>
        public static IReadOnlyList<LevelRoot> Active => s_Active;

        /// <summary>The level being played, or null when no level scene is loaded.</summary>
        public static LevelRoot Current => s_Active.Count > 0 ? s_Active[0] : null;

        public ArenaBounds Arena
        {
            get
            {
                if (arena == null)
                    arena = GetComponentInChildren<ArenaBounds>(true);
                return arena;
            }
            set => arena = value;
        }

        public float PlayerViewHalfHeight => playerViewHalfHeight;
        public bool ShowViewOverlay => showViewOverlay;

        private void OnEnable()
        {
            if (!s_Active.Contains(this))
                s_Active.Add(this);
        }

        private void OnDisable()
        {
            s_Active.Remove(this);
        }

        /// <summary>Starting spawners under this level, including ones a <see cref="PlayerCountGate"/> turned off.</summary>
        public void GetSpawners(List<StartingSpawner> results, bool includeInactive = true)
        {
            results.Clear();
            GetComponentsInChildren(includeInactive, results);
        }

        /// <summary>
        /// Extra spawners ships respawn at (plain <see cref="ShipSpawner.ShipSpawner"/>s, not starting ones). There can
        /// be any number; respawns also use the starting spawners.
        /// </summary>
        public void GetRespawnPoints(List<ShipSpawner.ShipSpawner> results, bool includeInactive = true)
        {
            results.Clear();
            GetComponentsInChildren(includeInactive, results);
            results.RemoveAll(spawner => spawner is StartingSpawner);
        }

        /// <summary>Markers with <paramref name="role"/>, ordered by index.</summary>
        public void GetMarkers(LevelMarkerRole role, List<LevelMarker> results, bool includeInactive = false)
        {
            results.Clear();
            GetComponentsInChildren(includeInactive, results);
            results.RemoveAll(marker => marker.Role != role);
            results.Sort((a, b) => a.Index.CompareTo(b.Index));
        }

        /// <summary>All markers under this level.</summary>
        public void GetMarkers(List<LevelMarker> results, bool includeInactive = true)
        {
            results.Clear();
            GetComponentsInChildren(includeInactive, results);
        }

        /// <summary>All props under this level.</summary>
        public void GetProps(List<LevelProp> results, bool includeInactive = true)
        {
            results.Clear();
            GetComponentsInChildren(includeInactive, results);
        }

        /// <summary>The first active marker with <paramref name="role"/>, or null.</summary>
        public LevelMarker FindMarker(LevelMarkerRole role)
        {
            foreach (LevelMarker marker in GetComponentsInChildren<LevelMarker>())
            {
                if (marker.Role == role)
                    return marker;
            }

            return null;
        }

        /// <summary>Arena radius for <paramref name="playerCount"/> ships when the arena scales with players.</summary>
        public float ArenaRadiusFor(int playerCount) =>
            Mathf.Lerp(arenaRadiusAtTwo, arenaRadiusAtEight, Mathf.InverseLerp(2f, 8f, playerCount));

        /// <summary>Turns <see cref="PlayerCountGate"/>s on or off and sizes the arena for <paramref name="count"/> ships.</summary>
        public void SetupForCombatants(int count)
        {
            foreach (PlayerCountGate gate in GetComponentsInChildren<PlayerCountGate>(true))
                gate.Apply(count);

            if (scaleArenaWithPlayers && Arena != null)
                Arena.Radius = ArenaRadiusFor(count);
        }
    }
}
