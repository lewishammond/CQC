using System.Collections.Generic;
using CQC.Game.Physics;
using CQC.Game.Ship;
using CQC.Game.Teams;
using CQC.Game.Utils.Timers;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Runtime;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.Serialization;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// What this AI ship knows exists, before any decision: the contacts its sensors have noticed and not yet forgotten.
    /// Graph nodes read it through <c>brain.Agent.GetCachedComponent&lt;ShipPerception&gt;()</c>, so it must sit on the
    /// same GameObject as the <see cref="UtilityAgent"/>.
    /// </summary>
    public sealed class ShipPerception : MonoBehaviour, IShipContactSource
    {
        [Tooltip("Seconds between sensor scans.")]
        [FormerlySerializedAs("refreshInterval")]
        [SerializeField] private ByDifficulty<float> m_RefreshInterval = new(1 / 15f);

        [Tooltip("Seconds a contact is remembered after it was last seen.")]
        [SerializeField] private ByDifficulty<float> m_MemoryDuration = new(12f);

        [Tooltip("Seconds past the last sighting the pilot keeps carrying a lost contact along its last velocity.")]
        [SerializeField] private ByDifficulty<float> m_GuessAheadSeconds = new(1.5f);

        [Tooltip("Ways of noticing ships. A ship is seen when any of them sees it.")]
        [FormerlySerializedAs("sensors")]
        [SerializeField] private ShipSensor[] m_Sensors = System.Array.Empty<ShipSensor>();

        private readonly List<ShipContact> m_Contacts = new();
        private readonly CountdownTimer m_RefreshTimer = new();

        private ITrackable m_Self;
        private IUtilityAgent m_Agent;
        private PhysicsBody m_OwnerBody;

        /// <summary>Every known contact. Index it with a for loop; foreach through the interface allocates.</summary>
        public IReadOnlyList<ShipContact> Contacts => m_Contacts;

        /// <summary>The sensors this AI notices ships with (for debug drawing).</summary>
        public IReadOnlyList<ShipSensor> Sensors => m_Sensors;

        /// <summary>Replaces the sensors, e.g. when a bot installer adds this component at runtime.</summary>
        public void SetSensors(ShipSensor[] sensors) => m_Sensors = sensors ?? System.Array.Empty<ShipSensor>();

        /// <summary>Replaces how long contacts are remembered and guessed ahead (bot installer).</summary>
        public void SetMemory(ByDifficulty<float> memoryDuration, ByDifficulty<float> guessAheadSeconds)
        {
            m_MemoryDuration = memoryDuration;
            m_GuessAheadSeconds = guessAheadSeconds;
        }

        /// <summary>The contact for <paramref name="source"/>, if this AI knows about it.</summary>
        public bool TryGet(Object source, out ShipContact contact)
        {
            int index = IndexOf(source);
            contact = index >= 0 ? m_Contacts[index] : default;
            return index >= 0;
        }

        private void Awake()
        {
            m_Self = GetComponentInParent<ITrackable>();
            m_Agent = GetComponentInParent<IUtilityAgent>();
            m_RefreshTimer.Start(RefreshInterval());
        }

        private void OnDisable() => m_Contacts.Clear();

        private void Update()
        {
            m_RefreshTimer.Advance(Time.deltaTime);
            if (!m_RefreshTimer.IsDone())
                return;

            Refresh(Time.time);
            m_RefreshTimer.Start(RefreshInterval());
        }

        private UtilityDifficulty Difficulty => m_Agent != null ? m_Agent.Difficulty : null;

        /// <summary>Seconds between sensor scans for this ship's difficulty.</summary>
        private float RefreshInterval() => m_RefreshInterval.Get(Difficulty);

        /// <summary>Checks every other ship with the sensors, then forgets contacts that are gone or stale.</summary>
        private void Refresh(float time)
        {
            ShipSnapshot self = ShipSnapshot.Capture(m_Self, time);
            if (!self.IsValid)
                return;

            if (!m_OwnerBody.isValid)
                m_OwnerBody = PhysicsUtils.BodyOf(m_Self as Object);

            UtilityDifficulty difficulty = Difficulty;
            float guessAhead = m_GuessAheadSeconds.Get(difficulty);
            IReadOnlyList<ShipMovement> ships = ShipRegistry.All;
            for (int i = 0; i < ships.Count; i++)
            {
                ShipMovement ship = ships[i];
                if (ReferenceEquals(ship, m_Self))
                    continue;

                ShipSnapshot state = ShipSnapshot.Capture(ship, time);
                if (!state.IsValid)
                    continue;

                int index = IndexOf(ship);
                // Known contacts reuse their cached body; a not-yet-seen ship needs a lookup until it is noticed.
                PhysicsBody body = index >= 0 ? m_Contacts[index].Body : PhysicsUtils.BodyOf(ship);

                var query = new ShipSensorQuery(gameObject, in self, ship, in state, difficulty, time, m_OwnerBody, body);
                bool seen = IsSeen(in query);

                if (index < 0)
                {
                    if (!seen)
                        continue;

                    TeamId team = ShipTeam.Of(ship.gameObject);
                    m_Contacts.Add(new ShipContact(ship, ship, body)
                    {
                        FirstSeenTime = time,
                        Team = team,
                        IsTeammate = TeamIds.AreTeammates(ShipTeam.Of(gameObject), team),
                    });
                    index = m_Contacts.Count - 1;
                }

                ShipContact contact = m_Contacts[index];
                contact.IsVisible = seen;
                contact.GuessAheadSeconds = guessAhead;
                if (seen)
                {
                    contact.LastSeen = state;
                    contact.LastSeenTime = time;
                }

                m_Contacts[index] = contact;
            }

            Forget(time);
        }

        /// <summary>Drops contacts whose ship is gone, or that haven't been seen for longer than the memory lasts.</summary>
        private void Forget(float time)
        {
            float memory = m_MemoryDuration.Get(Difficulty);

            // Backwards, so removing one doesn't shift the contacts still to check.
            for (int i = m_Contacts.Count - 1; i >= 0; i--)
            {
                ShipContact contact = m_Contacts[i];
                bool gone = contact.Source == null || contact.Trackable == null || !contact.Trackable.IsTrackable;
                if (gone || time - contact.LastSeenTime > memory)
                    m_Contacts.RemoveAt(i);
            }
        }

        private bool IsSeen(in ShipSensorQuery query)
        {
            for (int i = 0; i < m_Sensors.Length; i++)
            {
                ShipSensor sensor = m_Sensors[i];
                if (sensor != null && sensor.CanSee(in query))
                    return true;
            }

            return false;
        }

        private int IndexOf(Object source)
        {
            for (int i = 0; i < m_Contacts.Count; i++)
            {
                if (m_Contacts[i].Source == source)
                    return i;
            }

            return -1;
        }
    }
}
