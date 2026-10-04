using System;
using System.Collections.Generic;
using CQC.Game.Animation;
using CQC.Game.Maps;
using UnityEngine;

namespace CQC.Game.GameModes
{
    [CreateAssetMenu(fileName = "New Game Mode Description", menuName = "CQC/Game Mode/Description", order = 2000)]
    public class GameModeDescription : ScriptableObject, IGameModeDescription
    {
        [field: Header("Game Mode")] 
        [SerializeField] private AbstractGameModeImplementation implementation;
        public IGameModeImplementation Implementation => implementation;
        
        [field: Header("Description")]
        [field: SerializeField] public Sprite Icon { get; private set; }
        [field: SerializeField, Tooltip("Looping banner that explains how the mode works. Empty for no animation.")]
        public SpriteAnimation Animation { get; private set; }
        [field: SerializeField] public string Name { get; private set; } = "Placeholder Name";
        [field: SerializeField, TextArea] public string Description { get; private set; } = "Placeholder Description";
        [field: SerializeField, TextArea(4, 12), Tooltip("Longer, player-facing pitch for the mode. Paragraphs separated by a blank line.")]
        public string ExtendedDescription { get; private set; } = "";
        [field: SerializeField] public string ShortName { get; private set; } = "PD";

        [field: Header("Attributes")]
        [field: SerializeField] public IGameModeDescription.GameModeFlags ModeFlags { get; private set; }
        [field: SerializeField] public IGameModeDescription.UIFlags UIMode { get; private set; }
        [field: SerializeField, Range(1, 4)] public int MinPlayers { get; private set; } = 1;
        [field: SerializeField, Range(1, 4)] public int MaxPlayers { get; private set; } = 4;
        [field: SerializeField, Tooltip("Short line shown in the mode details, e.g. \"Most kills wins\".")]
        public string WinCondition { get; private set; } = "Placeholder Win Condition";
        [SerializeField, Tooltip("Mode-specific facts shown next to Players and Format, e.g. Score: Kills, Lives: 3. The details panel shows the first two.")]
        private DetailEntry[] details = Array.Empty<DetailEntry>();
        public IReadOnlyList<DetailEntry> Details => details;

        [Serializable]
        public struct DetailEntry
        {
            public string label;
            public string value;

            public DetailEntry(string label, string value)
            {
                this.label = label;
                this.value = value;
            }
        }

        [field: Header("Release Type")]
        [field: SerializeField]
        public IGameModeDescription.AllowInReleaseFlags InRelease { get; private set; } =
            IGameModeDescription.AllowInReleaseFlags.FullGame | IGameModeDescription.AllowInReleaseFlags.Development;

        /// <summary>The release this build is: Demo (CQC_DEMO), Development (editor/dev builds) or FullGame.</summary>
        public static IGameModeDescription.AllowInReleaseFlags CurrentRelease
        {
            get
            {
#if CQC_DEMO
                return IGameModeDescription.AllowInReleaseFlags.Demo;
#elif UNITY_EDITOR || DEVELOPMENT_BUILD
                return IGameModeDescription.AllowInReleaseFlags.Development;
#else
                return IGameModeDescription.AllowInReleaseFlags.FullGame;
#endif
            }
        }

        public bool IsAvailableInCurrentRelease => (InRelease & CurrentRelease) != 0;

        /// <summary>Why the mode can't be played in this build (e.g. "Not available in Demo"), or null when it can.</summary>
        public string UnavailableReason => IsAvailableInCurrentRelease ? null : $"Not available in {CurrentRelease}";

        [Header("Maps")]
        [SerializeField] private MapSelection[] allowedMaps = Array.Empty<MapSelection>();
        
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
                if (mapSelection == null || mapSelection.Map == null)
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
