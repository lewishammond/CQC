using UnityEngine;
using UnityEngine.InputSystem.Users;

namespace Game.Player
{
    public interface IPlayer
    {
        int PlayerID { get; }
        InputUser InputUser { get; }
        void SetPlayerID(int playerID);
        int PlayerIndex => PlayerID - 1;
        GameObject SpawnedShip { get; set; }
    }

    public class Player : IPlayer
    {
        public Player(int id, InputUser inputUser)
        {
            PlayerID = id;
            InputUser = inputUser;
        }

        public int PlayerID { get; private set; }
        public InputUser InputUser { get; }
        public GameObject SpawnedShip { get; set; }

        void IPlayer.SetPlayerID(int playerID)
        {
            PlayerID = playerID;
        }
    }
}
