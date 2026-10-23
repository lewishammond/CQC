using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.UI.MatchResults.Debug
{
    /// <summary>Loads the results debug scene on top of whatever is playing, e.g. a running match.</summary>
    public static class MatchResultsDebugMenu
    {
        private const string SceneName = "MatchResultsDebug";

        [MenuItem("CQC/Debug/Show Match Results (Additive)", priority = 900)]
        private static void Show()
        {
            var loaded = SceneManager.GetSceneByName(SceneName);
            if (loaded.IsValid() && loaded.isLoaded)
            {
                foreach (var debug in Object.FindObjectsByType<MatchResultsDebug>(FindObjectsInactive.Exclude))
                    debug.Replay();
                return;
            }

            string path = FindScenePath();
            if (path == null)
            {
                UnityEngine.Debug.LogError($"No {SceneName} scene in the project.");
                return;
            }
            EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
        }

        [MenuItem("CQC/Debug/Show Match Results (Additive)", true)]
        private static bool CanShow() => Application.isPlaying;

        [MenuItem("CQC/Debug/Hide Match Results", priority = 901)]
        private static void Hide()
        {
            var loaded = SceneManager.GetSceneByName(SceneName);
            if (loaded.IsValid() && loaded.isLoaded)
                SceneManager.UnloadSceneAsync(loaded);
        }

        [MenuItem("CQC/Debug/Hide Match Results", true)]
        private static bool CanHide()
        {
            var loaded = SceneManager.GetSceneByName(SceneName);
            return Application.isPlaying && loaded.IsValid() && loaded.isLoaded;
        }

        private static string FindScenePath()
        {
            foreach (string guid in AssetDatabase.FindAssets($"{SceneName} t:Scene"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == SceneName)
                    return path;
            }
            return null;
        }
    }
}
