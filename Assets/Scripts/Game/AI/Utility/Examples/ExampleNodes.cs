using System;
using System.Collections.Generic;
using UnityEngine;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Utility.Examples
{
    // Placeholder nodes that only exist to show the graph layout (LayoutExample.utilityai). Values return numbers typed
    // into the graph and read nothing from the game. Compiled only with UTILITY_GRAPH_EXAMPLES.

    [Serializable, UtilityValueProvider("Examples/Health", "Placeholder: health 0..1.")]
    public sealed class ExampleHealth : IUtilityValueProvider
    {
        [SerializeField, Range(0f, 1f)] private float health = 0.8f;

        public float GetValue(IUtilityBrain brain) => health;
    }

    [Serializable, UtilityValueProvider("Examples/Enemy Distance", "Placeholder: metres to the nearest enemy, whichever target is being scored.",
         Unit = "m", Max = 60f)]
    public sealed class ExampleEnemyDistance : IUtilityValueProvider
    {
        [SerializeField] private float metres = 25f;

        public float GetValue(IUtilityBrain brain) => metres;
    }

    [Serializable, UtilityValueProvider("Examples/Speed", "Placeholder: speed in m/s.", Unit = "m/s", Max = 40f)]
    public sealed class ExampleSpeed : IUtilityValueProvider
    {
        [SerializeField] private float metresPerSecond = 10f;

        public float GetValue(IUtilityBrain brain) => metresPerSecond;
    }

    [Serializable, UtilityValueProvider("Examples/Aggression", "Placeholder: 0..1 personality slider, used as is.",
         UseCurve = false)]
    public sealed class ExampleAggression : IUtilityValueProvider
    {
        [SerializeField, Range(0f, 1f)] private float aggression = 0.7f;

        public float GetValue(IUtilityBrain brain) => aggression;
    }

    [Serializable, UtilityPrecondition("Examples/Has Target", "Placeholder: passes while Has Target is ticked.")]
    public sealed class ExampleHasTarget : IPrecondition
    {
        [SerializeField] private bool hasTarget = true;

        public bool IsMet(IUtilityBrain brain) => hasTarget;
    }

    [Serializable, UtilityTargetSource("Examples/Enemies", "Placeholder: Count enemies, Nearest metres away, then Spacing apart.")]
    public sealed class ExampleEnemies : IUtilityTargetSource
    {
        [SerializeField, Min(0)] private int count = 3;
        [SerializeField] private float nearest = 10f;
        [SerializeField] private float spacing = 15f;

        [NonSerialized] private List<ExampleTarget> m_Targets;

        public void GetTargets(IUtilityBrain brain, List<UnityEngine.Object> targets)
        {
            if (m_Targets == null)
            {
                m_Targets = new List<ExampleTarget>(count);
                for (int i = 0; i < count; i++)
                {
                    var target = ScriptableObject.CreateInstance<ExampleTarget>();
                    target.name = $"Enemy {i + 1}";
                    target.hideFlags = HideFlags.DontSave;
                    target.Metres = nearest + i * spacing;
                    m_Targets.Add(target);
                }
            }
            foreach (ExampleTarget target in m_Targets)
                targets.Add(target);
        }
    }

    [Serializable, UtilityValueProvider("Examples/Target Distance", "Placeholder: metres to the target being scored (use with For Each).",
         Unit = "m", Max = 60f)]
    public sealed class ExampleTargetDistance : TargetValue<ExampleTarget>
    {
        protected override float GetValue(IUtilityBrain brain, ExampleTarget target) => target.Metres;
    }

    [Serializable, Utility("Examples/Flee", "Get away when hurt and enemies are close.")]
    public sealed class ExampleFlee : Utility
    {
    }

    [Serializable, Utility("Examples/Strafe", "Circle the target at mid range.")]
    public sealed class ExampleStrafe : Utility
    {
    }

    [Serializable, Utility("Examples/Shoot", "Fire, more willingly when slow.")]
    public sealed class ExampleShoot : Utility
    {
    }

    [Serializable, Utility("Examples/Hold Fire", "Baseline: wins when nothing else wants to.")]
    public sealed class ExampleHoldFire : Utility
    {
    }
}
