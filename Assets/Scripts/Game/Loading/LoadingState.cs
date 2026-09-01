namespace CQC.Game.Loading
{
    public enum LoadingState
    {
        PreparingGame = 0,
        LoadingGameScene = 10,
        PreparingLoadRequirements = 20,
        LoadingLevelScene = 30,
        ActivatingLevelScene= 40,
        PreparingGameMode= 50,
        Complete = 100
    }
}
