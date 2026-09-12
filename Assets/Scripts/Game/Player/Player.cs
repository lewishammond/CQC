using UnityEngine;

namespace Game.Player
{
    public interface IPlayer
    {
        int PlayerID { get; }
        int PlayerIndex => PlayerID - 1;
        GameObject SpawnedShip { get; set; }
    }

    public class Player
    {
    }
}
