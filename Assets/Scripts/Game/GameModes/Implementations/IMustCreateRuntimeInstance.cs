namespace CQC.Game.GameModes.Game.GameModes.Implementations
{
    public interface IMustCreateRuntimeInstance
    {
        public T CreateRuntimeInstance<T>(T asset)
            where T : CQC.Game.GameModes.AbstractGameModeImplementation;
    }
}
