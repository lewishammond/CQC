using System;
using System.Collections;
using CQC.Game.Ship;
using CQC.Game.Ship.Playtest;
using CQC.Game.AI.Utility.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Ship.PlayModeTests
{
    /// <summary>Test double: always pushes the move stick one way. Not a real translator.</summary>
    public sealed class ConstantStickTranslator : ShipIntentTranslator<NoState>
    {
        public Vector2 Move;

        protected override void Translate(in ShipPilotContext context, NoState state, ref ShipControls controls) =>
            controls.Move = Move;
    }

    /// <summary>An <see cref="AIShipPilot"/> on the real movement-harness ship takes over and hands back its controls.</summary>
    public sealed class AIShipPilotPlayModeTests
    {
        private const string k_HarnessScenePath = "Assets/Scenes/Devs/ShipMovementHarness.unity";
        private const float k_Timeout = 20f;

        [UnityTest]
        public IEnumerator Pilot_FliesShip_ThenHandsControlBackWhenDisabled()
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(k_HarnessScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("The movement harness only runs in the Editor.");
#endif
            yield return WaitUntil(() => ShipPlaytestDriver.Instance != null && ShipPlaytestDriver.Instance.Ship != null);
            yield return new WaitForFixedUpdate();

            ShipMovement ship = ShipPlaytestDriver.Instance.Ship;
            ShipController controller = ship.GetComponentInParent<ShipController>();
            if (controller == null)
                controller = ship.GetComponentInChildren<ShipController>();
            Assert.That(controller, Is.Not.Null, "harness ship has no ShipController");
            IShipControlSource playerSource = controller.ControlSource;

            var translator = ScriptableObject.CreateInstance<ConstantStickTranslator>();
            translator.Move = Vector2.right;
            ShipPilotProfile profile = ShipPilotProfile.Create(default, default, default, translator);

            ship.gameObject.AddComponent<UtilityAgent>();
            var pilot = ship.gameObject.AddComponent<AIShipPilot>();
            pilot.SetProfile(profile);

            Assert.That(controller.ControlSource, Is.SameAs(pilot));

            yield return WaitSeconds(1.5f);
            float speedRight = ship.Velocity.x;

            pilot.enabled = false;
            IShipControlSource afterDisable = controller.ControlSource;

            yield return CloseHarness();
            Object.Destroy(translator);
            Object.Destroy(profile);

            Assert.That(speedRight, Is.GreaterThan(1f), "the pilot's stick should fly the ship right");
            Assert.That(afterDisable, Is.SameAs(playerSource), "disabling the pilot should hand control back");
        }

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
