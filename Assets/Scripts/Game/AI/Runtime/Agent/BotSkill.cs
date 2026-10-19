using System;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>
    /// How well a bot flies and fights: the handicaps that separate Easy from Hard. The brain decides *what* to do;
    /// these decide how quickly and accurately it notices, thinks, aims and shoots.
    /// </summary>
    [Serializable]
    public struct BotSkill
    {
        [Header("Thinking")]
        [Tooltip("How many times a second the bot reconsiders its choices.")]
        [Range(1f, 30f)] public float DecisionsPerSecond;
        [Tooltip("How many of the best options it may pick between (1 = always the best, higher = less predictable).")]
        [Range(1, 5)] public int TopChoices;
        [Tooltip("Options scoring below this fraction of the best are never picked.")]
        [Range(0f, 1f)] public float TopChoiceThreshold;
        [Tooltip("Random wobble added to every score (0 = none, 0.2 = ±20%).")]
        [Range(0f, 0.5f)] public float ScoreNoise;

        [Header("Noticing")]
        [Tooltip("Seconds between first seeing an enemy and reacting to it.")]
        [Min(0f)] public float ReactionTime;
        [Tooltip("How far the bot can see, in world units.")]
        [Min(1f)] public float SightRange;
        [Tooltip("Width of the bot's view cone in degrees (360 = sees all around).")]
        [Range(30f, 360f)] public float FieldOfView;
        [Tooltip("Enemies this close are noticed even outside the view cone.")]
        [Min(0f)] public float ProximitySenseRange;
        [Tooltip("Seconds an enemy out of sight is remembered.")]
        [Min(0f)] public float MemorySpan;

        [Header("Aiming")]
        [Tooltip("Typical aim error in degrees.")]
        [Min(0f)] public float AimErrorDegrees;
        [Tooltip("Extra aim error per 90°/s the target crosses the bot's view.")]
        [Min(0f)] public float AimErrorFromMotion;
        [Tooltip("Seconds for extra aim error to settle after switching target.")]
        [Min(0f)] public float AimSettleTime;
        [Tooltip("How well the bot leads moving targets (0 = aims where they are, 1 = perfect lead).")]
        [Range(0f, 1f)] public float LeadAccuracy;

        [Header("Shooting")]
        [Tooltip("Only fires when the nose is within this many degrees of the aim point.")]
        [Range(0.5f, 45f)] public float FireToleranceDegrees;
        [Tooltip("Seconds lined up before pulling the trigger.")]
        [Min(0f)] public float TriggerDelay;
        [Tooltip("Once firing, keeps firing at least this long.")]
        [Min(0f)] public float MinBurstTime;

        [Header("Flying")]
        [Tooltip("Seconds ahead the bot looks for walls.")]
        [Range(0.1f, 3f)] public float AvoidanceLookahead;

        /// <summary>A competent middle-of-the-road pilot.</summary>
        public static BotSkill Normal => new() {
            DecisionsPerSecond = 10f,
            TopChoices = 2,
            TopChoiceThreshold = 0.9f,
            ScoreNoise = 0.05f,
            ReactionTime = 0.35f,
            SightRange = 45f,
            FieldOfView = 220f,
            ProximitySenseRange = 8f,
            MemorySpan = 4f,
            AimErrorDegrees = 3f,
            AimErrorFromMotion = 4f,
            AimSettleTime = 0.5f,
            LeadAccuracy = 0.8f,
            FireToleranceDegrees = 8f,
            TriggerDelay = 0.1f,
            MinBurstTime = 0.3f,
            AvoidanceLookahead = 0.8f,
        };

        /// <summary>A slow, forgiving pilot: sees less, reacts late, aims loosely.</summary>
        public static BotSkill Easy => new() {
            DecisionsPerSecond = 5f,
            TopChoices = 3,
            TopChoiceThreshold = 0.75f,
            ScoreNoise = 0.15f,
            ReactionTime = 0.7f,
            SightRange = 30f,
            FieldOfView = 160f,
            ProximitySenseRange = 5f,
            MemorySpan = 2.5f,
            AimErrorDegrees = 8f,
            AimErrorFromMotion = 10f,
            AimSettleTime = 1f,
            LeadAccuracy = 0.4f,
            FireToleranceDegrees = 14f,
            TriggerDelay = 0.3f,
            MinBurstTime = 0.2f,
            AvoidanceLookahead = 0.6f,
        };

        /// <summary>A sharp pilot: quick, aware and accurate, but still human-like.</summary>
        public static BotSkill Hard => new() {
            DecisionsPerSecond = 15f,
            TopChoices = 1,
            TopChoiceThreshold = 1f,
            ScoreNoise = 0.02f,
            ReactionTime = 0.2f,
            SightRange = 60f,
            FieldOfView = 300f,
            ProximitySenseRange = 12f,
            MemorySpan = 6f,
            AimErrorDegrees = 1.2f,
            AimErrorFromMotion = 1.5f,
            AimSettleTime = 0.25f,
            LeadAccuracy = 0.95f,
            FireToleranceDegrees = 5f,
            TriggerDelay = 0.05f,
            MinBurstTime = 0.4f,
            AvoidanceLookahead = 1f,
        };

        /// <summary>A perfect pilot, for tests.</summary>
        public static BotSkill Perfect => new() {
            DecisionsPerSecond = 20f,
            TopChoices = 1,
            TopChoiceThreshold = 1f,
            SightRange = 200f,
            FieldOfView = 360f,
            ProximitySenseRange = 200f,
            MemorySpan = 10f,
            LeadAccuracy = 1f,
            FireToleranceDegrees = 5f,
            AvoidanceLookahead = 0.8f,
        };
    }
}
