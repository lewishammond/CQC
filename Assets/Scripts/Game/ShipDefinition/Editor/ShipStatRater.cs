using System.Collections.Generic;
using CQC.Game.Ship;
using CQC.Game.Weapons;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.ShipDefinition.Editor
{
    /// <summary>
    /// Bakes each ship's browser ratings from its real profiles (movement, damage/shields, weapons),
    /// ranked against every ship in every <see cref="ShipDatabase"/>. Runs automatically when tuning changes.
    /// </summary>
    public static class ShipStatRater
    {
        private struct RawStats
        {
            public float Speed, Agility, Dps, Hp, Shield, Energy;

            public readonly float this[int index] => index switch
            {
                0 => Speed,
                1 => Agility,
                2 => Dps,
                3 => Hp,
                4 => Shield,
                _ => Energy,
            };
        }

        /// <summary>Re-rates every ship; saves only ShipDefinitions whose ratings changed. Returns how many changed.</summary>
        public static int RateAll()
        {
            var ships = CollectShips();
            var raws = new List<RawStats>(ships.Count);
            var rated = new List<ShipDefinition>(ships.Count);
            foreach (var ship in ships) {
                if (TryMeasure(ship, out var raw)) {
                    raws.Add(raw);
                    rated.Add(ship);
                }
            }

            if (rated.Count == 0)
                return 0;

            var results = new ShipDisplayStats[rated.Count];
            var metrics = new float[rated.Count];
            var ratings = new int[rated.Count];
            for (var stat = 0; stat < ShipDisplayStats.Count; stat++) {
                for (var i = 0; i < rated.Count; i++)
                    metrics[i] = raws[i][stat];
                ShipStatMath.Normalise(metrics, ratings);
                for (var i = 0; i < rated.Count; i++)
                    results[i][stat] = ratings[i];
            }

            var changed = 0;
            for (var i = 0; i < rated.Count; i++) {
                if (Write(rated[i], results[i]))
                    changed++;
            }
            return changed;
        }

        /// <summary>Asset paths whose edits should trigger a re-rate: ship definitions, prefabs and the profiles they use.</summary>
        public static HashSet<string> DependencyPaths()
        {
            var paths = new HashSet<string>();
            foreach (var ship in CollectShips()) {
                paths.Add(AssetDatabase.GetAssetPath(ship));
                var prefab = ship.ShipGameObject != null ? ship.ShipGameObject.editorAsset : null;
                if (prefab == null)
                    continue;
                foreach (var dep in AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(prefab), true)) {
                    if (dep.EndsWith(".prefab") || dep.EndsWith(".asset"))
                        paths.Add(dep);
                }
            }
            return paths;
        }

        private static List<ShipDefinition> CollectShips()
        {
            var ships = new List<ShipDefinition>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(ShipDatabase))) {
                var db = AssetDatabase.LoadAssetAtPath<ShipDatabase>(AssetDatabase.GUIDToAssetPath(guid));
                if (db == null)
                    continue;
                foreach (var ship in db.AllShips) {
                    if (ship != null && !ships.Contains(ship))
                        ships.Add(ship);
                }
            }
            return ships;
        }

        private static bool TryMeasure(ShipDefinition ship, out RawStats raw)
        {
            raw = default;
            var prefab = ship.ShipGameObject != null ? ship.ShipGameObject.editorAsset : null;
            if (prefab == null)
                return false;

            var movement = prefab.GetComponentInChildren<ShipMovement>(true);
            var health = prefab.GetComponentInChildren<ShipHealth>(true);
            var shooting = prefab.GetComponentInChildren<ShipShooting>(true);
            var movementProfile = movement != null ? Ref(movement, "movementProfile") : null;
            var damageProfile = health != null ? health.Profile : null;
            if (movementProfile == null || damageProfile == null || shooting == null) {
                Debug.LogWarning($"Ship stats: {ship.name} is missing a movement profile, damage profile or ShipShooting; not rated.", ship);
                return false;
            }

            var move = new SerializedObject(movementProfile);
            raw.Speed = ShipStatMath.Speed(F(move, "topSpeed"), F(move, "accelTime"));
            raw.Agility = ShipStatMath.Agility(F(move, "maxTurnRate"), F(move, "turnSettleTime"));

            var dmg = new SerializedObject(damageProfile);
            raw.Hp = ShipStatMath.EffectiveHp(F(dmg, "startingHealth"), F(dmg, "damageResistance"));
            raw.Shield = ShipStatMath.Shield(F(dmg, "shieldCapacity"), F(dmg, "shieldRechargeDelay"), F(dmg, "shieldRechargePerSecond"));

            var weapons = new SerializedObject(shooting).FindProperty("weapons");
            var energyTotal = 0f;
            var weaponCount = 0;
            for (var i = 0; weapons != null && i < weapons.arraySize; i++) {
                if (weapons.GetArrayElementAtIndex(i).objectReferenceValue is not BulletWeapon weapon)
                    continue;
                if (Ref(weapon, "profile") is not BulletWeaponProfile profile)
                    continue;

                var w = new SerializedObject(profile);
                var rate = F(w, "firePattern.bulletsPerSecond");
                var perShot = F(w, "damage");
                if (F(w, "areaDamage.radius") > 0f)
                    perShot += F(w, "areaDamage.damage") * 0.5f; // splash rarely lands at full strength
                var maxCharge = F(w, "charge.maxCharge");
                var cost = F(w, "charge.costPerShot");
                var recharge = F(w, "charge.rechargePerSecond");

                var delay = F(w, "charge.rechargeDelay");
                raw.Dps += ShipStatMath.Dps(perShot, rate, maxCharge, cost, recharge, delay);
                energyTotal += ShipStatMath.Energy(rate, maxCharge, cost, recharge, delay);
                weaponCount++;
            }
            raw.Energy = weaponCount > 0 ? energyTotal / weaponCount : 0f;
            return true;
        }

        private static bool Write(ShipDefinition ship, ShipDisplayStats stats)
        {
            var so = new SerializedObject(ship);
            var changed = false;
            changed |= Set(so, "stats.speed", stats.speed);
            changed |= Set(so, "stats.agility", stats.agility);
            changed |= Set(so, "stats.dps", stats.dps);
            changed |= Set(so, "stats.hp", stats.hp);
            changed |= Set(so, "stats.shield", stats.shield);
            changed |= Set(so, "stats.energy", stats.energy);
            if (!changed)
                return false;

            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(ship);
            return true;
        }

        private static bool Set(SerializedObject so, string path, int value)
        {
            var prop = so.FindProperty(path);
            if (prop == null || prop.intValue == value)
                return false;
            prop.intValue = value;
            return true;
        }

        private static float F(SerializedObject so, string path)
        {
            var prop = so.FindProperty(path);
            if (prop == null) {
                Debug.LogWarning($"Ship stats: no field '{path}' on {so.targetObject.name}.", so.targetObject);
                return 0f;
            }
            return prop.propertyType == SerializedPropertyType.Integer ? prop.intValue : prop.floatValue;
        }

        private static Object Ref(Object owner, string field) =>
            new SerializedObject(owner).FindProperty(field)?.objectReferenceValue;
    }
}
