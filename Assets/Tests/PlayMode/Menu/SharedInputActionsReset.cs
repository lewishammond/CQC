#if UNITY_EDITOR
using UnityEditor;
using UnityEngine.InputSystem;

namespace CQC.Game.Menu.PlaylistMenu.Tests
{
    /// <summary>
    /// InputTestFixture swaps the Input System state, but the project's shared action asset keeps whatever it
    /// resolved earlier in the run against the real devices. Enabling it afterwards then indexes monitors of devices
    /// that no longer exist. Re-resolving against the test devices avoids that.
    /// </summary>
    internal static class SharedInputActionsReset
    {
        private const string AssetPath = "Assets/CQC.inputactions";

        public static void Run()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            if (asset == null)
                return;
            asset.Disable();
            // Changing the mask forces the asset to drop its resolved controls (setting null alone is a no-op).
            asset.bindingMask = InputBinding.MaskByGroup("__reset__");
            asset.bindingMask = null;
        }
    }
}
#endif
