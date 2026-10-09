using System;
using System.Collections;
using CQC.Game.Ship.Playtest;
using CQC.Game.Ship.Tuning;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CQC.Game.Ship.PlayModeTests
{
    /// <summary>
    /// End-to-end checks in the movement harness: scripted scenarios on the real ship meet the profile's targets and
    /// match the prediction, and a virtual gamepad flies and dashes the ship through PlayerInput → ShipController.
    /// </summary>
    public sealed class ShipMovementHarnessTests : InputTestFixture
    {
        private const string k_HarnessScenePath = "Assets/Scenes/Devs/ShipMovementHarness.unity";
        private const float k_Timeout = 20f;

        private Gamepad m_Gamepad;

        // Not [UnitySetUp]: that can run before InputTestFixture.Setup, which would then remove the gamepad.
        private IEnumerator OpenHarness()
        {
            m_Gamepad = InputSystem.AddDevice<Gamepad>();
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(k_HarnessScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("The movement harness only runs in the Editor.");
#endif
            yield return WaitUntil(() => ShipPlaytestDriver.Instance != null && ShipPlaytestDriver.Instance.Ship != null);
            // Let PlayerInput pair the gamepad and the physics body settle.
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
        }

        // PlayerInput must shut down before InputTestFixture resets the Input System, or it throws on disable.
        // UnityTearDown runs too late for that, so each test closes the harness as its last step.
        private static IEnumerator CloseHarness()
        {
            Scene empty = SceneManager.CreateScene("Empty" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != empty && scene.isLoaded)
                    yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        [UnityTest]
        public IEnumerator Scenarios_MeetTargets_AndMatchPrediction(
            [Values(ShipScenarioKind.Accelerate, ShipScenarioKind.Stop, ShipScenarioKind.Turn180, ShipScenarioKind.Dash, ShipScenarioKind.Drift,
                ShipScenarioKind.Carve, ShipScenarioKind.TurnAtSpeed, ShipScenarioKind.DriftSteer, ShipScenarioKind.WallGraze)] ShipScenarioKind kind)
        {
            yield return OpenHarness();
            ShipPlaytestDriver driver = ShipPlaytestDriver.Instance;
            int before = driver.Reports.Count;

            driver.Enqueue(ShipFlightScenarios.Get(kind));
            yield return WaitUntil(() => driver.Reports.Count > before);

            ShipPlaytestReport report = driver.Reports[driver.Reports.Count - 1];
            yield return CloseHarness();

            Assert.That(report.real.Passed, Is.True, report.real.ToSummary());
            Assert.That(report.maxPositionError, Is.LessThan(0.1f), $"real flight drifted from the prediction: {report.real.ToSummary()}");
        }

        [UnityTest]
        public IEnumerator Gamepad_LeftStickFlies_LeftTriggerDashes()
        {
            yield return OpenHarness();
            ShipMovement ship = ShipPlaytestDriver.Instance.Ship;
            ShipMovementProfile profile = ship.MovementProfile;

            Set(m_Gamepad.leftStick, Vector2.right);
            yield return WaitSeconds(profile.accelTime + 0.6f);

            Assert.That(ship.Body.linearVelocity.x, Is.GreaterThan(0.9f * profile.topSpeed * profile.strafeEfficiency), "left stick should fly the ship right");

            Press(m_Gamepad.leftTrigger);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.That(ship.IsDashing || ship.Speed > profile.topSpeed * 1.2f, Is.True, "left trigger should dash");
            Assert.That(ship.Energy01, Is.LessThan(1f));

            Release(m_Gamepad.leftTrigger);
            Set(m_Gamepad.leftStick, Vector2.zero);
            yield return WaitSeconds(profile.dashDuration + profile.dashRecoverTime + profile.stopTime + 0.3f);

            float finalSpeed = ship.Speed;
            yield return CloseHarness();

            Assert.That(finalSpeed, Is.LessThan(0.1f), "releasing the stick should stop the ship");
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
                yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + k_Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail("Timed out waiting for the movement harness.");
                yield return null;
            }
        }
    }
}
