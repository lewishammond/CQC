using System;
using System.Collections.Generic;
using CQC.Steam.Accounts;
using Unity.Steamworks.Interop;

namespace CQC.Steam.RemotePlayTogether
{
    /// <summary>
    /// Owns an up-to-date view of Steam Remote Play Together participants and provides the
    /// invitation and direct-input operations used by a local multiplayer game.
    ///
    /// The caller owns <see cref="SteamAPI"/> initialization and shutdown. Create this object only
    /// after <c>SteamAPI.InitEx</c> succeeds, and dispose it before shutting Steam down.
    /// </summary>
    public sealed class SteamRemotePlayTogether : IDisposable
    {
        readonly Dictionary<uint, RemotePlayTogetherSession> sessions = new Dictionary<uint, RemotePlayTogetherSession>();
        bool disposed;

        public SteamRemotePlayTogether()
        {
            SteamCallbacks.Subscribe<SteamRemotePlaySessionConnected_t>(OnSessionConnected);
            SteamCallbacks.Subscribe<SteamRemotePlaySessionDisconnected_t>(OnSessionDisconnected);
            Refresh();
        }

        /// <summary>Raised when a Remote Play Together participant joins.</summary>
        public event Action<RemotePlayTogetherSession> SessionConnected;

        /// <summary>Raised when a Remote Play Together participant leaves.</summary>
        public event Action<RemotePlayTogetherSession> SessionDisconnected;

        /// <summary>A live, read-only view of the known Remote Play Together sessions.</summary>
        public IReadOnlyCollection<RemotePlayTogetherSession> Sessions => sessions.Values;

        /// <summary>Shows Steam's standard Remote Play Together invitation overlay.</summary>
        public bool ShowInviteOverlay()
        {
            ThrowIfDisposed();
            return SteamRemotePlay.ShowRemotePlayTogetherUI();
        }

        /// <summary>Sends a Remote Play Together invitation to a Steam user.</summary>
        public bool Invite(SteamAccountId account)
        {
            ThrowIfDisposed();
            return SteamRemotePlay.BSendRemotePlayTogetherInvite(new CSteamID(account.Value));
        }

        /// <summary>Creates a shareable guest invitation through Steam.</summary>
        public bool CreateGuestInvite()
        {
            ThrowIfDisposed();
            return SteamRemotePlay.BSendRemotePlayTogetherInvite(CSteamID.k_steamIDNil);
        }

        /// <summary>
        /// Reconciles <see cref="Sessions"/> with Steam. This is useful after resuming from a
        /// platform overlay or when the wrapper is created after participants already joined.
        /// </summary>
        public void Refresh()
        {
            ThrowIfDisposed();
            var connectedIds = new HashSet<uint>();
            uint count = SteamRemotePlay.GetSessionCount();

            for (int index = 0; index < count; index++)
            {
                var steamSessionId = SteamRemotePlay.GetSessionID(index);
                uint id = (uint)steamSessionId;
                connectedIds.Add(id);
                AddOrUpdate(steamSessionId, notify: true);
            }

            var disconnected = new List<uint>();
            foreach (uint id in sessions.Keys)
            {
                if (!connectedIds.Contains(id))
                    disconnected.Add(id);
            }

            foreach (uint id in disconnected)
                Remove(id, notify: true);
        }

        /// <summary>
        /// Makes Remote Play Together mouse and keyboard input available through the underlying
        /// Steam API instead of merging it with local input.
        /// </summary>
        public bool EnableDirectInput()
        {
            ThrowIfDisposed();
            return SteamRemotePlay.BEnableRemotePlayTogetherDirectInput();
        }

        /// <summary>Restores Steam's default merged Remote Play Together input behaviour.</summary>
        public void DisableDirectInput()
        {
            ThrowIfDisposed();
            SteamRemotePlay.DisableRemotePlayTogetherDirectInput();
        }

        public void Dispose()
        {
            if (disposed)
                return;

            SteamCallbacks.Unsubscribe<SteamRemotePlaySessionConnected_t>(OnSessionConnected);
            SteamCallbacks.Unsubscribe<SteamRemotePlaySessionDisconnected_t>(OnSessionDisconnected);
            sessions.Clear();
            disposed = true;
        }

        void OnSessionConnected(SteamRemotePlaySessionConnected_t callback)
        {
            AddOrUpdate(callback.m_unSessionID, notify: true);
        }

        void OnSessionDisconnected(SteamRemotePlaySessionDisconnected_t callback)
        {
            Remove((uint)callback.m_unSessionID, notify: true);
        }

        void AddOrUpdate(RemotePlaySessionID_t steamSessionId, bool notify)
        {
            if (!SteamRemotePlay.BSessionRemotePlayTogether(steamSessionId))
                return;

            uint id = (uint)steamSessionId;
            var session = CreateSession(steamSessionId);
            bool isNew = !sessions.ContainsKey(id);
            sessions[id] = session;

            if (isNew && notify)
                SessionConnected?.Invoke(session);
        }

        RemotePlayTogetherSession CreateSession(RemotePlaySessionID_t steamSessionId)
        {
            int width = 0;
            int height = 0;
            SteamRemotePlay.BGetSessionClientResolution(steamSessionId, out width, out height);

            return new RemotePlayTogetherSession(
                (uint)steamSessionId,
                SteamRemotePlay.GetSessionSteamID(steamSessionId).ConvertToUint64(),
                SteamRemotePlay.GetSessionGuestID(steamSessionId),
                SteamRemotePlay.GetSessionClientName(steamSessionId),
                ToDeviceFormFactor(SteamRemotePlay.GetSessionClientFormFactor(steamSessionId)),
                width,
                height);
        }

        void Remove(uint id, bool notify)
        {
            if (!sessions.TryGetValue(id, out RemotePlayTogetherSession session))
                return;

            sessions.Remove(id);
            if (notify)
                SessionDisconnected?.Invoke(session);
        }

        static RemotePlayDeviceFormFactor ToDeviceFormFactor(ESteamDeviceFormFactor formFactor)
        {
            switch (formFactor)
            {
                case ESteamDeviceFormFactor.k_ESteamDeviceFormFactorPhone: return RemotePlayDeviceFormFactor.Phone;
                case ESteamDeviceFormFactor.k_ESteamDeviceFormFactorTablet: return RemotePlayDeviceFormFactor.Tablet;
                case ESteamDeviceFormFactor.k_ESteamDeviceFormFactorComputer: return RemotePlayDeviceFormFactor.Computer;
                case ESteamDeviceFormFactor.k_ESteamDeviceFormFactorTV: return RemotePlayDeviceFormFactor.Television;
                case ESteamDeviceFormFactor.k_ESteamDeviceFormFactorVRHeadset: return RemotePlayDeviceFormFactor.VrHeadset;
                default: return RemotePlayDeviceFormFactor.Unknown;
            }
        }

        void ThrowIfDisposed()
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(SteamRemotePlayTogether));
        }
    }
}
