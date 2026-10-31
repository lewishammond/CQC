using System.Collections.Generic;
using CQC.Game.Loading.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Toolbars;
using UnityEngine.SceneManagement;

namespace CQC.Game.Levels.Editor
{
    /// <summary>Main-toolbar copy of the Level Editor's Play button. Only enabled while the open scene is a playable level.</summary>
    internal static class PlayLevelToolbar
    {
        private const string ToolbarPath = "CQC/Play This Level";

        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            EditorSceneManager.activeSceneChangedInEditMode += (_, _) => Refresh();
            EditorSceneManager.sceneOpened += (_, _) => Refresh();
            EditorSceneManager.sceneSaved += _ => Refresh();
            EditorApplication.playModeStateChanged += _ => Refresh();
            EditorApplication.projectChanged += Refresh;
            LevelPlayLauncher.PlayStateChanged += Refresh;
        }

        [MainToolbarElement(ToolbarPath, defaultDockPosition = MainToolbarDockPosition.Middle, defaultDockIndex = 3)]
        private static IEnumerable<MainToolbarElement> CreateToolbar()
        {
            bool canPlay = LevelPlayLauncher.CanPlay(SceneManager.GetActiveScene().path);
            var tooltip = canPlay
                ? $"Save and play this level with {LevelEditorState.instance.bots} bots."
                : "This scene isn't a playable level.";
            var icon = EditorGUIUtility.IconContent("d_PlayButton").image as UnityEngine.Texture2D;
            yield return new MainToolbarButton(new MainToolbarContent("Play this Level", icon, tooltip),
                () => LevelEditorApi.PlayLevel(1, LevelEditorState.instance.bots))
            {
                enabled = canPlay && !EditorApplication.isPlayingOrWillChangePlaymode
            };
        }

        private static void Refresh() => MainToolbar.Refresh(ToolbarPath);
    }
}
