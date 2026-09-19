using System;
using Unity.PlatformToolkit;
using UnityEngine.InputSystem;

namespace CQC.Utils.PlatformToolkit
{
    public static class IAccountExtensions
    {
        /// <summary>
        /// Gets the Unity Input System device currently owned by an account.
        /// </summary>
        /// <returns>The owned device, or <see langword="null"/> when the account has no paired device or input ownership is unsupported.</returns>
        public static InputDevice GetInputDevice(this IAccount account)
        {
            if (account == null)
                throw new ArgumentNullException(nameof(account));

            if (!Unity.PlatformToolkit.PlatformToolkit.Capabilities.InputOwnership)
                return null;

            IInputOwnershipSystem inputOwnership = Unity.PlatformToolkit.PlatformToolkit.Accounts.InputOwnership;
            foreach (InputDevice device in InputSystem.devices)
            {
                if (ReferenceEquals(inputOwnership.GetOwner(device), account))
                    return device;
            }

            return null;
        }
    }
}
