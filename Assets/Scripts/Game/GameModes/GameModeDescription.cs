using System;
using System.Collections.Generic;
using CQC.Game.Maps;
using UnityEngine;

namespace CQC.Game.GameModes
{
    [CreateAssetMenu(fileName = "New Game Mode Description", menuName = "CQC/Game Mode Description", order = 3)]
    public class GameModeDescription : ScriptableObject, IGameModeDescription
    {
        [field: Header("Game Mode")] 
        [SerializeField] private AbstractGameModeImplementation implementation;
        public IGameModeImplementation Implementation => implementation;
        
        [field: Header("Description")]
        [field: SerializeField] public string Name { get; private set; } = "Placeholder Name";
        [field: SerializeField, TextArea] public string Description { get; private set; } = "Placeholder Description";
        [field: SerializeField] public string ShortName { get; private set; } = "PD";

        [field: Header("Attributes")]
        [field: SerializeField] public IGameModeDescription.GameModeFlags ModeFlags { get; private set; }
        [field: SerializeField, Range(1, 4)] public int MinPlayers { get; private set; } = 1;
        [field: SerializeField, Range(1, 4)] public int MaxPlayers { get; private set; } = 4;

        [field: Header("Release Type")]
        [field: SerializeField]
        public IGameModeDescription.AllowInReleaseFlags InRelease { get; private set; } =
            IGameModeDescription.AllowInReleaseFlags.FullGame | IGameModeDescription.AllowInReleaseFlags.Development;
        
        public HashSet<IMapVariant> GetSupportedMapVariants()
        {
            return new HashSet<IMapVariant>();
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
