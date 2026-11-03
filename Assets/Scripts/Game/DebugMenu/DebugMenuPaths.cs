namespace CQC.Game.DebugMenu
{
    /// <summary>
    /// Where extDebug menu items live. Every item is registered under one of the top-level menus below,
    /// so the menu reads as a tree of game areas. Paths end in "/" when a feature appends its own item name.
    /// Keep this free of extDebug references so any feature assembly can use it.
    /// </summary>
    public static class DebugMenuPaths
    {
        public const string Ships = "Ships";
        public const string Match = "Match";
        public const string World = "World";
        public const string View = "View";
        public const string Session = "Session";
        public const string Performance = "Performance";

        // Inside a ship's branch (see ShipBranch).
        public const string ShipDamage = "Damage/";
        public const string ShipLifecycle = "Lifecycle/";

        public const string CaptureTheFlag = Match + "/Capture The Flag/";
        public const string EndMatchNow = Match + "/End Match Now";

        public const string Breakables = World + "/Breakables/";

        public const string SplitScreen = View + "/Split Screen/";

        public const string StartLevel = Session + "/Start Level/";

        public const string ObjectPools = Performance + "/Object Pools";

        /// <summary>Branch for one live ship. Every ship-related item shares it, so they group together.</summary>
        public static string ShipBranch(string shipName, int instanceId) => $"{Ships}/{shipName} [{instanceId}]/";
    }
}
