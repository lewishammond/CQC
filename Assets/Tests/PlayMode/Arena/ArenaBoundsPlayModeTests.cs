using System.Collections;
using CQC.Game.Ship;
using CQC.Game.Ship.Playtest;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CQC.Game.Arena.PlayModeTests
{
    /// <summary>A real ship outside the arena self-destructs once the countdown runs out, and not before.</summary>
    public sealed class ArenaBoundsPlayModeTests
    {
        private const string HarnessScenePath = "Assets/Scenes/Devs/ShipMovementHarness.unity";
        private const float Countdown = 1f;
        private const float Timeout = 20f;

        [UnityTest]
        public IEnumerator ShipOutsideArena_SelfDestructsAfterCountdown()
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(HarnessScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("The movement harness only runs in the Editor.");
#endif
            float start = Time.time;
            while (ShipPlaytestDriver.Instance == null || ShipPlaytestDriver.Instance.Ship == null)
            {
                Assert.That(Time.time - start, Is.LessThan(Timeout), "harness never spawned a ship");
                yield return null;
            }
            ShipMovement ship = ShipPlaytestDriver.Instance.Ship;
            ShipHealth health = ship.GetComponentInParent<ShipHealth>();
            if (health == null)
                health = ship.GetComponentInChildren<ShipHealth>();
            Assume.That(health, Is.Not.Null, "harness ship has no ShipHealth");

            // An arena far away from the ship, so it starts outside.
            var arenaObject = new GameObject("Test Arena");
            arenaObject.SetActive(false);
            arenaObject.transform.position = (Vector2)ship.transform.position + new Vector2(1000f, 0f);
            var bounds = arenaObject.AddComponent<ArenaBounds>();
            bounds.Radius = 10f;
            bounds.SelfDestructSeconds = Countdown;
            arenaObject.AddComponent<ArenaBoundsEnforcer>();
            arenaObject.SetActive(true);

            yield return new WaitForFixedUpdate();
            float leftAt = Time.time;
            while (Time.time - leftAt < Countdown * 0.8f)
            {
                Assert.That(health.IsDead, Is.False, "ship died before its countdown ran out");
                yield return null;
            }

            while (!health.IsDead)
            {
                Assert.That(Time.time - leftAt, Is.LessThan(Countdown + 1f), "ship never self-destructed");
                yield return null;
            }

            Object.Destroy(arenaObject);
        }
    }
}
