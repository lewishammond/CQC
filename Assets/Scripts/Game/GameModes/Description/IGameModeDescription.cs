using System;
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

        [Flags]
        public enum UIFlags
        {
            MatchUI = 1 << 0,
            TimerUI = 1 << 1,
            PlayerPosUI = 1 << 2
        }

        public AllowInReleaseFlags InRelease { get; }
        public GameModeFlags ModeFlags { get; }
        public UIFlags UIMode { get; }
        public int MinPlayers { get; }
        public int MaxPlayers { get; }
        
        public string Name { get; }
        public string ShortName { get; }
        public string Description { get; }

        public IGameModeImplementation Implementation { get; }

        public HashSet<IMapVariant> GetSupportedMapVariants();

        /// <summary>Allowed maps in inspector order, each with its allowed variants. Clears <paramref name="results"/> first.</summary>
        public void GetMapChoices(List<MapChoice> results);
    }
}
