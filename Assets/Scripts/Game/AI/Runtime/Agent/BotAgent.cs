using System;
using System.Collections.Generic;
using CQC.Game.Ship;
using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>A graph variable value set for one bot or difficulty, replacing the brain's default.</summary>
    [Serializable]
    public struct BrainParameterOverride
    {
        [Tooltip("The variable's name in the brain graph.")]
        public string Name;
        public float Value;

        public BrainParameterOverride(string name, float value)
        {
            Name = name;
            Value = value;
        }
    }

    /// <summary>
    /// A bot pilot. Put it on a ship (or let the bot spawner do it): it looks around, thinks with its
    /// <see cref="BotBrain"/> a few times a second, and flies the ship through the same <see cref="ShipControls"/> a
    /// human uses. The <see cref="BotDirector"/> ticks it; it stops whenever the ship's controls are locked.
    /// </summary>
    [RequireComponent(typeof(AIAgent))]
    public sealed class BotAgent : MonoBehaviour
    {
        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_PerceiveMarker = new("BotAgent.Perceive");
        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_FlyMarker = new("BotAgent.Fly");

        [Tooltip("What the bot decides to do.")]
        [SerializeField] private BotBrain brain;
        [Tooltip("How well it does it.")]
        [SerializeField] private BotSkill skill = BotSkill.Normal;
        [Tooltip("Values for the brain's variables that differ from the graph's defaults.")]
        [SerializeField] private List<BrainParameterOverride> parameterOverrides = new();
        [Tooltip("Random seed for this bot's choices and aim wobble; 0 picks one at random.")]
        [SerializeField] private uint seed;

        private AIAgent agent;
        private ShipControls controls;
        private BotShipControlSource source;
        private BotContext context;
        private BotMind mind;
        private BotPilot pilot;
        private float nextDecision;
        private bool acting;

        public BotBrain Brain => brain;
        public BotSkill Skill => skill;
        public AIAgent Agent => agent;
        public BotContext Context => context;
        public BotMind Mind => mind;
        public BotPilot Pilot => pilot;
        public string DisplayName => agent != null ? agent.DisplayName : name;
        public float DecisionRate => Mathf.Max(1f, skill.DecisionsPerSecond);

        /// <summary>Sets up the bot in one go (before or after it's enabled).</summary>
        public void Configure(BotBrain newBrain, BotSkill newSkill, IReadOnlyList<BrainParameterOverride> overrides = null)
        {
            brain = newBrain;
            skill = newSkill;
            parameterOverrides.Clear();
            if (overrides != null)
                parameterOverrides.AddRange(overrides);
            if (context != null)
                ApplyConfiguration();
        }

        private void Awake()
        {
            agent = GetComponent<AIAgent>();
            controls = GetComponentInParent<ShipControls>();
            if (!TryGetComponent(out source))
                source = gameObject.AddComponent<BotShipControlSource>();

            context = new BotContext(this) {
                Movement = GetComponentInParent<ShipMovement>(),
                Health = GetComponentInParent<ShipHealth>(),
                Shooting = GetComponentInParent<ShipShooting>(),
                Mechanics = GetComponentInParent<ShipMechanics>(),
            };
            uint actualSeed = seed != 0 ? seed : (uint)UnityEngine.Random.Range(1, int.MaxValue);
            context.Seed(actualSeed);
            mind = new BotMind(context);
            pilot = new BotPilot(context, actualSeed % 1000 / 1000f);
            ApplyConfiguration();
        }

        private void OnEnable()
        {
            if (controls != null)
                controls.SetSource(source);
            if (context.Health != null)
                context.Health.Damaged += OnDamaged;

            var world = BotWorld.Current;
            context.World = world;
            world.AddBot(this);
            // Spread first decisions so bots spawned together don't all think on the same step.
            nextDecision = world.Time + context.Random.NextFloat() / DecisionRate;
            if (Application.isPlaying)
                BotDirector.EnsureExists();
        }

        private void OnDisable()
        {
            if (context.Health != null)
                context.Health.Damaged -= OnDamaged;
            context.World?.RemoveBot(this);
            StopActing();
        }

        private void ApplyConfiguration()
        {
            context.Brain = brain;
            context.Skill = skill;
            mind.SetBrain(brain);
            context.ParameterValues = ResolveParameters(brain, parameterOverrides);
        }

        /// <summary>Brain defaults with <paramref name="overrides"/> applied by name (unknown names are reported once).</summary>
        internal static float[] ResolveParameters(BotBrain brain, IReadOnlyList<BrainParameterOverride> overrides)
        {
            if (brain == null)
                return Array.Empty<float>();
            var values = new float[brain.Parameters.Count];
            for (int i = 0; i < values.Length; i++)
                values[i] = brain.Parameters[i].DefaultValue;
            if (overrides == null)
                return values;
            foreach (var parameter in overrides) {
                int index = brain.FindParameter(parameter.Name);
                if (index >= 0)
                    values[index] = parameter.Value;
                else
                    Debug.LogWarning($"Bot brain '{brain.name}' has no variable called '{parameter.Name}' to override.", brain);
            }
            return values;
        }

        internal bool IsDecisionDue(float time) => acting && time >= nextDecision;

        /// <summary>Looks around and re-decides every channel.</summary>
        internal void Think(float time)
        {
            if (!acting)
                return;
            nextDecision = time + 1f / DecisionRate;
            context.Time = time;
            Perceive();
            mind.Think();
        }

        /// <summary>Runs the chosen actions and flies the ship for one physics step.</summary>
        internal void Fly(float time, float deltaTime)
        {
            context.Time = time;
            context.DeltaTime = deltaTime;
            bool canAct = isActiveAndEnabled && brain != null && context.World.TryGetAgent(agent.Id, out context.Self) &&
                          context.Self.Alive;
            if (!canAct) {
                StopActing();
                return;
            }
            if (!acting) {
                acting = true;
                Think(time);
            }

            using (s_FlyMarker.Auto()) {
                context.Intent.BeginStep(time);
                mind.TickActions();
                source.Set(pilot.Fly());
            }
        }

        private void Perceive()
        {
            using (s_PerceiveMarker.Auto()) {
                var memory = context.Memory;
                var world = context.World;
                var self = context.Self;
                memory.BeginLook();
                float halfView = skill.FieldOfView * 0.5f;
                foreach (ref readonly var other in world.Agents) {
                    if (other.Id == self.Id || !other.Alive)
                        continue;
                    var offset = other.Position - self.Position;
                    float distance = offset.magnitude;
                    if (distance > skill.SightRange)
                        continue;
                    bool close = distance <= skill.ProximitySenseRange;
                    if (!close && halfView < 180f && Vector2.Angle(self.Forward, offset) > halfView)
                        continue;
                    if (!BotPhysics.HasLineOfSight(self.Position, other.Position))
                        continue;
                    memory.See(other, world.RelationBetween(self, other), context.Time, skill.ReactionTime);
                }
                memory.Forget(context.Time, skill.MemorySpan, world);
            }
        }

        private void StopActing()
        {
            if (!acting && source != null && source.Frame.Held == 0)
                return;
            acting = false;
            mind?.StopAll();
            context?.Intent.ReleaseAll();
            pilot?.Reset();
            if (source != null)
                source.Clear();
        }

        private void OnDamaged(ShipDamage damage)
        {
            context.Blackboard.LastDamageTime = context.Time;
            context.Blackboard.LastDamageDirection = damage.Direction;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (context == null || !Application.isPlaying)
                return;
            BotGizmos.Draw(this);
        }
#endif
    }
}
