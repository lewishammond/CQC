using System;
using Unity.PlatformToolkit;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlatformToolKitRegister : MonoBehaviour
    {
        private void OnEnable()
        {
            var allSignedInAccounts = PlatformToolkit.Accounts.SignedIn;

            foreach (var account in allSignedInAccounts)
            {
                                
            }
            
        }
    }
}