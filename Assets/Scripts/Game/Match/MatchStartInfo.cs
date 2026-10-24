using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Splitscreen;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Match
{
    /// <summary>What loading hands the match once everything is spawned and the game mode is prepared.</summary>
    public sealed class MatchStartInfo
    {
        public IGameModeImplementation GameMode;
        public IGameModeDescription Description;
        public IReadOnlyCollection<IPlayer> Players;
        public IReadOnlyDictionary<IPlayer, GameObject> ShipsByPlayer;
        /// <summary>Bot-flown ships: locked and unlocked with the players', but not part of the intro.</summary>
        public IReadOnlyList<GameObject> BotShips;
        public IReadOnlyDictionary<IPlayer, SplitscreenCamera> CamerasByPlayer;
        /// <summary>Per-player HUD roots, hidden until GO.</summary>
        public IReadOnlyList<GameObject> HudRoots;
        /// <summary>Intro tuning; null keeps the sequence's own or the defaults.</summary>
        public UI.MatchIntro.MatchIntroJuice IntroJuice;
        /// <summary>The loading scene; the intro holds its reveal until this has unloaded.</summary>
        public UnityEngine.SceneManagement.Scene LoadingScene;
    }
}
