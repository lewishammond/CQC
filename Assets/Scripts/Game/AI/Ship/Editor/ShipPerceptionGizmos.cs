using System.Collections.Generic;
using CQC.Game.Ship;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Runtime;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.AI.Ship.Editor
{
    /// <summary>
    /// Scene view gizmos for a selected <see cref="ShipPerception"/>: each sensor's reach (cone, ring), and in Play Mode
    /// every contact — visible ones joined to the ship, remembered ones at their last-seen spot with how stale they are — and
    /// every bearing (off-screen arrow) as a line along its misjudged direction, longer when it feels nearer.
    /// </summary>
    [NoAutoStaticsCleanup] // Editor-only, immutable colours.
    internal static class ShipPerceptionGizmos
    {
        private const float k_MarkerRadius = 0.6f;

        // Debug-only colours, picked for contrast on the dark arena rather than from the game palette.
        private static readonly Color s_SensorColour = new(0.35f, 0.8f, 1f, 0.9f);
        private static readonly Color s_VisibleColour = new(0.2f, 1f, 0.3f, 1f);
        private static readonly Color s_RememberedColour = new(1f, 0.65f, 0.1f, 1f);
        private static readonly Color s_TruthColour = new(1f, 1f, 1f, 0.45f);
        private static readonly Color s_BearingColour = new(1f, 0.3f, 0.8f, 1f);
        private static readonly Color s_TeamBearingColour = new(0.4f, 0.6f, 1f, 0.6f);

        private const float k_BearingFarLength = 3f;
        private const float k_BearingNearLength = 9f;

        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void Draw(ShipPerception component, GizmoType type)
        {
            ITrackable trackable = component.GetComponentInParent<ITrackable>();
            ShipSnapshot self = ShipSnapshot.Capture(trackable, Time.time);
            if (!self.IsValid)
                return;

            IUtilityAgent agent = component.GetComponentInParent<IUtilityAgent>();
            UtilityDifficulty difficulty = agent != null ? agent.Difficulty : null;

            Gizmos.color = s_SensorColour;
            IReadOnlyList<ShipSensor> sensors = component.Sensors;
            for (int i = 0; i < sensors.Count; i++)
            {
                if (sensors[i] != null)
                    sensors[i].DrawGizmos(in self, difficulty);
            }

            if (Application.isPlaying)
            {
                DrawContacts(component, self.Position);
                DrawBearings(component, self.Position);
            }
        }

        private static void DrawBearings(ShipPerception component, Vector2 self)
        {
            IReadOnlyList<ShipBearing> bearings = component.Bearings;
            for (int i = 0; i < bearings.Count; i++)
            {
                ShipBearing bearing = bearings[i];
                float length = Mathf.Lerp(k_BearingFarLength, k_BearingNearLength, bearing.Strength);
                Vector2 tip = self + bearing.Direction * length;
                Vector2 back = -bearing.Direction * 1.2f;
                Vector2 side = new Vector2(-bearing.Direction.y, bearing.Direction.x) * 0.7f;

                Gizmos.color = bearing.IsTeammate ? s_TeamBearingColour : s_BearingColour;
                Gizmos.DrawLine(self, tip);
                Gizmos.DrawLine(tip, tip + back + side);
                Gizmos.DrawLine(tip, tip + back - side);
            }
        }

        private static void DrawContacts(ShipPerception component, Vector2 self)
        {
            IReadOnlyList<ShipContact> contacts = component.Contacts;
            for (int i = 0; i < contacts.Count; i++)
            {
                ShipContact contact = contacts[i];
                Vector2 seen = contact.LastSeen.Position;

                if (contact.IsVisible)
                {
                    Gizmos.color = s_VisibleColour;
                    Gizmos.DrawLine(self, seen);
                    Gizmos.DrawWireSphere(seen, k_MarkerRadius);
                    continue;
                }

                // Remembered: where it was, and (dimmer) where it really is now.
                Gizmos.color = s_RememberedColour;
                Gizmos.DrawWireSphere(seen, k_MarkerRadius);
                Handles.color = s_RememberedColour;
                Handles.DrawDottedLine(self, seen, 4f);
                Handles.Label(seen, $"{contact.Source.name}  {Time.time - contact.LastSeenTime:0.0}s ago");

                if (contact.Trackable != null && contact.Trackable.IsTrackable)
                {
                    Gizmos.color = s_TruthColour;
                    Gizmos.DrawLine(seen, contact.Trackable.Position);
                }
            }
        }
    }
}
