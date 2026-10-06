using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CQC.Game.Menu.BotSetup
{
    /// <summary>
    /// Turns Left/Right navigation on a row into value steps. Sits next to the row's Selectable, which still handles
    /// Up/Down; the row's explicit navigation has no Left/Right targets, so focus stays put.
    /// </summary>
    public sealed class BotSetupStepper : MonoBehaviour, IMoveHandler
    {
        /// <summary>Raised with -1 (left) or +1 (right).</summary>
        public event Action<int> Stepped;

        public void OnMove(AxisEventData eventData)
        {
            if (eventData.moveDir == MoveDirection.Left)
                Stepped?.Invoke(-1);
            else if (eventData.moveDir == MoveDirection.Right)
                Stepped?.Invoke(1);
        }
    }
}
