using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Teams
{
    /// <summary>
    /// Whether teammates can hurt each other this match. Set once at match start from the match settings; off by default.
    /// Only matters when ships carry a <see cref="ShipTeam"/>.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class FriendlyFire
    {
        public static bool Enabled { get; set; }

        /// <summary>Whether damage caused by <paramref name="instigator"/> to <paramref name="victim"/> should be dropped.
        /// Self-damage and damage with no instigator (walls) always lands.</summary>
        public static bool Blocks(UnityEngine.GameObject victim, UnityEngine.GameObject instigator)
        {
            if (Enabled || instigator == null || victim == null)
                return false;
            var victimTag = victim.GetComponentInParent<ShipTeam>();
            var instigatorTag = instigator.GetComponentInParent<ShipTeam>();
            if (victimTag == null || instigatorTag == null || victimTag == instigatorTag)
                return false;
            if (!TeamIds.AreTeammates(victimTag.Team, instigatorTag.Team))
                return false;
            TeamsDebug.Trace($"friendly fire off: dropped damage from {instigatorTag.name} to {victimTag.name} ({victimTag.Team}).",
                victimTag);
            return true;
        }
    }
}
