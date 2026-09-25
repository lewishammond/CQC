namespace Game.Player
{
    public static class PlayerCount
    {
        public const int MaxSupported = 8;

        public static int Max => UnityEngine.Resources.Load<PlayerCountSettings>(nameof(PlayerCountSettings))
            ?.GetMaxPlayers(UnityEngine.Application.platform) ?? MaxSupported;
    }
}
