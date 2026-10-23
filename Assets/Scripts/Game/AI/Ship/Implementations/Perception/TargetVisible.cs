using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;


﻿using System;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>Passes when the target being scored is a contact this AI saw on its latest scan.</summary>
    [Serializable, UtilityPrecondition("Ship/Perception/Target Visible", "The target was seen on the latest sensor scan.")]
    public sealed class TargetVisible : TargetPrecondition<Object>
    {
        protected override bool IsMet(IUtilityBrain brain, Object target)
        {
            ShipPerception perception = brain.Agent.GetCachedComponent<ShipPerception>();
            return perception != null && perception.TryGet(target, out ShipContact contact) && contact.IsVisible;
        }
    }
}
