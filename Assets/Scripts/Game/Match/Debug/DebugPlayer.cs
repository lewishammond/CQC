using System;
using Game.Player;
using Unity.PlatformToolkit;
using UnityEngine;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Match.Debug
{
    /// <summary>
    /// An inputless stand-in player with its real per-id colour. Real players compare by input user, so stand-ins need
    /// identity equality to get their own views.
    /// </summary>
    internal sealed class DebugPlayer : IPlayer
    {
        public DebugPlayer(int playerID)
        {
            PlayerID = playerID;
            PlayerColor = PlayerColors.ForId(playerID);
        }

        public event Action PlayerInfoUpdated;
        public int PlayerID { get; private set; }
        public InputUser InputUser => default;
        public IAccount Account => null;
        public string PilotName { get; set; }
        public Color PlayerColor { get; set; }
        public GameObject SpawnedShip { get; set; }
        public CQC.Game.ShipDefinition.IShipDefinition SelectedShip { get; set; }

        void IPlayer.SetPlayerID(int playerID)
        {
            PlayerID = playerID;
            PlayerInfoUpdated?.Invoke();
        }
    }
}
