using System;
using System.Collections.Generic;
using CQC.Game.Loading;
using CQC.Game.UI.Palette;
using CQC.Game.Utils.Singleton;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.AI.Bots
{
    /// <summary>
    /// The bots of this play session, kept separately from the player database. A bot is identified by its callsign: the
    /// same name in the next match is the same bot, with the same id, colour and running stats.
    /// </summary>
    public sealed class BotDatabase : MonoBehaviourSingleton<BotDatabase, Persistent>
    {
        public const int FirstBotId = 1000;

        // Swatches players don't use (players are Blue, Red, Green, Gold), in the order bots get them.
        [NoAutoStaticsCleanup]
        private static readonly Color[] s_BotColors = {
            Superficial35Palette.Petal,
            Superficial35Palette.Orange,
            Superficial35Palette.Mint,
            Superficial35Palette.Magenta,
            Superficial35Palette.Lime,
            Superficial35Palette.Apricot,
            Superficial35Palette.Cyan,
            Superficial35Palette.Pink,
        };

        private readonly Dictionary<string, BotParticipant> botsByName = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<BotParticipant> bots = new();

        public IReadOnlyList<BotParticipant> Bots => bots;

        /// <summary>
        /// The session's bot called <paramref name="bot"/>'s name (made on first use), updated with its current
        /// difficulty and leaderboard setting. Its colour avoids <paramref name="takenColors"/> where it can.
        /// </summary>
        public BotParticipant GetOrCreate(Bot bot, bool countsForLeaderboard, IReadOnlyCollection<Color> takenColors = null)
        {
            string name = string.IsNullOrWhiteSpace(bot.Name) ? $"AI{bots.Count + 1}" : bot.Name.Trim();
            if (!botsByName.TryGetValue(name, out var participant)) {
                participant = new BotParticipant(FirstBotId + bots.Count, name, PickColor(takenColors));
                botsByName.Add(name, participant);
                bots.Add(participant);
            } else if (takenColors != null && Contains(takenColors, participant.Color)) {
                participant.Color = PickColor(takenColors);
            }
            participant.Difficulty = bot.Difficulty;
            participant.CountsForLeaderboard = countsForLeaderboard;
            return participant;
        }

        public bool TryGet(string name, out BotParticipant participant) => botsByName.TryGetValue(name ?? string.Empty, out participant);

        /// <summary>Forgets every bot (a new session).</summary>
        public void Clear()
        {
            bots.Clear();
            botsByName.Clear();
        }

        private Color PickColor(IReadOnlyCollection<Color> taken)
        {
            // Prefer a colour no player or other bot this match has; otherwise cycle.
            foreach (var color in s_BotColors) {
                if ((taken == null || !Contains(taken, color)) && !UsedByBot(color))
                    return color;
            }
            foreach (var color in s_BotColors) {
                if (taken == null || !Contains(taken, color))
                    return color;
            }
            return s_BotColors[bots.Count % s_BotColors.Length];
        }

        private bool UsedByBot(Color color)
        {
            foreach (var bot in bots) {
                if (bot.Color == color)
                    return true;
            }
            return false;
        }

        private static bool Contains(IReadOnlyCollection<Color> colors, Color color)
        {
            foreach (var taken in colors) {
                if (taken == color)
                    return true;
            }
            return false;
        }
    }
}
