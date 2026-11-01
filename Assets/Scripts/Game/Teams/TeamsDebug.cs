using System.Diagnostics;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CQC.Game.Teams
{
    /// <summary>
    /// One place for team diagnostics. Every message starts with "[Teams]" so the Console search box shows the whole story
    /// of a match: who joined which team, which spawner each ship took, and (with <see cref="Verbose"/>) every hit that
    /// friendly fire dropped. Turn Verbose on from the ShipTeam inspector or by setting it in code.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class TeamsDebug
    {
        public const string Prefix = "[Teams] ";

        /// <summary>Logs per-hit events (friendly fire drops, respawn picks). Off by default because they spam.</summary>
        public static bool Verbose { get; set; }

        public static void Log(string message, Object context = null) => Debug.Log(Prefix + message, context);

        public static void Warn(string message, Object context = null) => Debug.LogWarning(Prefix + message, context);

        /// <summary>Only logs when <see cref="Verbose"/> is on, and is stripped from release builds.</summary>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        public static void Trace(string message, Object context = null)
        {
            if (Verbose)
                Debug.Log(Prefix + message, context);
        }

        public static string Describe(GameObject ship) =>
            ship == null ? "<none>" : $"{ship.name} ({ShipTeam.Of(ship)})";
    }
}
