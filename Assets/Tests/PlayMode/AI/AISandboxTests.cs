using System;
using System.Collections;
using System.Linq;
using CQC.Game.AI.Samples;
using CQC.Game.Ship;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CQC.Game.AI.PlayModeTests
{
    /// <summary>End-to-end checks in the AI Sandbox sample: real ships, real physics, real brains.</summary>
    public sealed class AISandboxTests
    {
        private const string k_SandboxScenePath = "Assets/Scripts/Game/AI/Samples/Content/AI Sandbox.unity";
        private const float k_Timeout = 20f;

        private SampleArenaBootstrap m_Sandbox;

        [UnitySetUp]
        public IEnumerator OpenSandbox()
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(k_SandboxScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("The AI Sandbox only runs in the Editor.");
#endif
            float deadline = Time.realtimeSinceStartup + k_Timeout;
            while ((m_Sandbox = UnityEngine.Object.FindFirstObjectByType<SampleArenaBootstrap>()) == null || m_Sandbox.Ships.Count == 0) {
                Assert.Less(Time.realtimeSinceStartup, deadline, "The sandbox never spawned its ships.");
                yield return null;
            }
            yield return new WaitForFixedUpdate();
        }

        [UnityTearDown]
        public IEnumerator CloseSandbox()
        {
            Scene empty = SceneManager.CreateScene("Empty" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--) {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != empty && scene.isLoaded)
                    yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        [UnityTest]
        public IEnumerator Bots_HaveNoPlayerInput_AndFlyOnTheirOwn()
        {
            var bots = m_Sandbox.Ships.Where(s => s.GetComponentInChildren<BotAgent>(true) != null).ToArray();
            Assert.IsNotEmpty(bots, "the sandbox should spawn bots");
            var start = bots.Select(b => b.transform.position).ToArray();
            foreach (var ship in bots) {
                Assert.IsNull(ship.GetComponentInChildren<ShipInput>(true), $"{ship.name} still listens to gamepads");
                Assert.IsNull(ship.GetComponentInChildren<PlayerShipControlSource>(true), $"{ship.name} still has player controls");
            }

            yield return new WaitForSeconds(3f);

            float moved = bots.Select((b, i) => Vector3.Distance(b.transform.position, start[i])).Max();
            Assert.Greater(moved, 2f, "no bot flew anywhere in 3 seconds");
        }

        [UnityTest]
        public IEnumerator BotThinking_AllocatesNothing()
        {
            // Let every bot see, decide and warm its caches first.
            yield return new WaitForSeconds(2f);
            var director = BotDirector.Instance;
            director.Paused = true;
            yield return new WaitForFixedUpdate();

            var world = BotWorld.Current;
            float time = Time.fixedTime, step = Time.fixedDeltaTime;
            world.Step(time += step, step);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 300; i++)
                world.Step(time += step, step);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            director.Paused = false;
            Assert.AreEqual(0, allocated, "bytes allocated over 300 bot steps");
        }
    }
}
