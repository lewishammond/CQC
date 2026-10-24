using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>Keeps the trigger released, letting the weapon recharge. A good Trigger fallback.</summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Trigger/Hold Fire", order = -826)]
    public sealed class HoldFire : ShipTriggerBehaviour<NoState>
    {
        protected override void Tick(in ShipPilotContext ctx, NoState state, ref TriggerIntent trigger) => trigger.Hold();
    }
}
