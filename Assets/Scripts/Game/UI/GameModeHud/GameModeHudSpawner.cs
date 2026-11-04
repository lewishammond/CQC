using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Match;
using Game.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.UI.GameModeHud
{
    /// <summary>
    /// Spawns the running mode's HUD prefabs and points their elements at the match. From then on the elements
    /// observe the match themselves.
    /// </summary>
    public static class GameModeHudSpawner
    {
        /// <summary>
        /// Spawns the mode's match HUDs once into <paramref name="scene"/>, and its player HUDs under each player's HUD
        /// root (inside its SafeArea when it has one). Call after <see cref="MatchRunner.Begin"/>. Instances die with
        /// their parent or scene.
        /// </summary>
        public static void Spawn(MatchRunner runner, IReadOnlyDictionary<IPlayer, Transform> playerHudRoots, Scene scene)
        {
            var description = runner.Description;
            if (description == null || runner.GameMode?.Scoreboard == null)
                return;

            MatchContext.TryGetInstance(out var events);

            foreach (var prefab in description.MatchHudPrefabs)
            {
                if (prefab != null)
                    SpawnMatchHud(prefab, runner, events, scene);
            }

            if (playerHudRoots == null)
                return;

            foreach (var (player, root) in playerHudRoots)
            {
                if (root == null)
                    continue;
                foreach (var prefab in description.PlayerHudPrefabs)
                {
                    if (prefab != null)
                        SpawnPlayerHud(prefab, runner, events, player, root);
                }
            }
        }

        /// <summary>
        /// Spawns one match-wide HUD prefab into <paramref name="scene"/>, for HUDs every mode shares (such as the
        /// results screen). Call after <see cref="MatchRunner.Begin"/>.
        /// </summary>
        public static void SpawnMatchHud(GameObject prefab, MatchRunner runner, Scene scene)
        {
            if (prefab == null || runner.Description == null || runner.GameMode?.Scoreboard == null)
                return;
            MatchContext.TryGetInstance(out var events);
            SpawnMatchHud(prefab, runner, events, scene);
        }

        /// <summary>
        /// Spawns one per-player HUD prefab under every player's HUD root, for HUDs every mode shares (such as the death
        /// screen). Call after <see cref="MatchRunner.Begin"/>.
        /// </summary>
        public static void SpawnPlayerHud(GameObject prefab, MatchRunner runner,
            IReadOnlyDictionary<IPlayer, Transform> playerHudRoots)
        {
            if (prefab == null || playerHudRoots == null || runner.Description == null || runner.GameMode?.Scoreboard == null)
                return;
            MatchContext.TryGetInstance(out var events);
            foreach (var (player, root) in playerHudRoots)
            {
                if (root != null)
                    SpawnPlayerHud(prefab, runner, events, player, root);
            }
        }

        private static void SpawnMatchHud(GameObject prefab, MatchRunner runner, MatchContext events, Scene scene)
        {
            var matchHud = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(matchHud, scene);
            Bind(matchHud, new GameModeHudContext(runner, events, null));
        }

        private static void SpawnPlayerHud(GameObject prefab, MatchRunner runner, MatchContext events, IPlayer player,
            Transform root)
        {
            // Parented inside the player's own canvas, so the split-screen manager's per-player-count scale
            // (CanvasScaler) and SafeArea padding apply to it, including live changes. Local values are kept as
            // authored: anchor the prefab root as you would a child of SafeArea.
            var safeArea = root.Find("SafeArea");
            var parent = safeArea != null ? safeArea : root;
            var playerHud = Object.Instantiate(prefab, parent, false);
            SetLayerRecursively(playerHud.transform, parent.gameObject.layer);
            Bind(playerHud, new GameModeHudContext(runner, events, player));
        }

        // Matches the player's canvas layer so the HUD is drawn by that player's camera like the rest of its HUD.
        private static void SetLayerRecursively(Transform transform, int layer)
        {
            transform.gameObject.layer = layer;
            for (int i = 0; i < transform.childCount; i++)
                SetLayerRecursively(transform.GetChild(i), layer);
        }

        private static void Bind(GameObject hud, GameModeHudContext context)
        {
            foreach (var element in hud.GetComponentsInChildren<GameModeHudElement>(true))
                element.Observe(context);
        }
    }
}
