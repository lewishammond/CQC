using CQC.Game.Ship;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Runtime;
using UnityEngine;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// Everything a behaviour, filter, translator or humaniser may read this tick. Built by the pilot; read-only.
    /// </summary>
    public readonly struct ShipPilotContext
    {
        internal ShipPilotContext(GameObject owner, in ShipSnapshot self, IPerceivedTarget target,
            IShipKinematics kinematics, IShipArmament armament, UtilityDifficulty difficulty, float skill,
            PilotRandom random, float time, float deltaTime, in ShipIntent intent, in BrainDecision decision,
            ShipChannel channel, float boldness = 0f)
        {
            Owner = owner;
            Self = self;
            Target = target;
            Kinematics = kinematics;
            Armament = armament;
            Difficulty = difficulty;
            Skill = skill;
            Random = random;
            Time = time;
            DeltaTime = deltaTime;
            Intent = intent;
            Decision = decision;
            Channel = channel;
            Boldness = boldness;
        }

        /// <summary>The AI ship's GameObject.</summary>
        public GameObject Owner { get; }

        /// <summary>The AI ship's own state (always the truth).</summary>
        public ShipSnapshot Self { get; }

        /// <summary>
        /// The target as perceived, or null. In a behaviour or filter: that channel's target. In a translator or
        /// humaniser: the Facing channel's target, else the Move channel's.
        /// </summary>
        public IPerceivedTarget Target { get; }

        /// <summary>True when there is a target and it is currently perceived.</summary>
        public bool HasTarget => Target != null && Target.Perceived.IsValid;

        /// <summary>The AI ship's handling limits. Never null.</summary>
        public IShipKinematics Kinematics { get; }

        /// <summary>The AI ship's guns, or null when it has none.</summary>
        public IShipArmament Armament { get; }

        /// <summary>The agent's difficulty, or null for Default. Use it as the key for difficulty-scaled tuning.</summary>
        public UtilityDifficulty Difficulty { get; }

        /// <summary>
        /// How good this pilot is, 0 = clumsy beginner, 1 = flawless; from <see cref="Difficulty"/>, or its override
        /// (see <see cref="ShipPilot.SkillOverride"/>). Humanisers and filters scale with it.
        /// </summary>
        public float Skill { get; }

        /// <summary>This pilot's random stream.</summary>
        public PilotRandom Random { get; }

        /// <summary>Game time of this tick.</summary>
        public float Time { get; }

        /// <summary>Seconds since the last tick (the fixed timestep).</summary>
        public float DeltaTime { get; }

        /// <summary>
        /// The intent so far this tick. Facing sees Move's result; Trigger sees Move's and Facing's; translators and
        /// humanisers see all three.
        /// </summary>
        public ShipIntent Intent { get; }

        /// <summary>In a behaviour: the decision that picked it. Elsewhere: <see cref="BrainDecision.None"/>.</summary>
        public BrainDecision Decision { get; }

        /// <summary>In a behaviour or filter: its channel. Elsewhere: meaningless.</summary>
        public ShipChannel Channel { get; }

        /// <summary>
        /// How much risk to take, 0 = normal care, 1 = all-in (late in a match and behind). From the ship's
        /// <see cref="IShipBoldnessSource"/>; 0 without one. Shrink safety margins and vetoes with it.
        /// </summary>
        public float Boldness { get; }
    }
}
