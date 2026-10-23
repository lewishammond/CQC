using CQC.Game.UI.Palette;
using CQC.Game.AI.Utility.Editor.Nodes;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.AI.Utility.Editor.Authoring
{
    /// <summary>
    /// One colour and icon per node kind, used for the node's accent and header and for the wires and ports it outputs,
    /// so the flow Value → Utility → Brain reads at a glance.
    /// </summary>
    [DataTypeStyleMapper(typeof(UtilityAIGraph))]
    public sealed class UtilityAIGraphStyles : DataTypeStyleMapper
    {
        public static Color Value => Superficial35Palette.Cyan;
        public static Color Precondition => Superficial35Palette.Gold;
        public static Color Utility => Superficial35Palette.Green;
        public static Color Brain => Superficial35Palette.Magenta;
        public static Color Operation => Superficial35Palette.Mint;
        public static Color Targets => Superficial35Palette.Orange;
        /// <summary>Values and Preconditions that read the target being scored (TargetValue / TargetPrecondition).</summary>
        public static Color PerTarget => Superficial35Palette.Petal;
        public static Color Difficulty => Superficial35Palette.Blue;

        public const string IconFolder = "Assets/Scripts/Game/AI/Utility/Editor/Icons/";
        public const string ValueIcon = IconFolder + "Value.png";
        public const string PreconditionIcon = IconFolder + "Precondition.png";
        public const string UtilityIcon = IconFolder + "Utility.png";
        public const string BrainIcon = IconFolder + "Brain.png";
        public const string OperationIcon = IconFolder + "Operation.png";
        public const string TargetsIcon = IconFolder + "Targets.png";
        public const string PerTargetIcon = IconFolder + "PerTarget.png";
        public const string DifficultyIcon = IconFolder + "Difficulty.png";

        public UtilityAIGraphStyles()
        {
            Register(typeof(ValueLink), AssetDatabase.LoadAssetAtPath<Texture2D>(ValueIcon), Value);
            Register(typeof(RequireLink), AssetDatabase.LoadAssetAtPath<Texture2D>(PreconditionIcon), Precondition);
            Register(typeof(UtilityLink), AssetDatabase.LoadAssetAtPath<Texture2D>(UtilityIcon), Utility);
            Register(typeof(TargetLink), AssetDatabase.LoadAssetAtPath<Texture2D>(TargetsIcon), Targets);
            Texture2D perTargetIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(PerTargetIcon);
            Register(typeof(PerTargetValueLink), perTargetIcon, PerTarget);
            Register(typeof(PerTargetRequireLink), perTargetIcon, PerTarget);
        }
    }
}
