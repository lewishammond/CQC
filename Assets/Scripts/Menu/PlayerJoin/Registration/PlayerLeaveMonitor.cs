using CQC.Game.DebugMenu;
using System;
using System.Collections.Generic;
using CQC.Game.Menu.Transitions;
using Game.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Menu.PlayerJoin
{
    internal sealed class PlayerLeaveMonitor : MonoBehaviour
    {
        [SerializeField] private InputActionReference leaveAction;
        [SerializeField] private PlayerReadyManager readyManager;
        [SerializeField, Tooltip("Playlist; where Leave from any device goes while nobody has joined. Optional.")]
        private SceneTransitionTrigger backWhenEmpty;
        [Header("Controller Disconnect")]
        [Tooltip("Seconds to keep a player's slot and JoinUI after their device is lost.")]
        [SerializeField, Min(0f)] private float disconnectGraceSeconds = 10f;

        private readonly HashSet<IPlayer> m_RegisteredPlayers = new();
        private readonly Dictionary<IPlayer, float> m_DisconnectDeadlines = new();
        private readonly List<IPlayer> m_ExpiredPlayers = new();
        private IPlayerDatabase m_PlayerDatabase;
        private InputAction m_LeaveAction;
        private bool m_EnabledLeaveAction;
        private bool m_IsListening;

        /// <summary>Leave was pressed while nobody has joined: the screen should go back.</summary>
        public event Action BackRequested;

        private void OnEnable()
        {
            m_PlayerDatabase = IPlayerDatabase.Get();
            m_PlayerDatabase.PlayerAdded += OnPlayerAdded;
            m_PlayerDatabase.PlayerRemoved += OnPlayerRemoved;
            m_PlayerDatabase.PlayersChanged += SynchronizeRegisteredPlayers;
            SynchronizeRegisteredPlayers();
        }

        private void OnDisable()
        {
            StopListening();
            if (m_PlayerDatabase != null)
            {
                m_PlayerDatabase.PlayerAdded -= OnPlayerAdded;
                m_PlayerDatabase.PlayerRemoved -= OnPlayerRemoved;
                m_PlayerDatabase.PlayersChanged -= SynchronizeRegisteredPlayers;
                m_PlayerDatabase = null;
            }

            m_RegisteredPlayers.Clear();
        }

        private void Update()
        {
            ProcessExpiredDisconnects(Time.unscaledTime);
        }

        public void StartListening()
        {
            if (m_IsListening)
                return;

            InputUser.onChange += OnUserChange;
            m_IsListening = true;

            foreach (IPlayer player in m_RegisteredPlayers)
            {
                if (player.InputUser.lostDevices.Count > 0)
                    m_DisconnectDeadlines.TryAdd(player, Time.unscaledTime + disconnectGraceSeconds);
            }

            if (leaveAction == null || leaveAction.action == null)
                return;

            m_LeaveAction = leaveAction.action;
            m_LeaveAction.performed += OnLeaveActionPerformed;
            if (!m_LeaveAction.enabled)
            {
                m_LeaveAction.Enable();
                m_EnabledLeaveAction = true;
            }
        }

        public void StopListening()
        {
            if (!m_IsListening)
                return;

            InputUser.onChange -= OnUserChange;
            if (m_LeaveAction != null)
            {
                m_LeaveAction.performed -= OnLeaveActionPerformed;
                if (m_EnabledLeaveAction)
                    m_LeaveAction.Disable();
            }

            m_LeaveAction = null;
            m_EnabledLeaveAction = false;
            m_IsListening = false;
            m_DisconnectDeadlines.Clear();
        }

        private void OnPlayerAdded(IPlayer player)
        {
            if (player.InputUser.valid)
                m_RegisteredPlayers.Add(player);
        }

        private void OnPlayerRemoved(IPlayer player)
        {
            m_RegisteredPlayers.Remove(player);
            m_DisconnectDeadlines.Remove(player);
        }

        private void SynchronizeRegisteredPlayers()
        {
            if (m_PlayerDatabase == null)
                return;

            var currentPlayers = new HashSet<IPlayer>();
            foreach (IPlayer player in m_PlayerDatabase.Players)
            {
                if (player.InputUser.valid)
                    currentPlayers.Add(player);
            }

            m_RegisteredPlayers.IntersectWith(currentPlayers);
            m_RegisteredPlayers.UnionWith(currentPlayers);
        }

        private void OnLeaveActionPerformed(InputAction.CallbackContext context)
        {
            if (m_PlayerDatabase == null || m_PlayerDatabase.IsLocked || context.control == null)
                return;

            foreach (IPlayer player in m_RegisteredPlayers)
            {
                if (!PlayerOwnsDevice(player, context.control.device))
                    continue;

                // The name UI's Exit action shares a binding with this Leave action (e.g. gamepad East /
                // keyboard N), and InputAction callback order between the two isn't guaranteed - so this
                // checks live state rather than relying solely on the retroactive ConsumeLeave flag below.
                if (readyManager != null && readyManager.IsNameUiOpen(player))
                {
                    #if CQC_DEBUG_PLAYER_READY && EXT_DEBUG_ENABLE
                    extDebug.Notifications.DN.Notify(this,
                        $"Leave suppressed for Player {player.PlayerID}: name selection UI is open.", DebugNotify.Brief);
                    #endif
                    return;
                }

                // A ready player un-readies instead of leaving outright; a player whose Leave input was
                // already handled elsewhere this frame (e.g. the name UI's Exit) is left alone entirely.
                if (readyManager != null && readyManager.WasLeaveConsumed(player))
                {
                    #if CQC_DEBUG_PLAYER_READY && EXT_DEBUG_ENABLE
                    extDebug.Notifications.DN.Notify(this,
                        $"Leave ignored for Player {player.PlayerID}: already consumed this frame.", DebugNotify.Brief);
                    #endif
                    return;
                }

                if (readyManager != null && readyManager.IsReady(player))
                {
                    #if CQC_DEBUG_PLAYER_READY && EXT_DEBUG_ENABLE
                    extDebug.Notifications.DN.Notify(this,
                        $"Leave un-readies Player {player.PlayerID} instead of removing them.", DebugNotify.Brief);
                    #endif
                    readyManager.SetReady(player, false);
                    return;
                }

                RemovePlayer(player);
                return;
            }

            // Nobody owns the device. With no players at all, Leave backs out of the screen, like Cancel elsewhere.
            if (m_PlayerDatabase.PlayerCount == 0)
            {
                BackRequested?.Invoke();
                if (backWhenEmpty != null)
                    backWhenEmpty.TryTrigger();
            }
        }

        private void OnUserChange(InputUser user, InputUserChange change, InputDevice device)
        {
            if (!m_IsListening || m_PlayerDatabase == null ||
                (change != InputUserChange.DeviceLost && change != InputUserChange.DeviceRegained))
                return;

            foreach (IPlayer player in m_RegisteredPlayers)
            {
                if (player.InputUser.id != user.id)
                    continue;

                if (change == InputUserChange.DeviceLost)
                    m_DisconnectDeadlines.TryAdd(player, Time.unscaledTime + disconnectGraceSeconds);
                else if (user.lostDevices.Count == 0)
                    m_DisconnectDeadlines.Remove(player);
                return;
            }
        }

        internal void ProcessExpiredDisconnects(float currentTime)
        {
            if (!m_IsListening || m_PlayerDatabase == null || m_PlayerDatabase.IsLocked)
                return;

            m_ExpiredPlayers.Clear();
            foreach (var pending in m_DisconnectDeadlines)
            {
                if (currentTime >= pending.Value)
                    m_ExpiredPlayers.Add(pending.Key);
            }

            foreach (IPlayer player in m_ExpiredPlayers)
            {
                if (m_DisconnectDeadlines.Remove(player) && m_RegisteredPlayers.Contains(player) &&
                    player.InputUser.valid && player.InputUser.lostDevices.Count > 0)
                    RemovePlayer(player);
            }

            m_ExpiredPlayers.Clear();
        }

        private void RemovePlayer(IPlayer player)
        {
            int playerId = player.PlayerID;
            m_PlayerDatabase.RemovePlayer(player);

            #if EXT_DEBUG_ENABLE
            extDebug.Notifications.DN.Notify(this, $"Player {playerId} left.", DebugNotify.Brief);
            #endif

            player.InputUser.UnpairDevicesAndRemoveUser();
        }

        private static bool PlayerOwnsDevice(IPlayer player, InputDevice device)
        {
            if (!player.InputUser.valid)
                return false;

            foreach (InputDevice pairedDevice in player.InputUser.pairedDevices)
            {
                if (pairedDevice == device)
                    return true;
            }

            foreach (InputDevice lostDevice in player.InputUser.lostDevices)
            {
                if (lostDevice == device)
                    return true;
            }

            return false;
        }
    }
}
