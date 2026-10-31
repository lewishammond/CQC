using System;
using System.Collections.Generic;
using CQC.Game.ShipDefinition;
using CQC.Game.Teams;
using JetBrains.Annotations;
using Unity.PlatformToolkit;
using UnityEngine;
using UnityEngine.InputSystem.Users;

namespace Game.Player
{
    public interface IPlayer : IScoreable
    {
        event Action PlayerInfoUpdated;
        int PlayerID { get; }
        InputUser InputUser { get; }
        IAccount Account { get; }
        string PilotName { get; set; }

        /// <summary>This player's colour. Defaults to <see cref="PlayerColors.ForId"/> for the player's ID; the team's
        /// colour while <see cref="ShowsTeamColour"/>.</summary>
        Color PlayerColor { get; set; }

        /// <summary>The team the host assigned this player for team modes; kept between matches, so a playlist mixing
        /// solo and team modes keeps the same sides. <see cref="TeamId.None"/> until assigned.</summary>
        TeamId Team { get => TeamId.None; set { } }

        /// <summary>Whether the player is wearing their team's colour: true while a team mode is chosen or playing.</summary>
        bool ShowsTeamColour { get => false; set { } }

        /// <summary>The player's team, or the alternating default (slot 1 A, slot 2 B, …) when the host hasn't assigned one.</summary>
        TeamId TeamOrDefault => Team != TeamId.None ? Team : TeamIds.Alternate(PlayerID - 1);

        void SetPlayerID(int playerID);
        int PlayerIndex => PlayerID - 1;
        GameObject SpawnedShip { get; set; }

        /// <summary>The ship the player locked in by readying up in the join menu; null while not ready.</summary>
        IShipDefinition SelectedShip { get; set; }

        string IScoreable.DisplayName => PilotName;
        Color IScoreable.DisplayColor => PlayerColor;
    }

    public class Player : IPlayer, IEquatable<Player>
    {
        public Player(int id, InputUser inputUser)
        {
            PlayerID = id;
            this.m_InputUser = inputUser;
            m_PilotName = string.Empty;
            m_PlayerColor = PlayerColors.ForId(id);
        }

        public Player(int id, InputUser inputUser, IAccount account)
        {
            PlayerID = id;
            this.m_InputUser = inputUser;
            m_Account = account;
            m_PilotName = string.Empty;
            m_PlayerColor = PlayerColors.ForId(id);
        }

        public event Action PlayerInfoUpdated;

        public int PlayerID { get; private set; }

        private readonly IAccount m_Account;
        public IAccount Account => m_Account;

        private readonly InputUser m_InputUser;
        public InputUser InputUser => m_InputUser;

        private string m_PilotName;
        public string PilotName
        {
            get => m_PilotName;
            set
            {
                m_PilotName = value ?? string.Empty;
                PlayerInfoUpdated?.Invoke();
            }
        }

        private Color m_PlayerColor;
        private bool m_PlayerColorOverridden;
        public Color PlayerColor
        {
            get => m_ShowsTeamColour ? global::Game.Player.Team.ColourOf(((IPlayer)this).TeamOrDefault) : m_PlayerColor;
            set
            {
                m_PlayerColor = value;
                m_PlayerColorOverridden = true;
                PlayerInfoUpdated?.Invoke();
            }
        }

        private TeamId m_Team;
        public TeamId Team
        {
            get => m_Team;
            set
            {
                if (m_Team == value)
                    return;
                m_Team = value;
                PlayerInfoUpdated?.Invoke();
            }
        }

        private bool m_ShowsTeamColour;
        public bool ShowsTeamColour
        {
            get => m_ShowsTeamColour;
            set
            {
                if (m_ShowsTeamColour == value)
                    return;
                m_ShowsTeamColour = value;
                PlayerInfoUpdated?.Invoke();
            }
        }

        public GameObject SpawnedShip { get; set; }

        public IShipDefinition SelectedShip { get; set; }

        void IPlayer.SetPlayerID(int playerID)
        {
            PlayerID = playerID;
            // A default colour follows the slot; one set explicitly stays with the player.
            if (!m_PlayerColorOverridden)
                m_PlayerColor = PlayerColors.ForId(playerID);
            PlayerInfoUpdated?.Invoke();
        }

        public bool Equals(Player other)
        {
            if (other is null)
                return false;

            if (ReferenceEquals(this, other))
                return true;

            return EqualityComparer<InputUser>.Default.Equals(m_InputUser, other.m_InputUser)
                   && EqualityComparer<IAccount>.Default.Equals(m_Account, other.m_Account);
        }

        public override bool Equals(object obj)
        {
            return obj is Player other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(m_InputUser, m_Account);
        }

        public static bool operator ==(Player left, Player right)
        {
            return EqualityComparer<Player>.Default.Equals(left, right);
        }

        public static bool operator !=(Player left, Player right)
        {
            return !(left == right);
        }
    }
}
