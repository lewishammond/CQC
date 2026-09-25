using System;
using Game.Player;
using UnityEngine;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlayerRegistar : MonoBehaviour
    {
        [SerializeField] private PlayerJoinMonitor monitor;

        private void OnEnable()
        {
            IPlayerDatabase.Get().RemovePlayersWithDisconnectedControllers();
            monitor.OnNewRegisterAttempt += OnNewRegister;
        }

        private void OnDisable()
        {
            monitor.OnNewRegisterAttempt -= OnNewRegister;
        }

        private void OnNewRegister(object sender, PlayerJoinEventParams e)
        {
            #if DEBUG
            if ((PlayerJoinMonitor)sender != monitor)
            {
                Debug.LogWarning("Got an event not for me!");
                return;
            }
            #endif

            IPlayerDatabase db = IPlayerDatabase.Get();
            if (db.IsLocked || db.PlayerCount >= PlayerCount.Max)
                return;

            var inputUser = InputUser.CreateUserWithoutPairedDevices();
            try
            {
                InputUser.PerformPairingWithDevice(e.Device, inputUser);
                IPlayer player = db.RegisterPlayer(inputUser);

                #if EXT_DEBUG_ENABLE
                extDebug.Notifications.DN.Notify(this,
                    $"Player {player.PlayerID} joined using {e.Device.displayName}.", 1f);
                #endif
            }
            catch
            {
                inputUser.UnpairDevicesAndRemoveUser();
                throw;
            }
        }
    }
}
