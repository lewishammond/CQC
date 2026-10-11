namespace CQC.Game.Utils.Singleton {
    /// <summary>Marker that selects a singleton's lifetime at compile time.</summary>
    public interface ISingletonLifetime {
        bool DontDestroyOnLoad { get; }
    }

    /// <summary>Instance survives scene loads (DontDestroyOnLoad).</summary>
    public readonly struct Persistent : ISingletonLifetime {
        public bool DontDestroyOnLoad => true;
    }

    /// <summary>Instance lives and dies with its scene.</summary>
    public readonly struct SceneScoped : ISingletonLifetime {
        public bool DontDestroyOnLoad => false;
    }
}
