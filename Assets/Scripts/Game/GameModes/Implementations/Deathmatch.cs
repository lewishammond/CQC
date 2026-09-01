using System.Collections;
using UnityEngine;

namespace CQC.Game.GameModes.Implementations
{
    [CreateAssetMenu(fileName = "New Deathmatch", menuName = EditorMenuLocation + "Deathmatch", order = 2001)]
    public class Deathmatch : AbstractGameModeImplementation
    {
        protected override IEnumerator PrepareGameMode_Internal()
        {
            throw new System.NotImplementedException();
        }

        protected override bool ShouldEndMatch_Internal()
        {
            throw new System.NotImplementedException();
        }

        protected override void TickGameMode_Internal()
        {
            throw new System.NotImplementedException();
        }
    }
}