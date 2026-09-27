using Unity.PlatformToolkit;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlatformToolKitRegister : MonoBehaviour
    {
        private static bool ShouldUsePT => PlatformToolkit.Capabilities != null && PlatformToolkit.Capabilities.InputOwnership;

        public void StartListening()
        {
            if (!ShouldUsePT)
                return;

            PlatformToolkit.Accounts.OnChange += OnAccountChange;
            PlatformToolkit.Accounts.InputOwnership.OnChange += InputOwnershipOnOnChange;
        }

        public void StopListening()
        {
            if (!ShouldUsePT)
                return;

            PlatformToolkit.Accounts.OnChange -= OnAccountChange;
            PlatformToolkit.Accounts.InputOwnership.OnChange -= InputOwnershipOnOnChange;
        }

        public void RegisterExistingAccounts()
        {
            if (!ShouldUsePT)
                return;

            PlatformToolkitPlayerSynchronizer.Synchronize();
        }

        private void InputOwnershipOnOnChange()
        {
            PlatformToolkitPlayerSynchronizer.Synchronize();
        }

        private void OnAccountChange(IAccount account, AccountState change)
        {
            PlatformToolkitPlayerSynchronizer.Synchronize();
        }
    }
}
