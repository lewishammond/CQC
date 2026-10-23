using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;


﻿using System;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// How long ago this AI last saw the target being scored: 0 while visible, growing until it is forgotten. A target
    /// it doesn't know reads as never seen (a very large number, past the end of any curve).
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Perception/Seconds Since Seen", "Seconds since the target was last seen.",
         Unit = "s", Min = 0f, Max = 10f)]
    public sealed class SecondsSinceSeen : TargetValue<Object>
    {
        private const float NeverSeen = float.MaxValue;

        protected override float GetValue(IUtilityBrain brain, Object target)
        {
            ShipPerception perception = brain.Agent.GetCachedComponent<ShipPerception>();
            if (perception == null || !perception.TryGet(target, out ShipContact contact))
                return NeverSeen;

            return Math.Max(0f, brain.Time - contact.LastSeenTime);
        }
    }
}
