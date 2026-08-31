using System;
using UnityEngine;

namespace CQC.Game.ExecutionOrder
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class SchedulesJobsAttribute : DefaultExecutionOrder
    {
        internal const int kExecutionOrder = -10000;
        public SchedulesJobsAttribute() : base(kExecutionOrder)
        {
        }
    }
    
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class BatchJobsAttribute : DefaultExecutionOrder
    {
        public BatchJobsAttribute() : base(SchedulesJobsAttribute.kExecutionOrder + 1)
        {
        }
    }
}