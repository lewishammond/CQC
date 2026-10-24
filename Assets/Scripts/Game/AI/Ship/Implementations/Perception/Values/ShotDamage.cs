using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Physics;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// How much of the target's current health one primary hit would take, after damage falloff over the flight time and
    /// the target's resistances: 0 = no damage (out of reach, dead or briefly invulnerable), 1 = the hit kills. A splash
    /// weapon counts its centre damage when that is more.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Weapons/Shot Damage", "Share of the target's current health one hit takes (0 = none, 1 = kills).",
         Unit = "x health", Min = 0f, Max = 1f)]
    public sealed class ShotDamage : ShipTargetValue
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target)
        {
            IShipArmament armament = pilot.Armament;
            ShipHealth health = ShipThreatMemory.Find<ShipHealth>(brain.Agent.GetCachedComponent<ShipThreatMemory>(), brain.Target);
            if (armament == null || health == null || health.Current <= 0f)
                return 0f;

            ShipSnapshot self = pilot.Self;
            if (!TargetPrediction.FiringSolution(in self, in target, armament, out _, out float seconds))
                return 0f;

            float dealt = Mathf.Max(health.PreviewDamage(armament.PrimaryDamageAfter(seconds), ImpactSource.Bullet),
                health.PreviewDamage(armament.PrimaryAreaDamage, ImpactSource.Explosion));
            return dealt / health.Current;
        }
    }
}
