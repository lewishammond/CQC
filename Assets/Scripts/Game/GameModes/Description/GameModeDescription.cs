using System;
using System.Collections.Generic;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.Animation;
using CQC.Game.Localization;
using CQC.Game.Maps;
using CQC.Game.Release;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.Localization;

namespace CQC.Game.GameModes
{
    [CreateAssetMenu(fileName = "New Game Mode Description", menuName = "CQC/Game Mode/Description", order = -1000)]
    public class GameModeDescription : ScriptableObject, IGameModeDescription
    {
        [field: Header("Game Mode")] 
        [SerializeField, Tooltip("Stable ID saved playlists use. Kept equal to this asset's GUID by the editor.")]
        private string contentId;
        /// <summary>Stable ID saved playlists use; survives renames and moves.</summary>
        public string ContentId => contentId;
        
        [field: Header("Description")]
        [field: SerializeField] public Sprite Icon { get; private set; }
        [field: SerializeField, Tooltip("Looping banner that explains how the mode works. Empty for no animation.")]
        public SpriteAnimation Animation { get; private set; }
        [SerializeField, Tooltip("Mode name. Edit the text in the Content string table.")]
        private LocalizedString nameText = new();
        [SerializeField, Tooltip("One-line summary. Edit the text in the Content string table.")]
        private LocalizedString descriptionText = new();
        [SerializeField, Tooltip("Longer, player-facing pitch for the mode. Paragraphs separated by a blank line. Optional.")]
        private LocalizedString extendedDescriptionText = new();
        [SerializeField, Tooltip("Abbreviation, e.g. \"DM\".")]
        private LocalizedString shortNameText = new();
        public string Name => nameText.Resolve();
        public string Description => descriptionText.Resolve();
        public string ExtendedDescription => extendedDescriptionText.Resolve();
        public string ShortName => shortNameText.Resolve();
        [field: Header("Match intro audio")]
        [field: SerializeField, Tooltip("Intro music when the mode card slams in; fades out across the countdown. Empty uses the default on GlobalAudio's MatchIntroAudio.")]
        public CQC.Game.Audio.SoundCue IntroMusic { get; private set; }
        [field: SerializeField, Tooltip("Announcer voice line played when the mode name is shown. Empty for none.")]
        public CQC.Game.Audio.SoundCue AnnouncerLine { get; private set; }
        [field: SerializeField, Tooltip("Tints the menu background while this mode is highlighted.")]
        public Color ThemeColor { get; private set; } = Superficial35Palette.Cyan;

        [Header("Variants")]
        [SerializeField, Tooltip("The team version of this mode (e.g. Team Deathmatch for Deathmatch). Mode select lists only this " +
                                 "mode and offers a Solo / Teams switch on its button. The team version stays in the database " +
                                 "(playlists find it there) but is not listed on its own. Empty = no team version.")]
        private GameModeDescription teamVariant;

        /// <summary>The team version of this mode, or null. See <see cref="GameModeUtil.GetListedModes"/>.</summary>
        public GameModeDescription TeamVariant => teamVariant != this ? teamVariant : null;

        /// <summary>Whether this mode is <paramref name="soloMode"/>'s team version.</summary>
        public bool IsTeamVariantOf(GameModeDescription soloMode) => soloMode != null && soloMode != this && soloMode.TeamVariant == this;

        [field: Header("Attributes")]
        [field: SerializeField] public IGameModeDescription.UIFlags UIMode { get; private set; }
        [field: SerializeField, Range(1, 4)] public int MinPlayers { get; private set; } = 1;
        [field: SerializeField, Range(1, 4)] public int MaxPlayers { get; private set; } = 4;
        [SerializeField, Tooltip("Short line shown in the mode details, e.g. \"Most kills wins\". Edit the text in the Content string table.")]
        private LocalizedString winConditionText = new();
        public string WinCondition => winConditionText.Resolve();
        [field: SerializeField, Tooltip("What the score measures, which decides how the results screen ranks and shows it.")]
        public MatchScoreFormat ScoreFormat { get; private set; }
        [SerializeField, Tooltip("Awards the results screen can hand out after this mode, in priority order.")]
        private MatchAwardDefinition[] awards = Array.Empty<MatchAwardDefinition>();
        [field: SerializeField, Tooltip("Team modes: the award naming each team's MVP. Its title gets the team name as {0}. Empty for none.")]
        public MatchAwardDefinition TeamMvpAward { get; private set; }
        public IReadOnlyList<MatchAwardDefinition> Awards => awards;
        [SerializeField, Tooltip("Mode-specific facts shown next to Players and Format, e.g. Score: Kills, Lives: 3. The details panel shows the first two.")]
        private DetailEntry[] details = Array.Empty<DetailEntry>();
        public IReadOnlyList<DetailEntry> Details => details;

        [Serializable]
        public struct DetailEntry
        {
            public LocalizedString labelText;
            public LocalizedString valueText;

