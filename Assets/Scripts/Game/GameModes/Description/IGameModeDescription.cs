using System;
using System.Collections.Generic;
using CQC.Game.Maps;
using CQC.Game.Release;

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
        public enum UIFlags
        {
            MatchUI = 1 << 0,
            TimerUI = 1 << 1
        }

        public ReleaseFlags InRelease { get; }
        public GameModeFlags ModeFlags { get; }
        public UIFlags UIMode { get; }
        public int MinPlayers { get; }
        public int MaxPlayers { get; }
        
        public string Name { get; }
        public string ShortName { get; }
        public string Description { get; }
        /// <summary>The objective in one line, e.g. for the match intro.</summary>
        public string WinCondition { get; }
        public UnityEngine.Color ThemeColor { get; }
        /// <summary>What the score measures, which decides how results rank and show it.</summary>
        public MatchScoreFormat ScoreFormat { get; }
        /// <summary>Awards the results screen can hand out after this mode, in priority order.</summary>
        public IReadOnlyList<MatchAwardDefinition> Awards { get; }
        /// <summary>Team modes: the award naming each team's MVP; null for none.</summary>
        public MatchAwardDefinition TeamMvpAward { get; }
        /// <summary>The mode's menu icon.</summary>
        public UnityEngine.Sprite Icon { get; }
        /// <summary>HUD prefabs spawned once for the whole match, each with its own Canvas.</summary>
        public IReadOnlyList<UnityEngine.GameObject> MatchHudPrefabs { get; }
        /// <summary>HUD prefabs spawned into every player's split-screen HUD, on top of the shared one.</summary>
        public IReadOnlyList<UnityEngine.GameObject> PlayerHudPrefabs { get; }

        public HashSet<IMapVariant> GetSupportedMapVariants();

        /// <summary>Allowed maps in inspector order, each with its allowed variants. Clears <paramref name="results"/> first.</summary>
        public void GetMapChoices(List<MapChoice> results);
    }
}
