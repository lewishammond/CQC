using CQC.Game.Props;
using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Levels.Editor
{
    public enum BrushMode
    {
        Place = 0,
        Scatter = 1,
        Erase = 2,
        /// <summary>Click to place a starting spawner, drag to aim it.</summary>
        Spawner = 3,
        /// <summary>Click to place a game-mode marker (zone).</summary>
        Marker = 4,
    }

    /// <summary>The window's pages: one thing on screen at a time.</summary>
    public enum EditorTab
    {
        Props = 0,
        Spawners = 1,
        Objectives = 2,
        Level = 3,
    }

    /// <summary>What the Level Editor window has picked, shared with its Scene-view brush. Survives script reloads.</summary>
    internal sealed class LevelEditorState : ScriptableSingleton<LevelEditorState>
    {
        /// <summary>The prop prefab picked in the palette.</summary>
        public LevelProp selectedProp;
        public PropCategory? categoryFilter;
        public EditorTab tab = EditorTab.Props;
        public BrushMode mode = BrushMode.Place;

        [Header("Place")]
        public bool randomRotation = true;
        public bool randomFlip = true;
        public float rotation;
        public bool flip;
        /// <summary>Index into the selected prop's looks.</summary>
        public int variant;
        public Color keyColour = Superficial35Palette.Blue;

        [Header("Scatter / Erase")]
        public float brushRadius = 6f;
        public float density = 0.25f;
        public float minShips = 0.5f;
        public float maxShips = 3f;
        public bool scatterWholeCategory = true;

        [Header("Spawners")]
        [Tooltip("Spawner brush places respawn points (any number) instead of starting spawners (one per player).")]
        public bool placeRespawnPoints;

        [Header("Markers")]
        public CQC.Game.Maps.LevelMarkerRole markerRole = CQC.Game.Maps.LevelMarkerRole.FlagBase;
        public float markerRadius = 6f;
        [Tooltip("Flag Base markers: the team whose base it is (stored as the marker's index).")]
        public CQC.Game.Teams.TeamId markerTeam = CQC.Game.Teams.TeamId.A;

        [Header("Map Preview")]
        [Tooltip("Show the map preview's capture area in the Scene view, with handles to move and resize it.")]
        public bool showPreviewArea;

        [Header("Play")]
        public int bots = 3;

        /// <summary>Picks the next random rotation, flip and look for the placement ghost.</summary>
        public void RollPlacement()
        {
            // Stations are authored with a fixed orientation, so they are always placed upright and unflipped.
            bool upright = selectedProp != null && PropCategoryDefaults.IsStation(selectedProp.Category);
            if (upright)
            {
                rotation = 0f;
                flip = false;
            }
            else
            {
                if (randomRotation)
                    rotation = Random.Range(0f, 360f);
                if (randomFlip)
                    flip = Random.value < 0.5f;
            }
            int looks = selectedProp != null ? LevelEditorApi.GetLooks(selectedProp).Count : 1;
            if (looks > 1)
                variant = Random.Range(0, looks);
        }
    }
}
