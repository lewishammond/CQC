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

    /// <summary>Test double: decides the Move channel with a fixed behaviour and target, like the preview's director.</summary>
    public sealed class ForcedMoveDecision : MonoBehaviour, IShipDecisionSource
    {
        public ShipBehaviour Behaviour;
        public Object Target;

        public bool TryGetDecision(ShipChannel channel, out BrainDecision decision)
        {
            decision = channel == ShipChannel.Move
                ? new BrainDecision(0, -1, Behaviour, Target, "forced", 1f, -1, 0f, Time.time, Time.frameCount, false)
                : BrainDecision.None;
            return channel == ShipChannel.Move;
        }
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
            ShipPilotProfile profile = ShipPilotProfile.Create(default, default, default, new ShipIntentTranslator[] { translator });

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

        [UnityTest]
        public IEnumerator DecisionSource_ForcesChase_AndArriveTranslatorClosesTheGap()
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(k_HarnessScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("The movement harness only runs in the Editor.");
#endif
            yield return WaitUntil(() => ShipPlaytestDriver.Instance != null && ShipPlaytestDriver.Instance.Ship != null);
            yield return new WaitForFixedUpdate();

            ShipMovement ship = ShipPlaytestDriver.Instance.Ship;

            // A still marker up and right of the ship, in the harness's clear scenario lanes.
            var marker = new GameObject("Chase Marker", typeof(TransformTrackable));
            marker.transform.position = ship.Position + new Vector2(15f, 15f);

            var chase = ScriptableObject.CreateInstance<Implementations.ChaseTarget>();
            var translator = ScriptableObject.CreateInstance<Implementations.ArriveTranslator>();
            ShipPilotProfile profile = ShipPilotProfile.Create(default, default, default, new ShipIntentTranslator[] { translator });

            ship.gameObject.AddComponent<UtilityAgent>();
            var forced = ship.gameObject.AddComponent<ForcedMoveDecision>();
            forced.Behaviour = chase;
            forced.Target = marker.GetComponent<TransformTrackable>();
            var pilot = ship.gameObject.AddComponent<AIShipPilot>();
            pilot.SetProfile(profile);

            float startDistance = Vector2.Distance(ship.Position, marker.transform.position);
            yield return WaitSeconds(4f);
            float endDistance = Vector2.Distance(ship.Position, marker.transform.position);
            ShipBehaviour active = pilot.Pilot.GetActiveBehaviour(ShipChannel.Move);

            yield return CloseHarness();
            Object.Destroy(chase);
            Object.Destroy(translator);
            Object.Destroy(profile);

            Assert.That(active, Is.SameAs(chase), "the decision source should pick the behaviour, not the brain");
            Assert.That(endDistance, Is.LessThan(startDistance - 5f), "Chase should close in on the marker");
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