            public string Label => labelText.Resolve();
            public string Value => valueText.Resolve();
        }

        [field: Header("HUD")]
        [SerializeField, Tooltip("Spawned once for the whole match, each with its own Canvas. Their GameModeHudElements observe the match.")]
        private GameObject[] matchHudPrefabs = Array.Empty<GameObject>();
        [SerializeField, Tooltip("Spawned into each player's split-screen HUD (inside its SafeArea), added to the shared HUD. Their GameModeHudElements observe the match as that player.")]
        private GameObject[] playerHudPrefabs = Array.Empty<GameObject>();
        public IReadOnlyList<GameObject> MatchHudPrefabs => matchHudPrefabs;
        public IReadOnlyList<GameObject> PlayerHudPrefabs => playerHudPrefabs;

        [Header("Bots")]
        [SerializeField, Tooltip("AI layer merged into every bot's core brain for this mode (e.g. flag running for Capture the Flag). " +
                                 "Brains in it add options to the core brain of the same id, or replace them when set to Replace. Empty = core brain only.")]
        private UtilityGraphAsset botBrainLayer;

        /// <summary>The mode's AI layer for bots, merged into their core brain; null for none.</summary>
        public UtilityGraphAsset BotBrainLayer => botBrainLayer;

        /// <summary><see cref="BotBrainLayer"/> for code that doesn't reference the AI assemblies (bot spawning).</summary>
        public ScriptableObject BotBrainLayerAsset => botBrainLayer != null ? botBrainLayer : null;

        [field: Header("Release Type")]
        [field: SerializeField]
        public ReleaseFlags InRelease { get; private set; } = ReleaseFlags.FullGame;

        public bool IsAvailableInCurrentRelease => CurrentRelease.Allows(InRelease);

        /// <summary>Why the mode can't be played in this build (e.g. "Not available in Demo"), or null when it can.</summary>
        public string UnavailableReason => IsAvailableInCurrentRelease
            ? null
            : TextTables.Ui("Release.NotAvailableIn", TextTables.Ui(CurrentRelease.DisplayNameKey));

        [Header("Maps")]
        [SerializeField] private MapSelection[] allowedMaps = Array.Empty<MapSelection>();
        [SerializeField, Tooltip("Level markers every map for this mode must have, e.g. Objective Zone for King of the Hill. The Level Editor and level tests check them.")]
        private LevelMarkerRole[] requiredMarkerRoles = Array.Empty<LevelMarkerRole>();

        /// <summary>Marker roles each level this mode plays on must provide.</summary>
        public IReadOnlyList<LevelMarkerRole> RequiredMarkerRoles => requiredMarkerRoles;

        public HashSet<IMapVariant> GetSupportedMapVariants()
        {
            HashSet<IMapVariant> variants = new HashSet<IMapVariant>();
            foreach (var mapSelection in allowedMaps)
            {
                if (mapSelection == null || mapSelection.Map == null)
                    continue;

                foreach (var variantIndex in mapSelection.SelectedVariantIndices)
                {
                    if (TryGetVariant(mapSelection.Map, variantIndex, out var variant))
                        variants.Add(variant);
                }
            }
            return variants;
        }

        /// <summary>
        /// Fills <paramref name="results"/> with the allowed maps in inspector order, each with its allowed variants.
        /// Entries for the same Map are merged; maps left with no valid variant are skipped.
        /// </summary>
        public void GetMapChoices(List<MapChoice> results)
        {
            results.Clear();
            foreach (var mapSelection in allowedMaps)
            {
                if (mapSelection == null || mapSelection.Map == null || !mapSelection.Map.IsPresent)
                    continue;

                MapChoice choice = null;
                foreach (var existing in results)
                {
                    if (existing.Map == mapSelection.Map)
                    {
                        choice = existing;
                        break;
                    }
                }

                foreach (var variantIndex in mapSelection.SelectedVariantIndices)
                {
                    if (!TryGetVariant(mapSelection.Map, variantIndex, out var variant))
                        continue;

                    if (choice == null)
                    {
                        choice = new MapChoice(mapSelection.Map);
                        results.Add(choice);
                    }

                    if (!choice.Variants.Contains(variant))
                        choice.Variants.Add(variant);
                }
            }
        }

        private static bool TryGetVariant(Map map, int index, out MapVariant variant)
        {
            variant = index >= 0 && index < map.Variants.Count ? map.Variants[index] : null;
            return variant != null;
        }

        [Serializable]
        private sealed class MapSelection
        {
            [SerializeField] private Map map;
            [SerializeField] private int[] selectedVariantIndices = Array.Empty<int>();

            public Map Map => map;
            public int[] SelectedVariantIndices => selectedVariantIndices;
        }

        private void OnValidate()
        {
            if (MinPlayers > MaxPlayers)
            {
                Debug.LogWarning($"Min Players ({MinPlayers}) is more than Max Players ({MaxPlayers}). Bumping Min Players");
                MinPlayers = MaxPlayers;
            }
        }
    }
}
