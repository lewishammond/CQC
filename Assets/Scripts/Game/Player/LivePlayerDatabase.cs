using System;
using System.Collections.Generic;
using System.Linq;
using Unity.PlatformToolkit;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;
using PlayerCapacity = Game.Player.PlayerCount;

namespace Game.Player
{
    public interface IPlayerDatabase
    {
        int PlayerCount { get; }
        bool IsLocked { get; }
        IReadOnlyList<IPlayer> Players { get; }

        event Action PlayersChanged;
        event Action<IPlayer> PlayerAdded;
        event Action<IPlayer> PlayerRemoved;

        IPlayer RegisterPlayer(UnityEngine.InputSystem.Users.InputUser inputUser);
        public void AddPlayer(IPlayer player);
        public void RemovePlayer(IPlayer player);
        public bool DoesPlayerExist(IPlayer player);
        public bool IsInputDeviceAssigned(InputDevice device, out IPlayer player);
        public bool TryGetPlayer(int playerId, out IPlayer player);
        public void RemovePlayersWithDisconnectedControllers();
        public void ResetPlayers();
        public void Lock();
        public void Unlock();

        public static IPlayerDatabase Get()
        {
            return LivePlayerDatabase.GetOrCreate();
        }
    }

    [AutoStaticsCleanup]
    public partial class LivePlayerDatabase : MonoBehaviour, IPlayerDatabase
    {
        internal static LivePlayerDatabase Instance;

        private readonly Dictionary<int, IPlayer> m_Players = new();
        private readonly List<IPlayer> m_OrderedPlayers = new();
        private bool m_IsLocked;

        public int PlayerCount => m_Players.Count;
        public bool IsLocked => m_IsLocked;
        public IReadOnlyList<IPlayer> Players => m_OrderedPlayers;

        public event Action PlayersChanged;
        public event Action<IPlayer> PlayerAdded;
        public event Action<IPlayer> PlayerRemoved;

        public static LivePlayerDatabase GetOrCreate()
        {
            if (Instance != null)
                return Instance;

            var databaseObject = new GameObject(nameof(LivePlayerDatabase));
            return databaseObject.AddComponent<LivePlayerDatabase>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void AddPlayer(IPlayer player)
        {
            EnsureUnlocked();
            if (player == null)
                throw new ArgumentNullException(nameof(player));
            if (player.PlayerID < 1 || player.PlayerID > PlayerCapacity.Max)
                throw new ArgumentOutOfRangeException(nameof(player), player.PlayerID,
                    $"PlayerID must be between 1 and {PlayerCapacity.Max}.");

            if (!m_Players.TryAdd(player.PlayerID, player))
            {
                throw new InvalidOperationException("Trying to add the same Player more than once");
            }

            m_OrderedPlayers.Add(player);
            m_OrderedPlayers.Sort((left, right) => left.PlayerID.CompareTo(right.PlayerID));
            PlayerAdded?.Invoke(player);
            PlayersChanged?.Invoke();
        }

        public IPlayer RegisterPlayer(InputUser inputUser)
        {
            return RegisterPlayer(inputUser, null);
        }

        public IPlayer RegisterPlayer(InputUser inputUser, IAccount account)
        {
            EnsureUnlocked();
            if (!inputUser.valid)
                throw new ArgumentException("A valid InputUser is required.", nameof(inputUser));

            if (IsInputDeviceAssigned(inputUser.pairedDevices[0], out _))
                throw new InvalidOperationException("This device is already registered with another player");

            var player = new Player(GetNextPlayerId(), inputUser, account);
            AddPlayer(player);
            
            return player;
        }

        public void RemovePlayer(IPlayer player)
        {
            EnsureUnlocked();
            if (!m_Players.TryGetValue(player.PlayerID, out IPlayer registeredPlayer) || registeredPlayer != player)
            {
                throw new InvalidOperationException("Trying to remove a Player that is not registered");
            }

            if (!m_Players.Remove(player.PlayerID))
            {
                throw new InvalidOperationException("Trying to remove a Player that is not registered");
            }

            if (!m_OrderedPlayers.Remove(player))
            {
                throw new InvalidOperationException("Player database collections are out of sync");
            }

            PlayerRemoved?.Invoke(player);
            CompactPlayerIds();
            PlayersChanged?.Invoke();
        }

        public bool DoesPlayerExist(IPlayer player)
        {
            return player != null &&
                   m_Players.TryGetValue(player.PlayerID, out IPlayer registeredPlayer) &&
                   registeredPlayer == player;
        }

        public bool IsInputDeviceAssigned(InputDevice device, out IPlayer player)
        {
            foreach (var p in Players)
            {
                if (p.InputUser.pairedDevices.Contains(device))
                {
                    player = p;
                    return true;
                }
            }

            player = null;
            return false;
        }

        public bool TryGetPlayer(int playerId, out IPlayer player)
        {
            return m_Players.TryGetValue(playerId, out player);
        }

        public void RemovePlayersWithDisconnectedControllers()
        {
            EnsureUnlocked();

            List<IPlayer> disconnectedPlayers = new();
            foreach (IPlayer player in m_OrderedPlayers)
            {
                if (HasDisconnectedController(player))
                    disconnectedPlayers.Add(player);
            }

            foreach (IPlayer player in disconnectedPlayers)
            {
                RemovePlayer(player);
                player.InputUser.UnpairDevicesAndRemoveUser();
            }
        }

        public int GetNextPlayerId()
        {
            for (int i = 1; i <= PlayerCapacity.Max; i++)
            {
                if (!m_Players.ContainsKey(i))
                    return i;
            }

            throw new InvalidOperationException("All player slots are occupied");
        }

        public void Lock()
        {
            if (m_IsLocked)
                throw new InvalidOperationException("Player database is already locked");

            m_IsLocked = true;
        }

        public void Unlock()
        {
            if (!m_IsLocked)
                throw new InvalidOperationException("Player database is not locked");

            m_IsLocked = false;
        }

        public void ResetPlayers()
        {
            EnsureUnlocked();
            m_Players.Clear();
            m_OrderedPlayers.Clear();
            PlayersChanged?.Invoke();
        }

        private void EnsureUnlocked()
        {
            if (m_IsLocked)
                throw new InvalidOperationException("Player database is locked during gameplay");
        }

        private void CompactPlayerIds()
        {
            m_Players.Clear();
            for (int index = 0; index < m_OrderedPlayers.Count; index++)
            {
                IPlayer player = m_OrderedPlayers[index];
                if (player.PlayerID != index + 1)
                    player.SetPlayerID(index + 1);
                m_Players.Add(player.PlayerID, player);
            }
        }

        private static bool HasDisconnectedController(IPlayer player)
        {
            if (!player.InputUser.valid)
                return true;

            bool hasPairedController = false;
            foreach (UnityEngine.InputSystem.InputDevice device in player.InputUser.pairedDevices)
            {
                hasPairedController = true;
                if (!device.added || IsDisconnected(device))
                    return true;
            }

            return !hasPairedController;
        }

        private static bool IsDisconnected(UnityEngine.InputSystem.InputDevice device)
        {
            foreach (UnityEngine.InputSystem.InputDevice disconnectedDevice in
                     UnityEngine.InputSystem.InputSystem.disconnectedDevices)
            {
                if (disconnectedDevice == device)
                    return true;
            }

            return false;
        }
    }
}
