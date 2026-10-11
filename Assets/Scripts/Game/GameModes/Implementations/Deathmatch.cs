using System.Collections;
using CQC.Game.GameModes.Modes.Rules;
using UnityEngine;

namespace CQC.Game.GameModes.Implementations
{
    [CreateAssetMenu(fileName = "New Deathmatch", menuName = EditorMenuLocation + "Deathmatch", order = 2001)]
    public class Deathmatch : AbstractGameModeImplementation
    {
        protected override IScoreboard CreateScoreboard() => new IntScoreboard<int>();

        protected override Awaitable PrepareGameMode_Internal()
        {
            //throw new System.NotImplementedException();
            return Awaitable.EndOfFrameAsync();
        }

        protected override bool ShouldEndMatch_Internal()
        {
            //throw new System.NotImplementedException();
            return false;
        }

        protected override void TickGameMode_Internal()
        {
            //throw new System.NotImplementedException();
        }
    }
}