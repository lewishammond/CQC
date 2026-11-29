using System;
using System.Collections.Generic;
using CQC.Game.Arena;
using CQC.Game.GameModes;
using CQC.Game.Levels;
using CQC.Game.Props.Hill.Presentation;
using CQC.Game.Ship;
using CQC.Game.Teams;
using CQC.Game.UI.Palette;
using Game.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Props.Hill
{
    /// <summary>Where a hill is in its life and who is in it.</summary>
    public enum HillZoneState
    {
        /// <summary>Not the current hill: hidden, nobody scores.</summary>
        Inactive,
        /// <summary>Picked as the next hill but still locked by its activation delay.</summary>
        Pending,
        /// <summary>Live and empty.</summary>
        Neutral,
        /// <summary>Live with one scorer (pilot, or team in team modes) alone inside, scoring.</summary>
        Held,
        /// <summary>Live with rival scorers inside together; nobody scores.</summary>
        Contested,
    }

    /// <summary>
    /// One King of the Hill zone: a circle of <see cref="Radius"/> around a level's Objective Zone marker. Every physics
    /// step the current hill looks at the live ships inside it (alive, not respawning, inside the arena) and works out
    /// who holds it: one scorer alone (<see cref="MatchContext.TryGetScorer"/>, so teammates count as one) holds it and
    /// scores (<see cref="MatchContext.HillHeld"/>), two or more rivals contest it. State changes are raised through
    /// <see cref="MatchContext.HillStatusChanged"/> and <see cref="StatusChanged"/> (audio and other presentation listen
    /// there), and drawn through the optional <see cref="HillZoneView"/>.
    /// <para>
    /// Which hill is current, its activation delay and when it moves come from <see cref="HillRotation"/>. Without a
    /// mode (debug scenes) every hill is live on its own.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [AutoStaticsCleanup]
    public sealed partial class HillZone : MonoBehaviour
    {
        private struct ShipEntry
        {
            public ShipOwner Owner;
            public ShipLifecycle Lifecycle;
            public ShipTeam Team;
        }

        private const int NoShip = -1;

        private static readonly List<HillZone> s_All = new();
        private static readonly List<HillZone> s_Active = new();
        private static readonly Dictionary<ShipMovement, ShipEntry> s_Ships = new();
        // Stand-in scorers for team ships when no match is running (debug scenes, tests).
        [NoAutoStaticsCleanup] private static readonly object s_TeamAKey = new();
        [NoAutoStaticsCleanup] private static readonly object s_TeamBKey = new();

        [SerializeField, Min(0), Tooltip("The hill's number (its marker index). Fixed selection uses the lowest.")]
        private int index;
        [SerializeField, Min(0.1f), Tooltip("Ships inside this radius are in the hill, in world units.")]
        private float radius = 8f;
        [SerializeField, Tooltip("The look of the hill. Optional.")]
        private HillZoneView view;

        private readonly List<ShipMovement> m_Occupants = new();
        private readonly List<object> m_OccupantScorers = new();
        private readonly List<int> m_OccupantIds = new();
        private HillZoneState m_State = HillZoneState.Inactive;
        private object m_Holder;
        private int m_HolderShipId = NoShip;
        private int m_LastHolderShipId = NoShip;
        private ArenaBounds m_Arena;
        private bool m_Started;

        /// <summary>Every enabled hill.</summary>
        public static IReadOnlyList<HillZone> All => s_All;

        /// <summary>Every hill that is pending or live (usually one).</summary>
        public static IReadOnlyList<HillZone> Active => s_Active;

        /// <summary>Raised on this hill for every status it reports through <see cref="MatchContext.HillStatusChanged"/>.
        /// For presentation (audio); gameplay listens on the match context.</summary>
        public event Action<HillZone, HillStatus> StatusChanged;

        public int Index => index;
        public float Radius => radius;
        public Vector2 Position => transform.position;
        public HillZoneState State => m_State;
        public bool IsPending => m_State == HillZoneState.Pending;
        public bool IsLive => m_State is HillZoneState.Neutral or HillZoneState.Held or HillZoneState.Contested;
        public bool IsHeld => m_State == HillZoneState.Held;
        public bool IsContested => m_State == HillZoneState.Contested;

        /// <summary>A ship of the scorer holding the hill, or -1.</summary>
        public int HolderShipId => m_HolderShipId;

        /// <summary>A ship of the scorer that held the hill last (kept while contested; cleared when it empties), or -1.</summary>
        public int LastHolderShipId => m_LastHolderShipId;

        /// <summary>0 = just picked, 1 = live. 1 for a live hill, 0 for an inactive one.</summary>
        public float ActivationProgress01 => m_State switch {
            HillZoneState.Inactive => 0f,
            HillZoneState.Pending => HillRotation.IsConfigured ? HillRotation.ActivationProgress : 1f,
            _ => 1f,
        };

        /// <summary>Share of this hill's life left before it moves (1 = fresh); -1 when it never moves (Fixed, one hill,
        /// no mode) or isn't current.</summary>
        public float LifeLeft01 => HillRotation.IsConfigured && HillRotation.IsCurrent(this) ? HillRotation.LifeLeft01 : -1f;

        /// <summary>The current hill (pending or live): the rotation's pick, or the first active hill without a mode.</summary>
        public static HillZone Current => HillRotation.IsConfigured ? HillRotation.Current : s_Active.Count > 0 ? s_Active[0] : null;

        /// <summary>Marker index of <see cref="Current"/>, or -1.</summary>
        public static int CurrentIndex => Current != null ? Current.index : -1;

        /// <summary>The live ships inside at the last physics step (pending or live hills only). Don't keep it.</summary>
        public IReadOnlyList<ShipMovement> Occupants => m_Occupants;

        /// <summary>Whether ship <paramref name="shipId"/> was inside this live hill at its last occupancy check.</summary>
        public bool HasOccupant(int shipId) => IsLive && shipId != ShipOwner.NoOwner && m_OccupantIds.Contains(shipId);

        /// <summary>Whether ship <paramref name="shipId"/> is inside any live hill.</summary>
        public static bool IsInAnyHill(int shipId)
        {
            for (int i = 0; i < s_Active.Count; i++) {
                if (s_Active[i] != null && s_Active[i].HasOccupant(shipId))
                    return true;
            }
            return false;
        }

        /// <summary>The first enabled hill with marker index <paramref name="hillIndex"/>, or null.</summary>
        public static HillZone Find(int hillIndex)
        {
            if (hillIndex < 0)
                return null;
            for (int i = 0; i < s_All.Count; i++) {
                if (s_All[i].index == hillIndex)
                    return s_All[i];
            }
            return null;
        }

        /// <summary>Sets the marker index and radius. Call straight after instantiating, before Start.</summary>
        public void Setup(int hillIndex, float zoneRadius)
        {
            index = Mathf.Max(0, hillIndex);
            radius = Mathf.Max(0.1f, zoneRadius);
            if (view != null)
                view.SetRadius(radius);
        }

        /// <summary>Whether <paramref name="point"/> is inside the hill's radius.</summary>
        public bool Contains(Vector2 point) => (point - Position).sqrMagnitude <= radius * radius;

        /// <summary>Whether <paramref name="ship"/> counts as inside right now: alive, in the arena and in the radius.</summary>
        public bool IsInside(ShipMovement ship) => IsEligible(ship, out _) && Contains(ship.Position);

        /// <summary>Whether <paramref name="ship"/>'s scorer (its team in team modes) holds the hill.</summary>
        public bool IsHeldBy(ShipMovement ship) => m_Holder != null && ship != null && ScorerOf(ship, IdOf(ship)) == m_Holder;

        /// <summary>Whether <paramref name="a"/> and <paramref name="b"/> score for the same side (same pilot or team).</summary>
        public static bool SameSide(ShipMovement a, ShipMovement b)
            => a != null && b != null && (a == b || ScorerOf(a, IdOf(a)) == ScorerOf(b, IdOf(b)));

        /// <summary>How many ships inside (last physics step) score for a different side than <paramref name="ship"/>.</summary>
        public int CountRivalsInside(ShipMovement ship)
        {
            if (ship == null)
                return m_Occupants.Count;
            object own = ScorerOf(ship, IdOf(ship));
            int rivals = 0;
            for (int i = 0; i < m_Occupants.Count; i++) {
                if (m_Occupants[i] != ship && m_OccupantScorers[i] != own)
                    rivals++;
            }
            return rivals;
        }

        private void Reset()
        {
            view = GetComponentInChildren<HillZoneView>();
        }

        private void OnEnable()
        {
            if (!s_All.Contains(this))
                s_All.Add(this);
            if (m_Started)
                HillRotation.OnZoneEnabled(this);
        }

        private void OnDisable()
        {
            s_All.Remove(this);
            s_Active.Remove(this);
            if (s_All.Count == 0)
                s_Ships.Clear();
        }

        private void Start()
        {
            m_Started = true;
            var level = GetComponentInParent<LevelRoot>();
            if (level == null)
                level = LevelRoot.Current;
            m_Arena = level != null ? level.Arena : null;
            if (view != null)
                view.SetRadius(radius);
            RefreshFromRotation();
            HillRotation.OnZoneEnabled(this);
        }

        /// <summary>Matches this hill to the rotation: hidden unless current; live on its own when unconfigured.</summary>
        internal void RefreshFromRotation()
        {
            if (!HillRotation.IsConfigured) {
                if (m_State == HillZoneState.Inactive) {
                    SetState(HillZoneState.Neutral);
                    if (view != null)
                        view.SetLifeProgress(-1f);
                }
                return;
            }

            if (!HillRotation.IsCurrent(this)) {
                ClearHolder();
                SetState(HillZoneState.Inactive);
                return;
            }

            if (HillRotation.IsPending) {
                if (m_State != HillZoneState.Pending)
                    Open();
            } else if (!IsLive) {
                SetState(HillZoneState.Neutral);
            }
        }

        /// <summary>The rotation picked this hill: shown and pinged, locked until <see cref="GoLive"/>.</summary>
        internal void Open()
        {
            ClearHolder();
            SetState(HillZoneState.Pending);
            if (view != null)
                view.SetActivationProgress(0f);
            Raise(new HillStatusEvent(HillStatus.Activated, index));
        }

        /// <summary>The activation delay is over: the hill scores from now on.</summary>
        internal void GoLive()
        {
            if (view != null)
                view.SetActivationProgress(1f);
            SetState(HillZoneState.Neutral);
            Raise(new HillStatusEvent(HillStatus.Live, index));
        }

        /// <summary>The hill was scored out: it closes and hides.</summary>
        internal void Close()
        {
            int previous = m_HolderShipId >= 0 ? m_HolderShipId : m_LastHolderShipId;
            ClearHolder();
            m_Occupants.Clear();
            m_OccupantScorers.Clear();
            m_OccupantIds.Clear();
            m_State = HillZoneState.Inactive;
            s_Active.Remove(this);
            if (view != null)
                view.PlayMoved();
            Raise(new HillStatusEvent(HillStatus.Moving, index, -1, previous));
        }

        private void FixedUpdate()
        {
            if (m_State == HillZoneState.Inactive)
                return;

            GatherOccupants();
            float dt = Time.fixedDeltaTime;

            if (m_State == HillZoneState.Pending) {
                if (view != null)
                    view.SetActivationProgress(HillRotation.ActivationProgress);
                HillRotation.Step(this, dt, 0f);
                return;
            }

            float held = ResolveHolder(dt);
            HillRotation.Step(this, dt, held);
            if (view != null && IsLive)
                view.SetLifeProgress(HillRotation.IsConfigured ? HillRotation.LifeLeft01 : -1f);
        }

        private void GatherOccupants()
        {
            m_Occupants.Clear();
            m_OccupantScorers.Clear();
            m_OccupantIds.Clear();
            IReadOnlyList<ShipMovement> ships = ShipRegistry.All;
            for (int i = 0; i < ships.Count; i++) {
                ShipMovement ship = ships[i];
                if (!IsEligible(ship, out int shipId) || !Contains(ship.Position))
                    continue;
                m_Occupants.Add(ship);
                m_OccupantIds.Add(shipId);
                m_OccupantScorers.Add(ScorerOf(ship, shipId));
            }
        }

        // Works out who holds the live hill this step, raises the changes and the held events. Returns the seconds held.
        private float ResolveHolder(float dt)
        {
            object sole = null;
            bool contested = false;
            for (int i = 0; i < m_OccupantScorers.Count; i++) {
                object scorer = m_OccupantScorers[i];
                if (sole == null)
                    sole = scorer;
                else if (scorer != sole) {
                    contested = true;
                    break;
                }
            }

            if (contested) {
                if (m_State != HillZoneState.Contested) {
                    m_Holder = null;
                    m_HolderShipId = NoShip;
                    SetState(HillZoneState.Contested);
                    // HolderShipId on Contested = the scorer that held it before (or -1), for the HUD.
                    Raise(new HillStatusEvent(HillStatus.Contested, index, m_LastHolderShipId, m_LastHolderShipId));
                }
                return 0f;
            }

            if (sole == null) {
                if (m_State != HillZoneState.Neutral) {
                    int previous = m_LastHolderShipId;
                    ClearHolder();
                    SetState(HillZoneState.Neutral);
                    Raise(new HillStatusEvent(HillStatus.Neutral, index, -1, previous));
                }
                return 0f;
            }

            if (m_State != HillZoneState.Held || sole != m_Holder) {
                int previous = m_LastHolderShipId;
                m_Holder = sole;
                m_HolderShipId = m_OccupantIds[0];
                m_LastHolderShipId = m_HolderShipId;
                SetState(HillZoneState.Held);
                Superficial35Swatch swatch = SwatchOf(sole);
                if (view != null)
                    view.PlayCaptured(swatch);
                Raise(new HillStatusEvent(HillStatus.Captured, index, m_HolderShipId, previous));
            } else {
                // Keep the reported holder on a ship that is still inside.
                m_HolderShipId = m_OccupantIds[0];
                m_LastHolderShipId = m_HolderShipId;
            }

            if (MatchContext.HasInstance) {
                MatchContext match = MatchContext.Instance;
                for (int i = 0; i < m_OccupantIds.Count; i++)
                    match.RaiseHillHeld(new HillHeldEvent(m_OccupantIds[i], index, dt, isLead: i == 0));
            }
            return dt;
        }

        private void ClearHolder()
        {
            m_Holder = null;
            m_HolderShipId = NoShip;
            m_LastHolderShipId = NoShip;
        }

        private void SetState(HillZoneState state)
        {
            m_State = state;
            if (state == HillZoneState.Inactive)
                s_Active.Remove(this);
            else if (!s_Active.Contains(this))
                s_Active.Add(this);

            if (view == null)
                return;
            if (state == HillZoneState.Held && m_Holder != null)
                view.SetHolderColour(SwatchOf(m_Holder));
            view.SetState(state switch {
                HillZoneState.Pending => HillVisualState.Pending,
                HillZoneState.Neutral => HillVisualState.Neutral,
                HillZoneState.Held => HillVisualState.Held,
                HillZoneState.Contested => HillVisualState.Contested,
                _ => HillVisualState.Hidden,
            });
        }

        private void Raise(HillStatusEvent status)
        {
            if (MatchContext.HasInstance)
                MatchContext.Instance.RaiseHillStatusChanged(status);
            StatusChanged?.Invoke(this, status.Status);
        }

        private bool IsEligible(ShipMovement ship, out int shipId)
        {
            shipId = ShipOwner.NoOwner;
            if (ship == null || !ship.isActiveAndEnabled || !ship.IsTrackable)
                return false;
            ShipEntry entry = EntryOf(ship);
            if (entry.Lifecycle != null && !entry.Lifecycle.IsAlive)
                return false;
            if (m_Arena != null && !m_Arena.Contains(ship.Position))
                return false;
            shipId = entry.Owner != null ? entry.Owner.ShipId : ShipOwner.NoOwner;
            return true;
        }

        private static int IdOf(ShipMovement ship)
        {
            ShipEntry entry = EntryOf(ship);
            return entry.Owner != null ? entry.Owner.ShipId : ShipOwner.NoOwner;
        }

        private static ShipEntry EntryOf(ShipMovement ship)
        {
            if (s_Ships.TryGetValue(ship, out ShipEntry entry) && entry.Owner != null)
                return entry;
            entry.Owner = ship.GetComponentInParent<ShipOwner>();
            if (entry.Owner == null)
                entry.Owner = ship.GetComponentInChildren<ShipOwner>(true);
            entry.Lifecycle = ship.GetComponentInParent<ShipLifecycle>();
            entry.Team = ship.GetComponentInParent<ShipTeam>();
            s_Ships[ship] = entry;
            return entry;
        }

        // Who a ship scores for: the match's scorer (its team in team modes, else its pilot); without a match, its team
        // tag or the ship itself.
        private static object ScorerOf(ShipMovement ship, int shipId)
        {
            if (MatchContext.HasInstance && MatchContext.Instance.TryGetScorer(shipId, out IScoreable scorer))
                return scorer;
            ShipEntry entry = EntryOf(ship);
            TeamId team = entry.Team != null ? entry.Team.Team : TeamId.None;
            return team switch {
                TeamId.A => s_TeamAKey,
                TeamId.B => s_TeamBKey,
                _ => ship,
            };
        }

        private static Superficial35Swatch SwatchOf(object scorer)
        {
            if (scorer is IScoreable scoreable)
                return NearestSwatch(scoreable.DisplayColor);
            if (scorer == s_TeamAKey)
                return Superficial35Swatch.Blue;
            if (scorer == s_TeamBKey)
                return Superficial35Swatch.Red;
            return Superficial35Swatch.White;
        }

        /// <summary>The Superficial35 swatch closest to <paramref name="colour"/> (same weighting as the palette's Nearest).</summary>
        public static Superficial35Swatch NearestSwatch(Color colour)
        {
            Color[] all = Superficial35PaletteUtility.All;
            float best = float.MaxValue;
            int pick = (int)Superficial35Swatch.White;
            for (int i = 0; i < all.Length; i++) {
                float dr = all[i].r - colour.r, dg = all[i].g - colour.g, db = all[i].b - colour.b;
                float distance = dr * dr * 0.3f + dg * dg * 0.59f + db * db * 0.11f;
                if (distance < best) {
                    best = distance;
                    pick = i;
                }
            }
            return (Superficial35Swatch)pick;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Superficial35Palette.Violet;
            const int segments = 48;
            Vector3 previous = transform.position + Vector3.right * radius;
            for (int i = 1; i <= segments; i++) {
                float angle = i * Mathf.PI * 2f / segments;
                Vector3 next = transform.position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
        }
    }
}
