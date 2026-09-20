using System;
using UnityEngine;

namespace CQC.Utils.PlatformToolkit
{
    public class PlatformToolkitRegister
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void TryRegisterPlatformTool()
        {
            try
            {
                Unity.PlatformToolkit.PlatformToolkit.Initialize();
            }
            catch (InvalidOperationException e)
            {
                Debug.LogError(e);
            }

        }
    }
}