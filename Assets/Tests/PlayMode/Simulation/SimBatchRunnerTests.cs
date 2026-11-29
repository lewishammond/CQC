using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CQC.Game.Simulation.PlayModeTests
{
    /// <summary>
    /// Headless entry for simulation batches. Explicit, so normal test runs skip it. Run with:
    /// <c>CQC_SIM_BATCH=Assets/Data/Simulation/Batches/X.asset unity test . --mode PlayMode --filter SimBatchRunnerTests</c>
    /// (add the pipeline's async-test flag when the Editor is open). Without the variable it reads the batch path from
    /// Temp/sim-batch.txt, which is how a run inside an already-open Editor gets its batch. Results land in SimResults/.
    /// </summary>
    public sealed class SimBatchRunnerTests
    {
        private const string BatchVariable = "CQC_SIM_BATCH";
        private const string BatchFile = "Temp/sim-batch.txt";

        [UnityTest, Explicit("Runs a whole simulation batch; start it on purpose.")]
        [Timeout(int.MaxValue)]
        public IEnumerator RunBatchFromEnvironment()
        {
            string path = Environment.GetEnvironmentVariable(BatchVariable);
            if (string.IsNullOrEmpty(path) && System.IO.File.Exists(BatchFile))
                path = System.IO.File.ReadAllText(BatchFile).Trim();
            if (string.IsNullOrEmpty(path))
                Assert.Ignore($"Set {BatchVariable} (or write {BatchFile}) to a SimBatch asset path.");
#if UNITY_EDITOR
            var batch = UnityEditor.AssetDatabase.LoadAssetAtPath<SimBatch>(path);
#else
            SimBatch batch = null;
#endif
            Assert.IsNotNull(batch, $"No SimBatch at '{path}'.");

            // The recorder already reports console errors as red flags. Under -nographics Unity also logs engine
            // asserts for renderers with no graphics device, which must not abort the whole batch.
            LogAssert.ignoreFailingMessages = true;
            var driver = SimDriver.Run(batch);
            while (!driver.IsDone)
                yield return null;

            Debug.Log($"[Sim] {driver.Status}");
            Assert.IsNull(driver.Error, driver.Error);
            Assert.AreEqual(driver.RunsTotal, driver.RunsDone);
        }
    }
}
