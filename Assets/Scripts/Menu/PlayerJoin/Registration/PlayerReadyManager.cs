using CQC.Game.DebugMenu;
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
        // Everyone was ready but there were more players than the playlist allows; a leave can then complete the ready-up.
        private bool m_ReadyBlockedByPlayerCount;

        public event System.Action<IPlayer, bool> ReadyChanged;
        /// <summary>Raised when every joined player becomes ready; the join menu moves on to Bot Setup here.</summary>
        [FormerlySerializedAs("onAllReady")]
        public UnityEvent OnEveryoneReady;

        public int ReadyCount => m_ReadyPlayers.Count;

        /// <summary>Total player counts (humans + bots) the active playlist allows; <see cref="PlayerRange.Any"/> without one.</summary>
        public static PlayerRange AllowedPlayerCounts => GameStartupInfo.AllowedPlayerCounts;

        /// <summary>
        /// Whether the joined player count can go on to Bot Setup: at least one and no more than the playlist allows.
        /// Bots fill any shortfall below the playlist's minimum.
        /// </summary>
        public bool PlayerCountAllowed => m_PlayerDatabase != null &&
                                          PlaylistRules.HumanRange(AllowedPlayerCounts).Contains(m_PlayerDatabase.PlayerCount);

        /// <summary>
        /// True once every currently-joined player is ready (requires at least one player) and there aren't more
        /// players than the playlist allows.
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
                    $"Player {player.PlayerID} tried to un-ready while all players are ready; ignored.", DebugNotify.Brief);
                #endif
                return;
            }

            bool changed = ready ? m_ReadyPlayers.Add(player) : m_ReadyPlayers.Remove(player);
            if (!changed)
                return;

            #if CQC_DEBUG_PLAYER_READY && EXT_DEBUG_ENABLE
            extDebug.Notifications.DN.Notify(this,
                $"Player {player.PlayerID} is now {(ready ? "READY" : "NOT READY")}. ({ReadyCount}/{m_PlayerDatabase?.PlayerCount ?? 0} ready)", DebugNotify.Brief);
            #endif

            ReadyChanged?.Invoke(player, ready);

            m_ReadyBlockedByPlayerCount = EveryJoinedPlayerReady && !PlayerCountAllowed;
            if (m_ReadyBlockedByPlayerCount)
                Debug.Log($"[PlayerReady] Everyone is ready, but the playlist allows at most {AllowedPlayerCounts.Max} players.", this);

            if (ready && AllReady)
            {
                #if CQC_DEBUG_PLAYER_READY && EXT_DEBUG_ENABLE
                extDebug.Notifications.DN.Notify(this, "All players ready.", DebugNotify.Standard);
                #endif
                OnEveryoneReady?.Invoke();
            }
        }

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
