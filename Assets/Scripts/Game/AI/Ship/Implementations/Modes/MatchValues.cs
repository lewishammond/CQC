using System;
using System.Collections.Generic;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Ship;
using Game.Player;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// How desperate we are, 0..1: builds over the last stretch of a timed match, far more when behind (from the bot's
    /// <see cref="MatchUrgencySource"/>). Multiply objective and attack utilities up with it; Flee down.
    /// </summary>
    [Serializable, UtilityValueProvider("Modes/Match/Match Urgency",
         "0 = calm, 1 = all-in: late in the match and behind on score.", Min = 0f, Max = 1f)]
    public sealed class MatchUrgency : IUtilityValueProvider
    {
        public float GetValue(IUtilityBrain brain)
        {
            MatchUrgencySource source = brain.Agent.GetCachedComponent<MatchUrgencySource>();
            return source != null ? source.Urgency : 0f;
        }
    }

    /// <summary>How far behind the leader our side is, 0 = level or ahead, 1 = a big deficit.</summary>
    [Serializable, UtilityValueProvider("Modes/Match/Score Deficit",
         "0 = level or ahead, 1 = far behind the leader.", Min = 0f, Max = 1f)]
    public sealed class ScoreDeficit : IUtilityValueProvider
    {
        public float GetValue(IUtilityBrain brain)
        {
            MatchUrgencySource source = brain.Agent.GetCachedComponent<MatchUrgencySource>();
            return source != null ? source.Deficit : 0f;
        }
    }

    /// <summary>Seconds left on the match clock; <see cref="Unlimited"/> with no time limit.</summary>
    [Serializable, UtilityValueProvider("Modes/Match/Seconds Left", "Seconds left on the match clock.",
         Unit = "s", Min = 0f, Max = 300f)]
    public sealed class SecondsLeft : IUtilityValueProvider
    {
        public const float Unlimited = 100000f;

        public float GetValue(IUtilityBrain brain)
        {
            float left = MatchState.SecondsLeft;
            return float.IsInfinity(left) ? Unlimited : left;
        }
    }

    /// <summary>Passes in a team mode (Capture the Flag, Team Deathmatch).</summary>
    [Serializable, UtilityPrecondition("Modes/Match/Uses Teams", "The match is a team mode.")]
    public sealed class ModeUsesTeams : IPrecondition
    {
        public bool IsMet(IUtilityBrain brain) => MatchState.UsesTeams;
    }

    /// <summary>
    /// The known hostile ship whose side leads the score (not us), for a utility's For Each: Deathmatch bots hunt the
    /// leader when behind late on.
    /// </summary>
    [Serializable, UtilityTargetSource("Modes/Match/Score Leader", "The known enemy ship on the leading side (not ours).")]
    public sealed class ScoreLeaderTarget : IUtilityTargetSource
    {
        public void GetTargets(IUtilityBrain brain, List<Object> targets)
        {
            ShipPerception perception = brain.Agent.GetCachedComponent<ShipPerception>();
            if (perception == null)
                return;

            IScoreable self = MatchState.ScorerOf(brain.Agent.Owner);
            MatchState.BestOpponentScore(self, out IScoreable leader);
            if (leader == null)
                return;

            IReadOnlyList<ShipContact> contacts = perception.Contacts;
            for (int i = 0; i < contacts.Count; i++)
            {
                ShipContact contact = contacts[i];
                if (contact.IsTeammate || !(contact.Source is Component component))
                    continue;
                if (ReferenceEquals(MatchState.ScorerOf(component.gameObject), leader))
                    targets.Add(contact.Source);
            }
        }
    }
}
