using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Eflatun.SceneReference;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Toolbars;
using UnityEngine;

namespace CQC.Game.Loading.Editor
{
    /// <summary>
    /// Adds a main-toolbar split button that starts a level through LoadingScene.
    /// </summary>
    [InitializeOnLoad]
    internal static class StartLevelToolbar
    {
        private const string ToolbarPath = "CQC/Start Level";
        private const string LoadingScenePath = "Assets/Scenes/LoadingScene.unity";
        private const string LevelsFolder = "Assets/Scenes/Levels";

        private const string SelectedLevelKey = "CQC.StartLevel.SelectedLevel";
        private const string PendingLevelKey = "CQC.StartLevel.PendingLevel";
        private const string PreviousStartSceneKey = "CQC.StartLevel.PreviousStartScene";

        private static MainToolbarButton s_Button;
        private static MainToolbarDropdown s_Dropdown;

        static StartLevelToolbar()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MainToolbarElement(
            ToolbarPath,
            defaultDockPosition = MainToolbarDockPosition.Middle,
            defaultDockIndex = 1)]
        private static IEnumerable<MainToolbarElement> CreateToolbar()
        {
            s_Button = new MainToolbarButton(
                CreateButtonContent(),
                StartSelectedLevel)
            {
                enabled = CanStartLevel()
            };

            // Intentionally no text: this acts as the dropdown half
            // of the split button.
            s_Dropdown = new MainToolbarDropdown(
                new MainToolbarContent(
                    string.Empty,
                    "Choose and start a level"),
                ShowLevelMenu)
            {
                enabled = !EditorApplication.isPlayingOrWillChangePlaymode
            };

            yield return s_Button;
            yield return s_Dropdown;
        }

        private static MainToolbarContent CreateButtonContent()
        {
            var selectedPath = GetSelectedLevelPath();

            var label = string.IsNullOrEmpty(selectedPath)
                ? "Start Level"
                : $"Start: {Path.GetFileNameWithoutExtension(selectedPath)}";

            return new MainToolbarContent(
                label,
                "Start the selected level through LoadingScene");
        }

        private static string GetSelectedLevelPath()
        {
            var selectedPath = SessionState.GetString(
                SelectedLevelKey,
                string.Empty);

            if (!string.IsNullOrEmpty(selectedPath))
                return selectedPath;

            // Default to the first level so the button is immediately usable.
            var levelPaths = FindLevelPaths();

            if (levelPaths.Length == 0)
                return string.Empty;

            selectedPath = levelPaths[0];
            SessionState.SetString(SelectedLevelKey, selectedPath);

            return selectedPath;
        }

        private static bool CanStartLevel()
        {
            return
                !EditorApplication.isPlayingOrWillChangePlaymode &&
                !string.IsNullOrEmpty(GetSelectedLevelPath());
        }

        private static void StartSelectedLevel()
        {
            var selectedPath = GetSelectedLevelPath();

            if (string.IsNullOrEmpty(selectedPath))
                return;

            StartLevel(selectedPath);
        }

        private static void ShowLevelMenu(Rect buttonRect)
        {
            var menu = new GenericMenu();
            var levelPaths = FindLevelPaths();
            var selectedPath = GetSelectedLevelPath();

            if (levelPaths.Length == 0)
            {
                menu.AddDisabledItem(new GUIContent("No levels found"));
            }
            else
            {
                foreach (var levelPath in levelPaths)
                {
                    var capturedPath = levelPath;
                    var levelName = Path.GetFileNameWithoutExtension(levelPath);

                    menu.AddItem(
                        new GUIContent(levelName),
                        string.Equals(
                            levelPath,
                            selectedPath,
                            StringComparison.Ordinal),
                        () =>
                        {
                            SessionState.SetString(
                                SelectedLevelKey,
                                capturedPath);

                            UpdateToolbar();

                            // Selecting from the dropdown also starts it.
                            StartLevel(capturedPath);
                        });
                }
            }

            menu.DropDown(buttonRect);
        }

        private static string[] FindLevelPaths()
        {
            return AssetDatabase
                .FindAssets("t:Scene", new[] { LevelsFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => !string.IsNullOrEmpty(path))
                .OrderBy(
                    path => Path.GetFileNameWithoutExtension(path),
                    StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        private static void StartLevel(string levelPath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            var loadingScene =
                AssetDatabase.LoadAssetAtPath<SceneAsset>(LoadingScenePath);

            var levelScene =
                AssetDatabase.LoadAssetAtPath<SceneAsset>(levelPath);

            if (loadingScene == null || levelScene == null)
            {
                Debug.LogError(
                    $"Could not start '{levelPath}' through '{LoadingScenePath}'.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            SessionState.SetString(SelectedLevelKey, levelPath);
            SessionState.SetString(PendingLevelKey, levelPath);

            SessionState.SetString(
                PreviousStartSceneKey,
                AssetDatabase.GetAssetPath(
                    EditorSceneManager.playModeStartScene));

            EditorSceneManager.playModeStartScene = loadingScene;

            UpdateToolbar();

            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                if (StartPendingLevel())
                    RestorePreviousStartScene();
            }

            UpdateToolbar();
        }

        private static bool StartPendingLevel()
        {
            var levelPath = SessionState.GetString(
                PendingLevelKey,
                string.Empty);

            SessionState.EraseString(PendingLevelKey);

            if (string.IsNullOrEmpty(levelPath))
                return false;

            var levelScene =
                AssetDatabase.LoadAssetAtPath<SceneAsset>(levelPath);

            var coordinator =
                UnityEngine.Object.FindFirstObjectByType<GameStartupCoordinator>(
                    FindObjectsInactive.Include);

            if (levelScene == null || coordinator == null)
            {
                Debug.LogError(
                    $"Could not start level '{levelPath}' from {LoadingScenePath}.");

                EditorApplication.isPlaying = false;
                return true;
            }

            coordinator.LoadLevel(new SceneReference(levelScene));

            return true;
        }

        private static void RestorePreviousStartScene()
        {
            var previousPath = SessionState.GetString(
                PreviousStartSceneKey,
                string.Empty);

            SessionState.EraseString(PreviousStartSceneKey);

            EditorSceneManager.playModeStartScene =
                string.IsNullOrEmpty(previousPath)
                    ? null
                    : AssetDatabase.LoadAssetAtPath<SceneAsset>(previousPath);
        }

        private static void UpdateToolbar()
        {
            if (s_Button != null)
            {
                s_Button.content = CreateButtonContent();
                s_Button.enabled = CanStartLevel();
            }

            if (s_Dropdown != null)
            {
                s_Dropdown.enabled =
                    !EditorApplication.isPlayingOrWillChangePlaymode;
            }
        }
    }
}