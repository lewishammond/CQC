using System;
using System.Linq;
using Game.Player;
using Unity.PlatformToolkit;
using UnityEngine;
using CQC.Utils.PlatformToolkit;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Menu.PlayerJoin
{
    internal class PlatformToolKitRegister : MonoBehaviour
    {
        private static bool ShouldUsePT => PlatformToolkit.Capabilities.InputOwnership;
        public void StartListening()
        {
            if (!ShouldUsePT)
            {
                return;
            }
            
            PlatformToolkit.Accounts.OnChange += OnAccountChange;
        }
        
        public void StopListening()
        {
            if (!ShouldUsePT)
            {
                return;
            }
        }
        
        internal void RegisterExistingAccounts()
        {
            if (!ShouldUsePT)
            {
                return;
            }

            var allSignedInAccounts = PlatformToolkit.Accounts.SignedIn;

            foreach (var account in allSignedInAccounts)
            {
                RegisterAccount(account);
            }
        }

        private void RegisterAccount(IAccount account)
        {
            LivePlayerDatabase playerDatabase = LivePlayerDatabase.GetOrCreate();
            var inputDevice = account.GetInputDevice();

            var existingPlayer = playerDatabase.Players
                .FirstOrDefault(player => player.Account == account);

            if (existingPlayer != null)
            {
                if (existingPlayer.InputUser.pairedDevices.Count == 0 ||
                    existingPlayer.InputUser.pairedDevices[0] != inputDevice)
                {
                    Debug.LogError("Already registered an account with a different device!");
                }

                return;
            }

            var inputUser = InputUser.CreateUserWithoutPairedDevices();

            try
            {
                InputUser.PerformPairingWithDevice(inputDevice, inputUser);

                var player = playerDatabase.RegisterPlayer(inputUser, account);

#if EXT_DEBUG_ENABLE
                extDebug.Notifications.DN.Notify(
                    this,
                    $"Player {player.PlayerID} joined using PLATFORM TOOLKIT",
                    1f);
#endif
            }
            catch
            {
                inputUser.UnpairDevicesAndRemoveUser();
                throw;
            }
        }

        private void RemoveAccount(IAccount account)
        {
            var playerDB = LivePlayerDatabase.GetOrCreate();
            foreach (var p in playerDB.Players)
            {
                if (p.Account != account)
                {
                    continue;
                }
                
                playerDB.RemovePlayer(p);
                return;
            }
        }
        
        private void OnAccountChange(IAccount account, AccountState change)
        {
            switch (change)
            {
                case AccountState.SignedIn:
                    RegisterAccount(account);
                    break;
                case AccountState.SignedOut:
                    RemoveAccount(account);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(change), change, null);
            }
        }
    }
}