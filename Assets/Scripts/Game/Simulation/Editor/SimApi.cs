using System;
using System.IO;
using CQC.Game.GameModes;
using CQC.Game.Loading;
using CQC.Game.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ShipAsset = CQC.Game.ShipDefinition.ShipDefinition;

namespace CQC.Game.Simulation.Editor
{
    /// <summary>
    /// Runs simulation batches in the open Editor's Play Mode. Entry point for people (the Sim Batch inspector) and for
    /// Claude through <c>unity command eval</c>:
    /// <code>CQC.Game.Simulation.Editor.SimApi.RunBatch("Assets/Data/Simulation/Batches/X.asset")</code>
    /// <code>CQC.Game.Simulation.Editor.SimApi.RunQuick("TestLevel", "Deathmatch", 4, 3)</code>
    /// <code>CQC.Game.Simulation.Editor.SimApi.Status()</code>
    /// The batch survives entering Play Mode through SessionState; Play Mode stops by itself when the batch is done.
    /// Dev-only (CQC_SIM_HARNESS).
    /// </summary>
    [InitializeOnLoad]
    public static class SimApi
    {
        private const string LoadingScenePath = "Assets/Scenes/LoadingScene.unity";
        private const string PendingBatchKey = "CQC.Sim.PendingBatch";
        private const string PreviousStartSceneKey = "CQC.Sim.PreviousStartScene";
        private const string RunningKey = "CQC.Sim.Running";
        private const string LastResultKey = "CQC.Sim.LastResult";
        private const string LastFolderKey = "CQC.Sim.LastFolder";
        private const string QuickPrefix = "quick:";

        static SimApi()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        /// <summary>Starts the batch asset at <paramref name="assetPath"/>. Returns a one-line status.</summary>
        public static string RunBatch(string assetPath)
        {
            var batch = AssetDatabase.LoadAssetAtPath<SimBatch>(assetPath);
            if (batch == null)
                return $"No SimBatch at '{assetPath}'.";
            string problem = batch.Validate();
            return problem != null ? $"{batch.name}: {problem}" : Start(assetPath);
        }

        /// <summary>
        /// Starts a throwaway batch: <paramref name="runs"/> matches of <paramref name="mode"/> on <paramref name="map"/>
        /// (asset names, e.g. "TestLevel" and "Deathmatch") with <paramref name="pilots"/> Normal bots flying every ship
        /// in Assets/Data/Ships in turn.
        /// </summary>
        public static string RunQuick(string map, string mode, int pilots = 4, int runs = 3, float speed = 4f,
            float matchSeconds = 0f)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string spec = string.Join("|", map, mode, pilots.ToString(inv), runs.ToString(inv), speed.ToString(inv),
                matchSeconds.ToString(inv));
            // Built once now to report problems straight away; rebuilt from the spec once Play Mode has started.
            var batch = CreateQuickBatch(spec, out string problem);
            if (batch == null)
                return problem;
            UnityEngine.Object.DestroyImmediate(batch);
            return Start(QuickPrefix + spec);
        }

        /// <summary>Progress of the running batch, or the result of the last one.</summary>
        public static string Status()
        {
            var driver = SimDriver.Current;
            if (EditorApplication.isPlaying && driver != null && !driver.IsDone)
                return $"Running {driver.Batch.name}: {driver.RunsDone}/{driver.RunsTotal} runs done. {driver.Status}";
            if (SessionState.GetBool(RunningKey, false))
                return "Starting Play Mode for a batch…";
            return SessionState.GetString(LastResultKey, "No simulation has run in this Editor session.");
        }

        /// <summary>Folder of the last finished batch (contains report.html, flags.md, summary.json), or empty.</summary>
        public static string LastOutputFolder() => SessionState.GetString(LastFolderKey, string.Empty);

        /// <summary>Stops the running batch (Play Mode exits; finished runs are kept on disk but no report is written).</summary>
        public static string Stop()
        {
            if (!EditorApplication.isPlaying)
                return "Not running.";
            EditorApplication.isPlaying = false;
            return "Stopping.";
        }

        private static string Start(string pending)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return "Play Mode is already running; stop it first.";
            var loadingScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(LoadingScenePath);
            if (loadingScene == null)
                return $"Missing {LoadingScenePath}.";
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return "Cancelled: unsaved scenes.";

