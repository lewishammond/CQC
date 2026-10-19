using System;

namespace CQC.Game.AI
{
    /// <summary>
    /// The independent decisions a bot makes at the same time. Each channel runs one action; they share the
    /// blackboard, so the bot can pick a target, fly, shoot and use an ability all at once. Evaluated in this order.
    /// </summary>
    public enum BotChannel
    {
        /// <summary>Who to fight. Usually writes the blackboard's current target.</summary>
        Targeting,
        /// <summary>Where and how to fly.</summary>
        Movement,
        /// <summary>When to shoot and where to point the guns.</summary>
        Weapons,
        /// <summary>Other ship buttons: boosts, toggles, special mechanics.</summary>
        Abilities,
    }

    /// <summary>What an action is scored against.</summary>
    public enum TargetKind
    {
        /// <summary>Scored once, with no target.</summary>
        None,
        /// <summary>Scored once for every enemy ship the bot knows about.</summary>
        Ship,
        /// <summary>Scored once for every point of interest (optionally of one kind).</summary>
        Point,
        /// <summary>Scored once for the blackboard's current target, if there is one.</summary>
        CurrentTarget,
    }

    /// <summary>What an input needs to give a value.</summary>
    public enum InputScope
    {
        /// <summary>Reads only the bot itself (health, speed…). Works in any action.</summary>
        Self,
        /// <summary>Reads the ship being scored. Only in Ship or Current Target actions.</summary>
        Ship,
        /// <summary>Reads the point being scored. Only in Point actions.</summary>
        Point,
        /// <summary>Reads whatever target is being scored, ship or point.</summary>
        AnyTarget,
    }

    /// <summary>
    /// Registers a <see cref="BotInput"/> with the brain editor. The id is stored in graphs, so never change it once
    /// shipped; the title, category and description are what designers see.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class BotInputAttribute : Attribute
    {
        public BotInputAttribute(string id, string title, string category, string description)
        {
            Id = id;
            Title = title;
            Category = category;
            Description = description;
        }

        public string Id { get; }
        public string Title { get; }
        public string Category { get; }
        public string Description { get; }
        public InputScope Scope { get; set; } = InputScope.Self;
    }

    /// <summary>
    /// Registers a <see cref="BotAction"/> with the brain editor. The id is stored in graphs, so never change it once
    /// shipped; the title and description are what designers see.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class BotActionAttribute : Attribute
    {
        public BotActionAttribute(string id, string title, BotChannel channel, string description)
        {
            Id = id;
            Title = title;
            Channel = channel;
            Description = description;
        }

        public string Id { get; }
        public string Title { get; }
        public BotChannel Channel { get; }
        public string Description { get; }
        /// <summary>The target kind new nodes of this action start with.</summary>
        public TargetKind Targets { get; set; } = TargetKind.None;
    }
}
