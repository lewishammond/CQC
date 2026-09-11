using UnityEngine;

namespace Game.Player
{
    public interface IPlayer
    {
        int PlayerID { get; }
        GameObject SpawnedShip { get; set; }
    }

    public class Player
    {
    }
}
