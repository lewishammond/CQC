using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.Loading
{
    public enum BotDifficulty
    {
        Easy,
        Normal,
        Hard
    }

    /// <summary>One AI pilot: its callsign and how well it flies.</summary>
    [Serializable]
    public sealed class Bot
    {
        public string Name;
        public BotDifficulty Difficulty = BotDifficulty.Normal;

        public Bot(string name, BotDifficulty difficulty)
        {
            Name = name;
            Difficulty = difficulty;
        }
    }

    /// <summary>
    /// AI bots chosen on the Bot Setup screen, filling the match alongside the joined players. Every bot has a callsign
    /// unique among the bots and the names passed in as taken (the players').
    /// </summary>
    [Serializable]
    public sealed class BotSettings
    {
        private const int RandomNameAttempts = 64;
        private const string FallbackNamePrefix = "AI";

        [SerializeField] private List<Bot> bots = new();
        /// <summary>Whether bot results are ranked on the leaderboard alongside the players'.</summary>
        public bool CountsForLeaderboard;

        public IReadOnlyList<Bot> Bots => bots;
        public int Count => bots.Count;

        /// <summary>
        /// Adds bots to, or removes them from, the end until there are <paramref name="count"/>. New bots take the last
        /// bot's difficulty (Normal for the first) and a name from <paramref name="nameSource"/> that isn't in
        /// <paramref name="takenNames"/> or used by another bot, falling back to AI1, AI2… when it has none to give.
        /// </summary>
        public void SetCount(int count, IEnumerable<string> takenNames = null, Func<string> nameSource = null)
        {
            count = Mathf.Max(0, count);
            if (count < bots.Count) {
                bots.RemoveRange(count, bots.Count - count);
                return;
            }

            var taken = TakenSet(takenNames);
            foreach (var bot in bots)
                taken.Add(bot.Name);
            while (bots.Count < count) {
                var difficulty = bots.Count > 0 ? bots[^1].Difficulty : BotDifficulty.Normal;
                var name = PickName(taken, nameSource);
                taken.Add(name);
                bots.Add(new Bot(name, difficulty));
            }
        }

        /// <summary>Renames any bot whose name is taken by a player or an earlier bot; returns whether any changed.</summary>
        public bool RenameConflicts(IEnumerable<string> takenNames, Func<string> nameSource = null)
        {
            var taken = TakenSet(takenNames);
            bool changed = false;
            foreach (var bot in bots) {
                if (string.IsNullOrWhiteSpace(bot.Name) || taken.Contains(bot.Name)) {
                    bot.Name = PickName(taken, nameSource);
                    changed = true;
                }
                taken.Add(bot.Name);
            }
            return changed;
        }

        public void SetDifficulty(int index, BotDifficulty difficulty) => bots[index].Difficulty = difficulty;

        public BotSettings Clone()
        {
            var copy = new BotSettings { CountsForLeaderboard = CountsForLeaderboard };
            foreach (var bot in bots)
                copy.bots.Add(new Bot(bot.Name, bot.Difficulty));
            return copy;
        }

        private static HashSet<string> TakenSet(IEnumerable<string> takenNames)
        {
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (takenNames == null)
                return taken;
            foreach (var name in takenNames) {
                if (!string.IsNullOrWhiteSpace(name))
                    taken.Add(name.Trim());
            }
            return taken;
        }

        private static string PickName(HashSet<string> taken, Func<string> nameSource)
        {
            if (nameSource != null) {
                for (int i = 0; i < RandomNameAttempts; i++) {
                    var name = nameSource();
                    if (!string.IsNullOrWhiteSpace(name) && !taken.Contains(name))
                        return name;
                }
            }

            for (int i = 1; ; i++) {
                var name = FallbackNamePrefix + i;
                if (!taken.Contains(name))
                    return name;
            }
        }
    }
}
