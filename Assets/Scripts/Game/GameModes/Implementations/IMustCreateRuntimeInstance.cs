namespace CQC.Game.GameModes.Game.GameModes.Implementations
{
    public interface IMustCreateRuntimeInstance
    {
        public T CreateRuntimeInstance<T>(T asset);
    }
}
