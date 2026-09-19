using System;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    public class PlayerRegisterCoordinator : MonoBehaviour
    {
        [SerializeField] private PlatformToolKitRegister platformToolkit;
        [SerializeField] private PlayerJoinMonitor joinMonitor;
        [SerializeField] private PlayerLeaveMonitor leaveMonitor;

        private void OnEnable()
        {
            //make platformtoolkit then join/leave
            throw new NotImplementedException();
        }
    }
}