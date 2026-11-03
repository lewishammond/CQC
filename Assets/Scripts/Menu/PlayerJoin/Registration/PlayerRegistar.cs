using System;
using CQC.Game.DebugMenu;
using CQC.Game.Player.Names;
using Game.Player;
using UnityEngine;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlayerRegistar : MonoBehaviour
    {
        [SerializeField] private PlayerJoinMonitor monitor;
        [SerializeField] private DefaultNamesRegistry defaultNames;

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

                if (defaultNames != null && defaultNames.Count > 0)
                    player.PilotName = GetUniqueName(db);

                #if EXT_DEBUG_ENABLE
                extDebug.Notifications.DN.Notify(this,
                    $"Player {player.PlayerID} joined using {e.Device.displayName}.", DebugNotify.Brief);
                #endif
            }
            catch
            {
                inputUser.UnpairDevicesAndRemoveUser();
                throw;
            }
        }

        private string GetUniqueName(IPlayerDatabase db)
        {
            string name;
            int attempts = 0;
            const int maxAttempts = 100;

            do
            {
                name = defaultNames.GetRandomName();
                attempts++;
            } while (IsNameInUse(db, name) && attempts < maxAttempts);

            return name;
        }

        private bool IsNameInUse(IPlayerDatabase db, string name)
        {
            foreach (IPlayer player in db.Players)
            {
                if (player.PilotName == name)
                    return true;
            }

            return false;
        }
    }
}
