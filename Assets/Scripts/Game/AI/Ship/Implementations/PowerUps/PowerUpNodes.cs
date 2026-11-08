using System;
using System.Collections.Generic;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.PowerUps;
using CQC.Game.Ship;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Ship.PowerUps
{
    /// <summary>
    /// Ready power-up buoys within this bot's detour range (grows with skill), for a utility's For Each. Skips effects
    /// already running on us, and lists nothing while we already carry <see cref="MaxActive"/> effects, so bots don't
    /// hoard buffs.
    /// </summary>
    [Serializable, UtilityTargetSource("Power-Ups/Ready Power-Ups",
         "Ready power-up buoys within detour range (grows with skill) that we don't already have.")]
    public sealed class ReadyPowerUpsTarget : IUtilityTargetSource
    {
        [Min(0), Tooltip("List nothing while this many effects already run on us.")]
        public int MaxActive = 1;

        public void GetTargets(IUtilityBrain brain, List<Object> targets)
        {
            ShipPowerUps own = brain.Agent.GetCachedComponent<ShipPowerUps>();
            if (own == null || own.Count >= MaxActive)
                return;
            Vector2 self = brain.Agent.Owner.transform.position;
            float range = PowerUpAdvisor.DetourRange(UtilityDifficulty.SkillOf(brain.Agent.Difficulty));
            float rangeSq = range * range;
            IReadOnlyList<PowerUpSpawner> all = PowerUpSpawner.All;
            for (int i = 0; i < all.Count; i++) {
                PowerUpSpawner spawner = all[i];
                if (spawner == null || spawner.Effect == null || spawner.State != PowerUpSpawnerState.Ready)
                    continue;
                if (own.IsActive(spawner.Effect))
                    continue;
                if (((Vector2)spawner.transform.position - self).sqrMagnitude > rangeSq)
                    continue;
                targets.Add(PowerUpIntel.Objective(spawner));
            }
        }
    }

    /// <summary>
    /// How much we want the target buoy, 0..1: what its effect fixes right now (hurt = heal, low shield or a fight =
    /// shield, fighting with low energy = weapon, cruising = speed), falling with distance and damped at low skill.
    /// Reads 0 once it is collected.
    /// </summary>
    [Serializable, UtilityValueProvider("Power-Ups/Power-Up Desire",
         "How much we want the target buoy right now (need x closeness x skill).", Min = 0f, Max = 1f)]
    public sealed class PowerUpDesire : TargetValue<PowerUpObjective>
    {
        protected override float GetValue(IUtilityBrain brain, PowerUpObjective target)
        {
            PowerUpSpawner spawner = target.Spawner;
            if (spawner == null || spawner.Effect == null || spawner.State != PowerUpSpawnerState.Ready)
                return 0f;

            ShipHealth health = brain.Agent.GetCachedComponent<ShipHealth>();
            ShipShield shield = health != null ? health.Shield : null;
            IShipArmament armament = brain.Agent.GetCachedComponent<IShipArmament>();
            bool inFight = EnemyVisible(brain.Agent.GetCachedComponent<ShipPerception>());

            float need = PowerUpAdvisor.Need(spawner.Effect.AiRole,
                health != null ? health.Normalized : 1f,
                shield != null ? shield.Charge01 : 1f,
                armament != null ? armament.PrimaryCharge01 : 1f,
                inFight, !inFight);
            float distance = Vector2.Distance(brain.Agent.Owner.transform.position, target.Position);
            return PowerUpAdvisor.Desire(need, distance, UtilityDifficulty.SkillOf(brain.Agent.Difficulty));
        }

        private static bool EnemyVisible(ShipPerception perception)
        {
            if (perception == null)
                return false;
            IReadOnlyList<ShipContact> contacts = perception.Contacts;
            for (int i = 0; i < contacts.Count; i++) {
                if (contacts[i].IsVisible && !contacts[i].IsTeammate)
                    return true;
            }
            return false;
        }
    }
}
