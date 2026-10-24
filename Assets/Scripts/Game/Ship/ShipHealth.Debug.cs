#if CQC_DEBUG_ALLOW_SHIP_DAMAGE && EXT_DEBUG_ENABLE

using System.Collections;
using System.Collections.Generic;
using CQC.Game.Physics;
using extDebug.Menu;
using UnityEngine;

namespace CQC.Game.Ship
{
    public partial class ShipHealth
    {
        private const float DebugComboSpacing = 0.15f;

        private readonly List<DMItem> m_DebugItems = new();

        // One branch per live ship: hits land on a random side, as if it bounced off a wall.
        partial void RegisterDebugMenu()
        {
            string branch = $"Ship Damage/{transform.root.name} [{GetHashCode()}]/";
            m_DebugItems.Add(DM.Add(branch + "Health", () => $"{Current:0} / {Max:0}{(IsDead ? " (dead)" : "")}"));
            m_DebugItems.Add(DM.Add(branch + "Small Hit (10%)", _ => DebugHitFraction(0.1f, false)));
            m_DebugItems.Add(DM.Add(branch + "Big Hit (35%)", _ => DebugHitFraction(0.35f, false)));
            m_DebugItems.Add(DM.Add(branch + "Combo (4 quick hits)", _ => StartCoroutine(DebugCombo())));
            m_DebugItems.Add(DM.Add(branch + "Critical Crash", _ => DebugHitFraction(1f, true)));
            m_DebugItems.Add(DM.Add(branch + "Kill", _ => DebugHitFraction(1f, true)));
            m_DebugItems.Add(DM.Add(branch + "Heal To Full", _ => ResetHealth()));
        }

        partial void UnregisterDebugMenu()
        {
            DMBranch shipBranch = null;
            foreach (DMItem item in m_DebugItems)
            {
                shipBranch = item.Parent;
                shipBranch?.Remove(item);
            }

            shipBranch?.Parent?.Remove(shipBranch);
            m_DebugItems.Clear();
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
