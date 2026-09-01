using CQC.Game.GameModes;
using CQC.Game.Maps;

namespace CQC.Game.Loading
{
    public sealed class GameLoadingParams
    {
        public IGameModeDescription GameModeDescription;
        public IGameModeImplementation GameModeImplementationPrefab;
        public IMapVariant Map;

        public int PlayerCount;
    }
}
