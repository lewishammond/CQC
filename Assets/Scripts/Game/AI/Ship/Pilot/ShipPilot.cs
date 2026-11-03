using System.Collections.Generic;
using CQC.Game.Ship;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Runtime;
using UnityEngine;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// Runs a <see cref="ShipPilotProfile"/> for one AI ship: perception → behaviours (Move, Facing, Trigger) →
    /// translator → humanisers → <see cref="ShipControls"/>. Plain C# so it can be driven without a scene;
    /// <see cref="AIShipPilot"/> is the component that feeds it brain decisions each fixed step.
    /// </summary>
    public sealed class ShipPilot : IShipPilotView
    {
        private const int k_ChannelCount = 3;
        private const int k_MaxResolvedTargets = 64;

        private sealed class PerceivedTarget : IPerceivedTarget
        {
            public Object Source { get; set; }
            public ITrackable Trackable { get; set; }
            public ShipSnapshot Perceived { get; set; }
            public ShipSnapshot Truth { get; set; }
            public float NoticedAt { get; set; }
        }

        private sealed class Channel
        {
            public ShipChannel Id;
            public BrainDecision Decision = BrainDecision.None;

            public ShipBehaviour Active;
            public object ActiveState;
            public ShipBehaviour Pending;
            public bool SwitchPending;

            public readonly PerceivedTarget Target = new();
            public Object PendingTarget;
            public bool TargetPending;
            public object[] FilterStates;

            public IPerceivedTarget CurrentTarget => Target.Source != null ? Target : null;
        }

        private readonly ShipPilotProfile m_Profile;
        private readonly GameObject m_Owner;
        private readonly ITrackable m_SelfTrackable;
        private readonly Channel[] m_Channels = new Channel[k_ChannelCount];
        private readonly Dictionary<ShipBehaviour, object> m_BehaviourStates = new();
        private readonly object[] m_TranslatorStates;
        private readonly object[] m_HumaniserStates;
        private readonly Dictionary<Object, ITrackable> m_Resolved = new();
        private readonly HashSet<UtilityActionId> m_Warned = new();
        private readonly IShipContactSource m_Contacts;
        private readonly IShipBoldnessSource m_Boldness;
        private readonly Navigation.ShipNavigator m_Navigator;

        private ShipSnapshot m_Self;
        private ShipIntent m_Intent;
        private ShipControls m_Translated;
        private ShipControls m_Controls;
        private UtilityDifficulty m_Difficulty;
        private float m_Time;
        private float m_DeltaTime;

        public ShipPilot(ShipPilotProfile profile, GameObject owner, ITrackable self, IShipKinematics kinematics,
            IShipArmament armament, uint seed, IShipContactSource contacts = null, IShipBoldnessSource boldness = null)
        {
            m_Boldness = boldness;
            m_Profile = profile;
            m_Owner = owner;
            m_SelfTrackable = self;
            m_Contacts = contacts;
            Kinematics = kinematics;
            Armament = armament;
            Random = new PilotRandom(seed);

            ShipPerceptionFilter[] filters = profile.Perception ?? System.Array.Empty<ShipPerceptionFilter>();
            for (int i = 0; i < k_ChannelCount; i++)
            {
                var channel = new Channel { Id = (ShipChannel)i, FilterStates = new object[filters.Length] };
                for (int f = 0; f < filters.Length; f++)
                    channel.FilterStates[f] = filters[f] != null ? filters[f].CreateStateObject() : null;
                m_Channels[i] = channel;
            }

            if (profile.Navigation != null && profile.Navigation.enabled)
                m_Navigator = new Navigation.ShipNavigator(profile.Navigation);

            ShipIntentTranslator[] translators = profile.Translators ?? System.Array.Empty<ShipIntentTranslator>();
            m_TranslatorStates = new object[translators.Length];
            for (int t = 0; t < translators.Length; t++)
                m_TranslatorStates[t] = translators[t] != null ? translators[t].CreateStateObject() : null;

            ShipHumaniser[] humanisers = profile.Humanisers ?? System.Array.Empty<ShipHumaniser>();
            m_HumaniserStates = new object[humanisers.Length];
            for (int h = 0; h < humanisers.Length; h++)
                m_HumaniserStates[h] = humanisers[h] != null ? humanisers[h].CreateStateObject() : null;
        }

        public ShipPilotProfile Profile => m_Profile;
        public PilotRandom Random { get; }
        public ShipSnapshot Self => m_Self;
        public IShipKinematics Kinematics { get; }
        public IShipArmament Armament { get; }
        public ShipIntent Intent => m_Intent;
        public ShipControls Translated => m_Translated;
        public ShipControls Controls => m_Controls;

        /// <summary>The pilot's navigation (path following, live avoidance), or null when the profile turns it off.</summary>
        public Navigation.ShipNavigator Navigator => m_Navigator;

        /// <summary>The boldness every stage sees this tick (0 without an <see cref="IShipBoldnessSource"/>).</summary>
        public float Boldness => m_Boldness != null ? Mathf.Clamp01(m_Boldness.Boldness) : 0f;

        /// <summary>
        /// When set, every stage sees this skill (0..1) instead of the difficulty's. For tuning tools; null = use the
        /// difficulty.
        /// </summary>
        public float? SkillOverride { get; set; }

        /// <summary>The skill every stage sees: <see cref="SkillOverride"/> when set, else the difficulty's (as of the last tick).</summary>
        public float Skill => SkillOverride.HasValue
            ? Mathf.Clamp01(SkillOverride.Value)
            : UtilityDifficulty.SkillOf(m_Difficulty);

        /// <summary>
        /// True = the pilot knows exactly where every target is, whatever its sensors have seen. For tuning tools; the
        /// brains still only see what the sensors report.
        /// </summary>
        public bool IgnoreSensors { get; set; }

        /// <summary>The behaviour running on <paramref name="channel"/>, or null.</summary>
        public ShipBehaviour GetActiveBehaviour(ShipChannel channel) => m_Channels[(int)channel].Active;

        public IPerceivedTarget GetTarget(ShipChannel channel) => m_Channels[(int)channel].CurrentTarget;

        /// <summary>
        /// Hands the pilot a brain's latest decision for <paramref name="channel"/>. Cheap to call every step; a change of
        /// behaviour or target takes effect (Exit, then Enter) at the next <see cref="Tick"/>.
        /// </summary>
        public void SetDecision(ShipChannel channel, in BrainDecision decision)
        {
            Channel slot = m_Channels[(int)channel];
            slot.Decision = decision;

            ShipBehaviour wanted = PickBehaviour(channel, decision);
            ShipBehaviour current = slot.SwitchPending ? slot.Pending : slot.Active;
            Object wantedTarget = decision.Target;
            Object currentTarget = slot.TargetPending ? slot.PendingTarget : slot.Target.Source;

            bool targetChanged = wantedTarget != currentTarget;
            if (targetChanged)
            {
                slot.PendingTarget = wantedTarget;
                slot.TargetPending = true;
            }

            // A new target restarts the behaviour so it can reset its state for the new chase.
            if (wanted != current || (targetChanged && wanted != null))
            {
                slot.Pending = wanted;
                slot.SwitchPending = true;
            }
        }

        /// <summary>Runs one step and returns the controls to fly with.</summary>
        public ShipControls Tick(float time, float deltaTime, UtilityDifficulty difficulty)
        {
            m_Time = time;
            m_DeltaTime = deltaTime;
            m_Difficulty = difficulty;
            m_Self = ShipSnapshot.Capture(m_SelfTrackable, time);
            m_Intent = default;

            for (int i = 0; i < k_ChannelCount; i++)
            {
                TickChannel(m_Channels[i]);
                // Route the move before Facing runs, so "face travel direction" faces where the ship really goes.
                if (i == (int)ShipChannel.Move && m_Navigator != null)
                {
                    Channel move = m_Channels[i];
                    ShipPilotContext moveContext = CreateContext(move.CurrentTarget, move.Decision, ShipChannel.Move);
                    m_Navigator.Route(in moveContext, ref m_Intent.Move);
                }
            }

            ShipPilotContext context = CreateContext(PrimaryTarget(), BrainDecision.None, ShipChannel.Move);
            var controls = ShipControls.None;
            ShipIntentTranslator[] translators = m_Profile.Translators;
            if (translators != null)
            {
                for (int t = 0; t < translators.Length; t++)
                {
                    if (translators[t] != null)
                        translators[t].TranslateInternal(in context, m_TranslatorStates[t], ref controls);
                }
            }
            controls.Move = Vector2.ClampMagnitude(controls.Move, 1f);
            m_Translated = controls;

            ShipHumaniser[] humanisers = m_Profile.Humanisers;
            if (humanisers != null)
            {
                for (int h = 0; h < humanisers.Length; h++)
                {
                    if (humanisers[h] != null)
                        humanisers[h].ApplyInternal(in context, m_HumaniserStates[h], in m_Translated, ref controls);
                }
            }

            controls.Move = Vector2.ClampMagnitude(controls.Move, 1f);
            m_Controls = controls;
            return controls;
        }

        /// <summary>Exits every running behaviour and clears the controls (pilot disabled, ship destroyed).</summary>
        public void Stop()
        {
            for (int i = 0; i < k_ChannelCount; i++)
            {
                Channel slot = m_Channels[i];
                if (slot.Active != null)
                {
                    ShipPilotContext context = CreateContext(slot.CurrentTarget, slot.Decision, slot.Id);
                    slot.Active.ExitInternal(in context, slot.ActiveState);
                }

                // Leave the decision to be re-applied as pending, so a restart re-enters cleanly.
                slot.Pending = slot.Active;
                slot.SwitchPending = slot.Active != null;
                slot.Active = null;
                slot.ActiveState = null;
            }

            m_Intent = default;
            m_Translated = ShipControls.None;
            m_Controls = ShipControls.None;
        }

        public bool TryPerceive(Object target, out ShipSnapshot snapshot)
        {
            snapshot = default;
            if (target == null)
                return false;

            for (int i = 0; i < k_ChannelCount; i++)
            {
                PerceivedTarget tracked = m_Channels[i].Target;
                if (tracked.Source == target)
                {
                    snapshot = tracked.Perceived;
                    return snapshot.IsValid;
                }
            }

            snapshot = Sense(target, Resolve(target));
            return snapshot.IsValid;
        }

        /// <summary>
        /// What the pilot knows about <paramref name="source"/> before any filter: the live state with no contact source;
        /// otherwise live while visible, a short guess on from where it was last seen while remembered, and invalid when it
        /// isn't a contact.
        /// </summary>
        private ShipSnapshot Sense(Object source, ITrackable trackable)
        {
            // Objectives (flags, bases) are public knowledge; only ships have to be seen.
            if (m_Contacts == null || IgnoreSensors || trackable is IPublicTrackable)
                return ShipSnapshot.Capture(trackable, m_Time);

            if (!m_Contacts.TryGet(source, out ShipContact contact))
                return default;

            return contact.IsVisible ? ShipSnapshot.Capture(trackable, m_Time) : contact.EstimateAt(m_Time);
        }

        private void TickChannel(Channel slot)
        {
            if (slot.TargetPending)
                ApplyTargetChange(slot);

            Perceive(slot);

            ShipPilotContext context = CreateContext(slot.CurrentTarget, slot.Decision, slot.Id);
            if (slot.SwitchPending)
            {
                slot.SwitchPending = false;
                if (slot.Active != null)
                    slot.Active.ExitInternal(in context, slot.ActiveState);

                slot.Active = slot.Pending;
                slot.ActiveState = slot.Active != null ? GetState(slot.Active) : null;
                slot.Pending = null;
                if (slot.Active != null)
                    slot.Active.EnterInternal(in context, slot.ActiveState);
            }

            if (slot.Active != null)
                slot.Active.TickInternal(in context, slot.ActiveState, ref m_Intent);
        }

        private void ApplyTargetChange(Channel slot)
        {
            slot.TargetPending = false;
            PerceivedTarget target = slot.Target;
            target.Source = slot.PendingTarget;
            target.Trackable = Resolve(slot.PendingTarget);
            target.NoticedAt = m_Time;
            target.Truth = default;
            target.Perceived = default;
            slot.PendingTarget = null;

            ShipPerceptionFilter[] filters = m_Profile.Perception;
            if (filters == null)
                return;

            ShipPilotContext context = CreateContext(slot.CurrentTarget, slot.Decision, slot.Id);
            for (int f = 0; f < filters.Length; f++)
            {
                if (filters[f] != null)
                    filters[f].TargetChangedInternal(in context, slot.FilterStates[f]);
            }
        }

        private void Perceive(Channel slot)
        {
            PerceivedTarget target = slot.Target;
            if (target.Source == null)
                return;

            ShipSnapshot truth = ShipSnapshot.Capture(target.Trackable, m_Time);
            ShipSnapshot perceived = Sense(target.Source, target.Trackable);

            // Filters only distort what the pilot knows; an unknown target stays unknown rather than leaking the truth.
            ShipPerceptionFilter[] filters = m_Profile.Perception;
            if (filters != null && perceived.IsValid)
            {
                // Filters see the previous perceived state through context.Target until they write the new one.
                ShipPilotContext context = CreateContext(target, slot.Decision, slot.Id);
                for (int f = 0; f < filters.Length; f++)
                {
                    if (filters[f] != null)
                        filters[f].PerceiveInternal(in context, slot.FilterStates[f], in truth, ref perceived);
                }
            }

            target.Truth = truth;
            target.Perceived = perceived;
        }

        private ShipBehaviour PickBehaviour(ShipChannel channel, in BrainDecision decision)
        {
            if (decision.Action is ShipBehaviour behaviour && behaviour.Channel == channel)
                return behaviour;

            if (decision.Action != null && m_Warned.Add(decision.Action))
            {
                string reason = decision.Action is ShipBehaviour other
                    ? $"is a {other.Channel} behaviour"
                    : "isn't a ship behaviour";
                Debug.LogWarning($"{(m_Owner != null ? m_Owner.name : nameof(ShipPilot))}: action {decision.Action.name} {reason}, so the {channel} channel runs its fallback instead.", m_Owner);
            }

            ShipBehaviour fallback = m_Profile.GetBinding(channel).fallback;
            return fallback != null && fallback.Channel == channel ? fallback : null;
        }

        private object GetState(ShipBehaviour behaviour)
        {
            if (!m_BehaviourStates.TryGetValue(behaviour, out object state))
            {
                state = behaviour.CreateStateObject();
                m_BehaviourStates.Add(behaviour, state);
            }
            return state;
        }

        private IPerceivedTarget PrimaryTarget()
        {
            IPerceivedTarget facing = m_Channels[(int)ShipChannel.Facing].CurrentTarget;
            return facing ?? m_Channels[(int)ShipChannel.Move].CurrentTarget;
        }

        private ShipPilotContext CreateContext(IPerceivedTarget target, in BrainDecision decision, ShipChannel channel) =>
            new(m_Owner, in m_Self, target, Kinematics, Armament, m_Difficulty, Skill, Random, m_Time,
                m_DeltaTime, in m_Intent, in decision, channel, Boldness);

        private ITrackable Resolve(Object target)
        {
            if (target == null)
                return null;
            if (m_Resolved.TryGetValue(target, out ITrackable cached))
                return cached;

            ITrackable trackable = target switch
            {
                ITrackable direct => direct,
                GameObject gameObject => gameObject.GetComponentInParent<ITrackable>(),
                Component component => component.GetComponentInParent<ITrackable>(),
                _ => null
            };

            if (m_Resolved.Count >= k_MaxResolvedTargets)
                m_Resolved.Clear();
            m_Resolved[target] = trackable;
            return trackable;
        }
    }
}
