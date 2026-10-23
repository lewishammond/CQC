using System;
using System.ComponentModel;
using UnityEngine;

namespace Game.Player
{
    [CreateAssetMenu(menuName = "CQC/Player/Player Count Settings", order = -958)]
    public sealed class PlayerCountSettings : ScriptableObject
    {
        public enum PlayerLimit
        {
            [InspectorName("1")]
            OnePlayer = 1,

            [InspectorName("2")]
            TwoPlayers = 2,

            [InspectorName("4")]
            FourPlayers = 4,

            [InspectorName("6")]
            SixPlayers = 6,

            [InspectorName("8")]
            EightPlayers = 8
        }

        [Serializable]
        private struct PlatformLimit
        {
            public RuntimePlatform platform;
            public PlayerLimit maxPlayers;
        }

        [SerializeField] private PlayerLimit defaultMaxPlayers = PlayerLimit.EightPlayers;
        [SerializeField] private PlatformLimit[] platformLimits = Array.Empty<PlatformLimit>();

        public int GetMaxPlayers(RuntimePlatform platform)
        {
            foreach (var limit in platformLimits)
            {
                if (limit.platform == platform)
                    return Resolve(limit.maxPlayers);
            }

            return Resolve(defaultMaxPlayers);
        }

        private static int Resolve(PlayerLimit limit)
        {
            return limit switch
            {
                PlayerLimit.OnePlayer or PlayerLimit.TwoPlayers or PlayerLimit.FourPlayers or
                    PlayerLimit.SixPlayers or PlayerLimit.EightPlayers => (int)limit,
                _ => PlayerCount.MaxSupported
            };
        }
    }
}
