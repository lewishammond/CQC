#if CQC_DEBUG_ALLOW_SHIP_DAMAGE && EXT_DEBUG_ENABLE

using System.Collections;
using System.Collections.Generic;
using CQC.Game.DebugMenu;
using CQC.Game.Physics;
using extDebug.Menu;
using UnityEngine;

namespace CQC.Game.Ship
{
    public partial class ShipHealth
    {
        private const float DebugComboSpacing = 0.15f;

        private readonly List<DMItem> m_DebugItems = new();

        // Ships/<name>: readouts at the top, damage tools under Damage/. Hits land on a random side, as if they bounced off a wall.
        partial void RegisterDebugMenu()
        {
            string branch = DebugMenuPaths.ShipBranch(transform.root.name, GetHashCode());
            string damage = branch + DebugMenuPaths.ShipDamage;
            m_DebugItems.Add(DM.Add(branch + "Health", () => $"{Current:0} / {Max:0}{(IsDead ? " (dead)" : "")}"));
            m_DebugItems.Add(DM.Add(branch + "Shield", () => Shield.IsOnline ? $"{Shield.Charge:0} / {Shield.Max:0}" : $"rebooting {Shield.Charge01:P0}"));
            m_DebugItems.Add(DM.Add(damage + "Small Hit (10%)", _ => DebugHitFraction(0.1f, false)));
            m_DebugItems.Add(DM.Add(damage + "Big Hit (35%)", _ => DebugHitFraction(0.35f, false)));
            m_DebugItems.Add(DM.Add(damage + "Combo (4 quick hits)", _ => StartCoroutine(DebugCombo())));
            m_DebugItems.Add(DM.Add(damage + "Shot (shields first)", _ => DebugShot(Shield.Max * 0.3f)));
            m_DebugItems.Add(DM.Add(damage + "Volley (6 quick shots)", _ => StartCoroutine(DebugVolley())));
            m_DebugItems.Add(DM.Add(damage + "Break Shield", _ => DebugShot(Shield.Charge)));
            m_DebugItems.Add(DM.Add(damage + "Critical Crash", _ => DebugHitFraction(1f, true)));
            m_DebugItems.Add(DM.Add(damage + "Kill", _ => Kill(ImpactSource.Wall)));
            m_DebugItems.Add(DM.Add(damage + "Heal To Full", _ => ResetHealth()));
        }

        partial void UnregisterDebugMenu()
        {
            foreach (DMItem item in m_DebugItems)
                RemoveAndPrune(item);
            m_DebugItems.Clear();
        }

        // Removes the item, then any branch it leaves empty, so a removed ship doesn't leave a husk in the menu.
        // Shared with ShipLifecycle's debug items, which sit in the same ship branch.
        internal static void RemoveAndPrune(DMItem item)
        {
            DMBranch branch = item.Parent;
            branch?.Remove(item);
            while (branch != null && branch.ItemsCount == 0 && branch.Parent != null)
            {
                DMBranch parent = branch.Parent;
                parent.Remove(branch);
                branch = parent;
            }
        }

        private IEnumerator DebugCombo()
        {
            var wait = new WaitForSeconds(DebugComboSpacing);
            for (int i = 0; i < 4; i++)
            {
                DebugHitFraction(0.04f + i * 0.02f, false);
                yield return wait;
            }
        }

        private IEnumerator DebugVolley()
        {
            var wait = new WaitForSeconds(DebugComboSpacing);
            for (int i = 0; i < 6; i++)
            {
                DebugShot(Shield.Max * 0.25f);
                yield return wait;
            }
        }

        // A bullet hit, so shields soak it before the hull.
        private void DebugShot(float damage)
        {
            Vector2 away = Random.insideUnitCircle.normalized;
            if (away == Vector2.zero)
                away = Vector2.up;
            Vector2 point = (Vector2)transform.position - away * 0.5f;
            DebugHit(Mathf.Max(1f, damage), ImpactSource.Bullet, false, point, away);
        }

        private void DebugHitFraction(float fraction, bool critical)
        {
            Vector2 away = Random.insideUnitCircle.normalized;
            if (away == Vector2.zero)
                away = Vector2.up;
            Vector2 point = (Vector2)transform.position - away * 0.5f;
            DebugHit(Max * fraction, ImpactSource.Wall, critical, point, away);
        }

        // Ignores invulnerability so debug hits can fire in quick succession.
        private void DebugHit(float rawDamage, ImpactSource source, bool critical, Vector2 point, Vector2 direction)
        {
            if (profile == null)
                return;
            invulnerableUntil = 0f;
            TakeDamage(rawDamage, source, critical, point, direction, null);
        }
    }
}

#endif
