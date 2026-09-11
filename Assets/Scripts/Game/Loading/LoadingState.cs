namespace CQC.Game.Loading
{
    public enum LoadingState
    {
        PreparingGame = 0,
        LoadingGameScene = 10,
        PreparingLoadRequirements = 20,
        LoadingUIScene = 30,
        LoadingLevelScene = 40,
        ActivatingLevelScene = 50,
        SpawningPlayerShips = 55,
        PreparingGameMode = 60,
        Complete = 100
    }
}
