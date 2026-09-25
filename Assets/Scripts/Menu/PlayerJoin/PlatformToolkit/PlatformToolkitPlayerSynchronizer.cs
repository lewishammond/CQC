using System;
using System.Collections.Generic;
using System.Linq;
using CQC.Utils.PlatformToolkit;
using Game.Player;
using Unity.PlatformToolkit;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Menu.PlayerJoin
{
    internal static class PlatformToolkitPlayerSynchronizer
    {
        internal static void Synchronize()
        {
            Synchronize(
                LivePlayerDatabase.GetOrCreate(),
                PlatformToolkit.Accounts.SignedIn,
                account => account.GetInputDevice());
        }

        internal static void Synchronize(LivePlayerDatabase playerDatabase, IReadOnlyList<IAccount> signedInAccounts,
            Func<IAccount, InputDevice> getInputDevice)
        {
            foreach (var player in playerDatabase.Players.ToArray())
            {
                if (player.Account != null &&
                    (!signedInAccounts.Contains(player.Account) ||
                     !IsPairedWith(player.InputUser, getInputDevice(player.Account))))
                {
                    playerDatabase.RemovePlayer(player);
                    player.InputUser.UnpairDevicesAndRemoveUser();
                }
            }

            foreach (var account in signedInAccounts)
            {
                if (playerDatabase.PlayerCount >= PlayerCount.Max)
                    break;

                if (getInputDevice(account) is { } device &&
                    !playerDatabase.Players.Any(player => player.Account == account))
                {
                    RegisterPlayer(playerDatabase, account, device);
                }
            }
        }

        private static void RegisterPlayer(LivePlayerDatabase playerDatabase, IAccount account, InputDevice device)
        {
            var inputUser = InputUser.CreateUserWithoutPairedDevices();
            try
            {
                InputUser.PerformPairingWithDevice(device, inputUser);
                playerDatabase.RegisterPlayer(inputUser, account);
            }
            catch
            {
                inputUser.UnpairDevicesAndRemoveUser();
                throw;
            }
        }

        private static bool IsPairedWith(InputUser inputUser, InputDevice device)
        {
            return device != null && inputUser.pairedDevices.Contains(device);
        }
    }
}
