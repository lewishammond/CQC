using Eflatun.SceneReference;

namespace CQC.Game.Maps
{
    public interface IMapVariant
    {
        public SceneReference Scene { get; }
        public string DisplayName { get; }
    }
}