            SessionState.SetString(PendingBatchKey, pending);
            SessionState.SetString(PreviousStartSceneKey, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(RunningKey, true);
            EditorSceneManager.playModeStartScene = loadingScene;
            EditorApplication.isPlaying = true;
            return $"Starting {pending}. Poll SimApi.Status().";
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                string pending = SessionState.GetString(PendingBatchKey, string.Empty);
                SessionState.EraseString(PendingBatchKey);
                RestoreStartScene();
                if (string.IsNullOrEmpty(pending))
                    return;

                try
                {
                    SimBatch batch = pending.StartsWith(QuickPrefix, StringComparison.Ordinal)
                        ? CreateQuickBatch(pending.Substring(QuickPrefix.Length), out string problem)
                        : AssetDatabase.LoadAssetAtPath<SimBatch>(pending);
                    if (batch == null)
                        throw new InvalidOperationException($"Couldn't load batch '{pending}'.");
                    SimDriver.Run(batch);
                    EditorApplication.update -= WatchDriver;
                    EditorApplication.update += WatchDriver;
                }
                catch (Exception e)
                {
                    Finish("Failed to start: " + e.Message, string.Empty);
                    EditorApplication.isPlaying = false;
                }
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.update -= WatchDriver;
                RestoreStartScene();
                if (SessionState.GetBool(RunningKey, false))
                {
                    var driver = SimDriver.Current;
                    Finish(driver != null && driver.IsDone ? Result(driver) : "Stopped before the batch finished.",
                        driver != null ? driver.OutputFolder : string.Empty);
                }
            }
        }

        private static void WatchDriver()
        {
            var driver = SimDriver.Current;
            if (driver == null || !driver.IsDone)
                return;
            EditorApplication.update -= WatchDriver;
            Finish(Result(driver), driver.OutputFolder);
            EditorApplication.isPlaying = false;
        }

        private static string Result(SimDriver driver)
        {
            if (driver.Error != null)
                return $"{driver.Batch.name} failed: {driver.Error}";
            int flags = 0;
            foreach (var m in driver.Metrics)
                flags += m.Flags.Count;
            return $"{driver.Batch.name} done: {driver.RunsDone} runs, {flags} red flag(s). Report: {Path.Combine(driver.OutputFolder, "report.html")} · Flags: {Path.Combine(driver.OutputFolder, "flags.md")}";
        }

        private static void Finish(string result, string folder)
        {
            SessionState.SetBool(RunningKey, false);
            SessionState.SetString(LastResultKey, result);
            if (!string.IsNullOrEmpty(folder))
                SessionState.SetString(LastFolderKey, folder);
            Debug.Log("[Sim] " + result);
        }

        private static void RestoreStartScene()
        {
            if (!SessionState.GetBool(RunningKey, false))
                return;
            string previous = SessionState.GetString(PreviousStartSceneKey, string.Empty);
            SessionState.EraseString(PreviousStartSceneKey);
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previous)
                ? null
                : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
        }

        /// <summary>Builds an unsaved batch from "map|mode|pilots|runs|speed|matchSeconds".</summary>
        private static SimBatch CreateQuickBatch(string spec, out string problem)
        {
            problem = null;
            var parts = spec.Split('|');
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var map = FindAsset<MapVariant>(parts[0]);
            var mode = FindAsset<GameModeDescription>(parts[1]);
            if (map == null || mode == null)
            {
                problem = map == null ? $"No MapVariant named '{parts[0]}'." : $"No GameModeDescription named '{parts[1]}'.";
                return null;
            }

            var ships = new System.Collections.Generic.List<ShipAsset>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(ShipAsset).Name, new[] { "Assets/Data/Ships" }))
            {
                var ship = AssetDatabase.LoadAssetAtPath<ShipAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (ship != null)
                    ships.Add(ship);
            }

            var batch = ScriptableObject.CreateInstance<SimBatch>();
            batch.hideFlags = HideFlags.DontSave;
            batch.name = $"Quick_{map.name}_{mode.name}";
            batch.Map = map;
            batch.Mode = mode;
            batch.Pilots = int.Parse(parts[2], inv);
            batch.RunsPerVariant = int.Parse(parts[3], inv);
            batch.Speed = float.Parse(parts[4], inv);
            batch.MatchSeconds = float.Parse(parts[5], inv);
            batch.Difficulties = new[] { BotDifficulty.Normal };
            batch.ShipPool = ships.ToArray();
            batch.ShipSelection = ships.Count > 1 ? SimShipSelection.RoundRobin : SimShipSelection.Fixed;
            batch.Thresholds = FindAsset<SimThresholds>(null);
            problem = batch.Validate();
            if (problem == null)
                return batch;
            UnityEngine.Object.DestroyImmediate(batch);
            return null;
        }

        private static T FindAsset<T>(string name) where T : UnityEngine.Object
        {
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null && (name == null || asset.name == name))
                    return asset;
            }
            return null;
        }
    }
}
