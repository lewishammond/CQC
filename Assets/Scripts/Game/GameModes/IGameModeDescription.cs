using System;
using System.Collections;
using System.Collections.Generic;
using CQC.Game.Maps;

namespace CQC.Game.GameModes
{
    public interface IGameModeDescription
    {
        [Flags]
        public enum GameModeFlags
        {
            TeamBased = 1 << 0,
        }

        [Flags]
        public enum AllowInReleaseFlags
        {
            Development = 1 << 0,
            Demo = 1 << 1,
            FullGame = 1 << 2
        }

        public AllowInReleaseFlags InRelease { get; }
        public GameModeFlags ModeFlags { get; }
        public int MinPlayers { get; }
        public int MaxPlayers { get; }
        
        public string Name { get; }
        public string ShortName { get; }
        public string Description { get; }

        public IGameModeImplementation Implementation { get; }

        public HashSet<IMapVariant> GetSupportedMapVariants();
    }

    public interface IGameModeImplementation
    {
        public IEnumerator PrepareGameMode(); 
        public bool ShouldEndMatch();
        public void TickGameMode();
    }
}
