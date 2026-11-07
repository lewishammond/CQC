using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Levels;
using CQC.Game.Maps;
using UnityEngine;

namespace CQC.Game.UI.Koth
{
    /// <summary>
    /// What the HUD knows about the current hill, built only from <see cref="MatchContext.HillStatusChanged"/> and the
    /// level's Objective Zone markers, so the HUD never reaches into the hill's gameplay code.
    /// </summary>
    public sealed class HillHudTracker
    {
        private readonly List<LevelMarker> m_Markers = new();
        private MatchContext m_Events;

        /// <summary>Raised after the tracker has taken in a status change.</summary>
        public event Action<HillStatusEvent> Changed;

        /// <summary>Whether a hill is picked (pending or live). False before the first hill and while one moves.</summary>
        public bool HasHill { get; private set; }
        public int HillIndex { get; private set; } = -1;
        public HillStatus Status { get; private set; }
        public bool IsPending => HasHill && Status == HillStatus.Activated;
        public bool IsContested => HasHill && Status == HillStatus.Contested;
        public bool IsHeld => HasHill && Status == HillStatus.Captured;
        /// <summary>A ship of the scorer holding the hill (or that held it before it was contested); negative for none.</summary>
        public int HolderShipId { get; private set; } = -1;
        public Vector2 Position { get; private set; }
        public float Radius { get; private set; }

        public void Bind(MatchContext events)
        {
            Unbind();
            m_Events = events;
            HasHill = false;
            HillIndex = -1;
            HolderShipId = -1;
            if (m_Events != null)
                m_Events.HillStatusChanged += OnStatus;
        }

        public void Unbind()
        {
            if (m_Events != null)
                m_Events.HillStatusChanged -= OnStatus;
            m_Events = null;
        }

        /// <summary>Feeds a status change in by hand, with the hill's place; used by the HUD debug scene.</summary>
        public void Push(HillStatusEvent status, Vector2 position, float radius)
        {
            Position = position;
            Radius = radius;
            HillIndex = status.HillIndex;
            HasHill = true;
            Apply(status);
        }

        /// <summary>Whether <paramref name="point"/> is inside the current hill.</summary>
        public bool Contains(Vector2 point) => HasHill && (point - Position).sqrMagnitude <= Radius * Radius;

        private void OnStatus(HillStatusEvent status)
        {
            if (status.Status != HillStatus.Moving && (status.HillIndex != HillIndex || !HasHill))
                FindMarker(status.HillIndex);
            Apply(status);
        }

        private void Apply(HillStatusEvent status)
        {
            HasHill = status.Status != HillStatus.Moving;
            HolderShipId = status.Status is HillStatus.Captured or HillStatus.Contested ? status.HolderShipId : -1;
            HillIndex = status.HillIndex;
            Status = status.Status;
            Changed?.Invoke(status);
        }

        private void FindMarker(int index)
        {
            var level = LevelRoot.Current;
            if (level == null)
                return;
            level.GetMarkers(LevelMarkerRole.ObjectiveZone, m_Markers);
            foreach (var marker in m_Markers)
            {
                if (marker.Index != index)
                    continue;
                Position = marker.Position;
                Radius = marker.Radius;
                return;
            }
        }
    }
}
