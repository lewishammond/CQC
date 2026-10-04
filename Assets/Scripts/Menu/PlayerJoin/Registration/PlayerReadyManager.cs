using System.Collections.Generic;
using CQC.Game.Loading;
using CQC.Game.Playlists;
using Game.Player;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>
    /// Tracks which joined players have readied up. Sits next to PlayerLeaveMonitor: readying a player
    /// suppresses the leave/quit action (see PlayerLeaveMonitor.OnLeaveActionPerformed) so pressing the
    /// same button un-readies instead of leaving, mirroring NameSelectionFlow's Exit-not-Leave behaviour.
    /// </summary>
    public sealed class PlayerReadyManager : MonoBehaviour
    {
        private readonly HashSet<IPlayer> m_ReadyPlayers = new();
        private readonly Dictionary<IPlayer, int> m_LeaveConsumedFrame = new();
        private readonly HashSet<IPlayer> m_NameUiOpenPlayers = new();
        private IPlayerDatabase m_PlayerDatabase;
        // Everyone was ready but the player count didn't suit the playlist; a leave can then complete the ready-up.
        private bool m_ReadyBlockedByPlayerCount;

        public event System.Action<IPlayer, bool> ReadyChanged;
        /// <summary>Raised when every joined player becomes ready; the ready countdown starts here.</summary>
        [FormerlySerializedAs("onAllReady")]
        public UnityEvent OnEveryoneReady;
        /// <summary>Raised when the ready countdown finishes and the game can load.</summary>
        public UnityEvent OnReadyToLoad;

        public int ReadyCount => m_ReadyPlayers.Count;

        /// <summary>Player counts the active playlist allows; <see cref="PlayerRange.Any"/> without one.</summary>
        public static PlayerRange AllowedPlayerCounts
        {
            get
            {
                var playlist = GameStartupInfo.CurrentPlaylist;
                return playlist != null && !playlist.IsEmpty ? playlist.PlayerRange : PlayerRange.Any;
            }
        }

        /// <summary>Whether the joined player count suits every playlist entry.</summary>
        public bool PlayerCountAllowed => m_PlayerDatabase != null && AllowedPlayerCounts.Contains(m_PlayerDatabase.PlayerCount);

        /// <summary>
        /// True once every currently-joined player is ready (requires at least one player) and the player count suits
        /// the playlist.
        /// </summary>
        public bool AllReady => EveryJoinedPlayerReady && PlayerCountAllowed;

        private bool EveryJoinedPlayerReady
        {
            get
            {
                if (m_PlayerDatabase == null || m_PlayerDatabase.PlayerCount == 0)
                    return false;

                foreach (IPlayer player in m_PlayerDatabase.Players)
                {
                    if (!m_ReadyPlayers.Contains(player))
                        return false;
                }

                return true;
            }
        }

        private void OnEnable()
        {
            m_PlayerDatabase = IPlayerDatabase.Get();
            m_PlayerDatabase.PlayerRemoved += OnPlayerRemoved;
            m_PlayerDatabase.PlayersChanged += SynchronizeReadyPlayers;
        }

        private void OnDisable()
        {
            if (m_PlayerDatabase != null)
            {
                m_PlayerDatabase.PlayerRemoved -= OnPlayerRemoved;
                m_PlayerDatabase.PlayersChanged -= SynchronizeReadyPlayers;
                m_PlayerDatabase = null;
            }

            m_ReadyPlayers.Clear();
            m_LeaveConsumedFrame.Clear();
            m_NameUiOpenPlayers.Clear();
        }

        public bool IsReady(IPlayer player) => player != null && m_ReadyPlayers.Contains(player);

        /// <summary>
        /// Sets a player's ready state. Ignored if the request would un-ready a player while every
        /// player is already ready (see plan: "when all players are ready no player can press UnReady").
        /// </summary>
        public void SetReady(IPlayer player, bool ready)
        {
            if (player == null)
                return;

            if (!ready && AllReady)
            {
                #if CQC_DEBUG_PLAYER_READY && EXT_DEBUG_ENABLE
                extDebug.Notifications.DN.Notify(this,
                    $"Player {player.PlayerID} tried to un-ready while all players are ready; ignored.", 1f);
                #endif
                return;
            }

            bool changed = ready ? m_ReadyPlayers.Add(player) : m_ReadyPlayers.Remove(player);
            if (!changed)
                return;

            #if CQC_DEBUG_PLAYER_READY && EXT_DEBUG_ENABLE
            extDebug.Notifications.DN.Notify(this,
                $"Player {player.PlayerID} is now {(ready ? "READY" : "NOT READY")}. ({ReadyCount}/{m_PlayerDatabase?.PlayerCount ?? 0} ready)", 1f);
            #endif

            ReadyChanged?.Invoke(player, ready);

            m_ReadyBlockedByPlayerCount = EveryJoinedPlayerReady && !PlayerCountAllowed;
            if (m_ReadyBlockedByPlayerCount)
                Debug.Log($"[PlayerReady] Everyone is ready, but the playlist needs {AllowedPlayerCounts} players.", this);

            if (ready && AllReady)
            {
                #if CQC_DEBUG_PLAYER_READY && EXT_DEBUG_ENABLE
                extDebug.Notifications.DN.Notify(this, "All players ready.", 2f);
                #endif
                OnEveryoneReady?.Invoke();
            }
        }

        /// <summary>Called by the ready countdown once it finishes.</summary>
        public void NotifyReadyToLoad() => OnReadyToLoad?.Invoke();

        /// <summary>
        /// Marks that this player's leave/exit input was already handled this frame (e.g. un-readying,
        /// or exiting the name UI) so PlayerLeaveMonitor's shared Leave action doesn't also remove them.
        /// </summary>
        public void ConsumeLeave(IPlayer player)
        {
            if (player == null)
                return;

            m_LeaveConsumedFrame[player] = Time.frameCount;
        }

        public bool WasLeaveConsumed(IPlayer player)
        {
            return player != null &&
                   m_LeaveConsumedFrame.TryGetValue(player, out int frame) &&
                   frame == Time.frameCount;
        }

        /// <summary>
        /// Reports whether a player's name selection UI is currently open. NameSelectionFlow (in the
        /// NameSelection assembly, which references this one) reports its open/closed state here so
        /// PlayerLeaveMonitor - which cannot reference NameSelectionFlow directly without creating an
        /// asmdef cycle - can query live state instead of relying on the retroactive ConsumeLeave flag.
        /// </summary>
        public void SetNameUiOpen(IPlayer player, bool open)
        {
            if (player == null)
                return;

            if (open)
                m_NameUiOpenPlayers.Add(player);
            else
                m_NameUiOpenPlayers.Remove(player);
        }

        public bool IsNameUiOpen(IPlayer player) => player != null && m_NameUiOpenPlayers.Contains(player);

        private void OnPlayerRemoved(IPlayer player)
        {
            m_ReadyPlayers.Remove(player);
            m_LeaveConsumedFrame.Remove(player);
            m_NameUiOpenPlayers.Remove(player);

            // Too many players for the playlist were all ready; with one gone the rest may now be good to go.
            if (m_ReadyBlockedByPlayerCount && AllReady)
            {
                m_ReadyBlockedByPlayerCount = false;
                OnEveryoneReady?.Invoke();
            }
        }

        private void SynchronizeReadyPlayers()
        {
            if (m_PlayerDatabase == null)
                return;

            m_ReadyPlayers.RemoveWhere(player => !m_PlayerDatabase.DoesPlayerExist(player));
            m_NameUiOpenPlayers.RemoveWhere(player => !m_PlayerDatabase.DoesPlayerExist(player));
        }
    }
}
