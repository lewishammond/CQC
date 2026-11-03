using System;
using UnityEngine;
using CQC.Game.AI.Utility.Definitions;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// How an AI ship flies: which brain drives each channel, what it perceives, how intent becomes sticks, and how
    /// human the result looks. Shared by any number of AI ships.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Pilot Profile", order = -836, fileName = "ShipPilotProfile")]
    public sealed class ShipPilotProfile : ScriptableObject
    {
        /// <summary>Which brain picks the behaviour for one channel, and what runs when it picks nothing usable.</summary>
        [Serializable]
        public struct ChannelBinding
        {
            [Tooltip("The brain whose winning action (a ship behaviour for this channel) runs. Empty = always the fallback.")]
            public UtilityBrainId brain;

            [Tooltip("Runs when the brain has no winner or its action isn't a behaviour for this channel. Empty = do nothing.")]
            public ShipBehaviour fallback;
        }

        [Header("Brains")]
        [SerializeField] private ChannelBinding move;
        [SerializeField] private ChannelBinding facing;
        [SerializeField] private ChannelBinding trigger;

        [Header("Pipeline")]
        [Tooltip("Run in order on each channel's target before behaviours see it (reaction delay, late noticing).")]
        [SerializeField] private ShipPerceptionFilter[] perception = Array.Empty<ShipPerceptionFilter>();

        [Tooltip("Turn intent into stick input, in order; each writes its own part (move stick, aim, trigger). At least one required.")]
        [SerializeField] private ShipIntentTranslator[] translators = Array.Empty<ShipIntentTranslator>();

        [Tooltip("Run in order on the translator's output (aim wander, sloppy sticks, trigger discipline).")]
        [SerializeField] private ShipHumaniser[] humanisers = Array.Empty<ShipHumaniser>();

        [Tooltip("Path planning and live obstacle avoidance applied to every Move behaviour's intent.")]
        [SerializeField] private global::CQC.Game.AI.Ship.Navigation.ShipNavigationSettings navigation = new();

        public ShipPerceptionFilter[] Perception => perception;
        public ShipIntentTranslator[] Translators => translators;
        public ShipHumaniser[] Humanisers => humanisers;
        public global::CQC.Game.AI.Ship.Navigation.ShipNavigationSettings Navigation => navigation;

        public ChannelBinding GetBinding(ShipChannel channel) => channel switch
        {
            ShipChannel.Move => move,
            ShipChannel.Facing => facing,
            _ => trigger
        };

        /// <summary>Builds a profile in code (tests, tools).</summary>
        public static ShipPilotProfile Create(ChannelBinding moveBinding, ChannelBinding facingBinding,
            ChannelBinding triggerBinding, ShipIntentTranslator[] intentTranslators,
            ShipPerceptionFilter[] perceptionFilters = null, ShipHumaniser[] humaniserStages = null)
        {
            var profile = CreateInstance<ShipPilotProfile>();
            profile.move = moveBinding;
            profile.facing = facingBinding;
            profile.trigger = triggerBinding;
            profile.translators = intentTranslators ?? Array.Empty<ShipIntentTranslator>();
            profile.perception = perceptionFilters ?? Array.Empty<ShipPerceptionFilter>();
            profile.humanisers = humaniserStages ?? Array.Empty<ShipHumaniser>();
            return profile;
        }

        private void OnValidate()
        {
            Check(move, ShipChannel.Move);
            Check(facing, ShipChannel.Facing);
            Check(trigger, ShipChannel.Trigger);
        }

        private void Check(ChannelBinding binding, ShipChannel channel)
        {
            if (binding.fallback != null && binding.fallback.Channel != channel)
                Debug.LogWarning($"{name}: {binding.fallback.name} is a {binding.fallback.Channel} behaviour but is the {channel} fallback; it will be ignored.", this);
        }
    }
}
