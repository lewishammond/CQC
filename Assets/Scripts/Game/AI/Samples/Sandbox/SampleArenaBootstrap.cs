using System;
using System.Collections.Generic;
using CQC.Game.AI.Bots;
using CQC.Game.Loading;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Samples
{
    /// <summary>
    /// Runs the AI Sandbox: spawns the listed bots and target dummies in a ring and lets them fight, with no menus or
    /// match. Press Play, open CQC ▸ AI ▸ AI Debugger and click a ship to see what it's thinking. Change a bot's brain or
    /// difficulty here to try your own.
    /// </summary>
    public sealed class SampleArenaBootstrap : MonoBehaviour
    {
        [Serializable]
        public struct SandboxBot
        {
            [Tooltip("Callsign shown in the AI Debugger.")]
            public string Name;
            [Tooltip("Brain, skill and variable changes this bot uses.")]
            public BotDifficultyProfile Profile;
            [Tooltip("Give this bot's ship the sample Boost mechanic (button 'Sample Boost').")]
            public bool GiveBoost;
        }

        [Tooltip("The ship every bot and dummy flies.")]
        [SerializeField] private GameObject shipPrefab;
        [SerializeField] private List<SandboxBot> bots = new();
        [Tooltip("Ships that fly a figure-eight and never shoot back: easy targets.")]
        [SerializeField, Range(0, 8)] private int targetDummies = 1;
        [Tooltip("Radius of the ring everyone starts on.")]
        [SerializeField, Min(1f)] private float spawnRadius = 18f;

        private readonly List<GameObject> spawned = new();

        public IReadOnlyList<GameObject> Ships => spawned;

        // Outside a real match nobody runs the scene's loaders (weapon pools etc.), so the sandbox does.
        private async void Start()
        {
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>()) {
                if (behaviour is IMustLoadBeforePlay loader && !loader.IsLoaded)
                    await loader.LoadBeforePlayAsync();
            }
            if (this == null || shipPrefab == null)
                return;

            int total = bots.Count + targetDummies;
            for (int i = 0; i < bots.Count; i++)
                SpawnBot(bots[i], i, total);
            for (int i = 0; i < targetDummies; i++)
                SpawnDummy(bots.Count + i, total);
        }

        private void OnDestroy()
        {
            foreach (var ship in spawned) {
                if (ship != null)
                    Destroy(ship);
            }
        }

        private void SpawnBot(in SandboxBot settings, int index, int total)
        {
            var ship = Prepare(index, total, out var holder);
            var participant = BotDatabase.Instance.GetOrCreate(
                new Bot(string.IsNullOrWhiteSpace(settings.Name) ? $"Bot {index + 1}" : settings.Name, BotDifficulty.Normal), false);
            BotShipInstaller.InstallBot(ship, participant, settings.Profile);
            if (settings.GiveBoost) {
                var controls = ship.GetComponentInChildren<ShipControls>(true);
                (controls != null ? controls.gameObject : ship).AddComponent<SampleBoostMechanic>();
            }
            Launch(ship, holder);
        }

        private void SpawnDummy(int index, int total)
        {
            var ship = Prepare(index, total, out var holder);
            BotShipInstaller.RemoveHumanControls(ship);
            BotShipInstaller.RegisterShip(ship, $"Target Dummy {index - bots.Count + 1}", 0);
            var controls = ship.GetComponentInChildren<ShipControls>(true);
            if (controls != null)
                controls.SetSource(controls.gameObject.AddComponent<SampleScriptedControlSource>());
            ship.name = $"{ship.name} [Dummy]";
            Launch(ship, holder);
        }

        // Spawned under an inactive holder so nothing on the ship wakes up until it has been set up.
        private GameObject Prepare(int index, int total, out GameObject holder)
        {
            float angle = index * Mathf.PI * 2f / Mathf.Max(1, total);
            var position = (Vector2)transform.position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * spawnRadius;
            var facing = Quaternion.LookRotation(Vector3.forward, (Vector2)transform.position - position);
            holder = new GameObject("Spawning");
            holder.SetActive(false);
            var ship = Instantiate(shipPrefab, position, facing, holder.transform);
            spawned.Add(ship);
            return ship;
        }

        private static void Launch(GameObject ship, GameObject holder)
        {
            ship.transform.SetParent(null, true);
            Destroy(holder);
            ship.GetComponentInChildren<ShipMechanics>(true)?.Refresh();
            var activation = ship.GetComponentInChildren<ShipActivation>(true);
            if (activation != null)
                activation.ActivateControls(true);
        }
    }
}
