using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CQC.Game.Menu.GameModeSelect
{
    /// <summary>
    /// Turns Left/Right navigation on a rules dialog row into value steps. Sits next to the row's Selectable, which
    /// still handles Up/Down; the row's explicit navigation has no Left/Right targets, so focus stays put.
    /// </summary>
    [AutoStaticsCleanup]
    public sealed partial class RuleRowStepper : MonoBehaviour, IMoveHandler
    {
        /// <summary>Raised with -1 (left) or +1 (right).</summary>
        public event Action<int> Stepped;

        /// <summary>Any stepper stepped (for feedback listeners that cannot subscribe to runtime-created steppers).</summary>
        public static event Action<int> AnyStepped;

        public void OnMove(AxisEventData eventData)
        {
            if (eventData.moveDir == MoveDirection.Left)
                { Stepped?.Invoke(-1); AnyStepped?.Invoke(-1); }
            else if (eventData.moveDir == MoveDirection.Right)
                { Stepped?.Invoke(1); AnyStepped?.Invoke(1); }
        }
    }
}
