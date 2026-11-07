using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Props.Hill;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// What a bot knows about King of the Hill: the current hill (pending or live), whether it is inside, who holds it
    /// and how long it has left. All of it is what players see on the HUD and in the world. Static and allocation-free.
    /// </summary>
    public static class HillIntel
    {
        /// <summary>The current hill (pending or live), or null.</summary>
        public static HillZone Current => HillZone.Current;

        /// <summary>The current hill if it is live (scoring), else null.</summary>
        public static HillZone Live
        {
            get
            {
                HillZone hill = HillZone.Current;
                return hill != null && hill.IsLive ? hill : null;
            }
        }

        /// <summary>The current hill if it is still locked by its activation delay, else null.</summary>
        public static HillZone Pending
        {
            get
            {
                HillZone hill = HillZone.Current;
                return hill != null && hill.IsPending ? hill : null;
            }
        }

        /// <summary>The bot's own ship, or null.</summary>
        public static ShipMovement SelfOf(IUtilityBrain brain)
        {
            ShipMovement ship = brain.Agent.GetCachedComponent<ShipMovement>();
            if (ship == null && brain.Agent.Owner != null)
                ship = brain.Agent.Owner.GetComponentInParent<ShipMovement>();
            return ship;
        }

        /// <summary>True when <paramref name="self"/> counts as inside the current hill (pending or live).</summary>
        public static bool IsInHill(ShipMovement self)
        {
            HillZone hill = Current;
            return hill != null && self != null && hill.IsInside(self);
        }

        /// <summary>True while our side (us, or our team) holds the live hill.</summary>
        public static bool HeldByMe(ShipMovement self)
        {
            HillZone hill = Current;
            return hill != null && hill.IsHeld && hill.IsHeldBy(self);
        }

        /// <summary>True while another side holds the live hill.</summary>
        public static bool HeldByOther(ShipMovement self)
        {
            HillZone hill = Current;
            return hill != null && hill.IsHeld && !hill.IsHeldBy(self);
        }

        /// <summary>True while rivals share the live hill.</summary>
        public static bool IsContested => Current is { IsContested: true };

        /// <summary>Share of the current hill's life left before it moves (1 = fresh); -1 when it never moves.</summary>
        public static float LifeLeft
        {
            get
            {
                HillZone hill = Current;
                return hill != null ? hill.LifeLeft01 : -1f;
            }
        }

        /// <summary>The hill as a target the pilot can fly to. Null when there is no hill.</summary>
        public static HillObjective Objective(HillZone hill)
        {
            if (hill == null)
                return null;
            if (!hill.TryGetComponent(out HillObjective objective))
                objective = hill.gameObject.AddComponent<HillObjective>();
            if (objective.Hill != hill)
                objective.Bind(hill);
            return objective;
        }

        /// <summary>Distance from <paramref name="point"/> to the current hill's centre; 0 with no hill.</summary>
        public static float DistanceTo(Vector2 point)
        {
            HillZone hill = Current;
            return hill != null ? Vector2.Distance(point, hill.Position) : 0f;
        }
    }
}
