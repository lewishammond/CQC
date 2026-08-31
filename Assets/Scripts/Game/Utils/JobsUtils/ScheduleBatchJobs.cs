
using System;
using Unity.Jobs;

internal class ScheduleBatchJobs : UnityEngine.MonoBehaviour
{
    private void Update()
    {
        JobHandle.ScheduleBatchedJobs();
    }
}