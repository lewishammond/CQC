using System;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>
    /// A number on an input or action that designers can either type in or wire up in the brain graph (to a variable,
    /// a formula, another input…). Read it with <see cref="BotContext.Get(BotParam)"/>. Every public BotParam field
    /// becomes a port on the node, using the field's [Tooltip] as help.
    /// </summary>
    [Serializable]
    public struct BotParam
    {
        [SerializeField] private float value;
        // 1-based index into the brain's programs; 0 means "just use value".
        [SerializeField, HideInInspector] private int program;

        public BotParam(float value)
        {
            this.value = value;
            program = 0;
        }

        /// <summary>The typed-in value (used when nothing is wired).</summary>
        public readonly float Value => value;
        public readonly bool IsWired => program > 0;
        internal readonly int ProgramIndex => program - 1;

        internal static BotParam Wired(float fallback, int programIndex) => new(fallback) { program = programIndex + 1 };

        public static implicit operator BotParam(float value) => new(value);

        public override readonly string ToString() => IsWired ? $"wired #{ProgramIndex}" : value.ToString("0.###");
    }
}
