using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Maps;
using CQC.Game.Localization;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Playlists
{
    /// <summary>Player-count rules shared by the menus, the playlist and match loading.</summary>
    [NoAutoStaticsCleanup] // s_Choices/s_Candidates are scratch buffers, cleared before each use.
    public static class PlaylistRules
    {
        private static readonly List<MapChoice> s_Choices = new();
        private static readonly List<MapVariant> s_Candidates = new();

        public static PlayerRange RangeOf(GameModeDescription mode)
            => mode != null ? new PlayerRange(mode.MinPlayers, mode.MaxPlayers) : PlayerRange.Empty;

        public static PlayerRange RangeOf(Map map)
            => map != null ? new PlayerRange(map.MinPlayers, map.MaxPlayers) : PlayerRange.Any;

        /// <summary>
        /// Player counts a mode can be played with on a map. For a random map (null) it covers every map Random can
        /// land on in this build, since the map is only rolled once the player count is known; empty when the mode has
        /// no unlocked map at all.
        /// </summary>
        public static PlayerRange RangeOf(GameModeDescription mode, Map map)
        {
            if (mode == null)
                return PlayerRange.Empty;
            var modeRange = RangeOf(mode);
            if (map != null)
                return modeRange.Intersect(RangeOf(map));

            var maps = PlayerRange.Empty;
            mode.GetMapChoices(s_Choices);
            foreach (var choice in s_Choices) {
                if (IsPickable(choice))
                    maps = maps.Encapsulate(modeRange.Intersect(RangeOf(choice.Map)));
            }
            s_Choices.Clear();
            return maps;
        }

        /// <summary>Whether <paramref name="map"/> shares a player count with <paramref name="allowed"/> under this mode.</summary>
        public static bool Fits(GameModeDescription mode, Map map, PlayerRange allowed)
            => RangeOf(mode).Intersect(RangeOf(map)).Overlaps(allowed);

        /// <summary>
        /// Whether <paramref name="mode"/> has any map, unlocked in this build, it can be played on within
        /// <paramref name="allowed"/>. Menus show modes without one locked.
        /// </summary>
        public static bool HasMapFitting(GameModeDescription mode, PlayerRange allowed)
        {
            if (mode == null || !RangeOf(mode).Overlaps(allowed))
                return false;

            mode.GetMapChoices(s_Choices);
            bool any = false;
            foreach (var choice in s_Choices) {
                if (IsPickable(choice) && Fits(mode, choice.Map, allowed)) {
                    any = true;
                    break;
                }
            }
            s_Choices.Clear();
            return any;
        }

        /// <summary>
        /// Rolls the map for a random entry: a map uniformly from those unlocked in this build that allow
        /// <paramref name="playerCount"/>, then one of its allowed variants. If none allow it, any unlocked map is used.
        /// Returns null when the mode has no unlocked map.
        /// </summary>
        public static MapVariant PickRandomMap(GameModeDescription mode, int playerCount, Random random)
        {
            if (mode == null)
                throw new ArgumentNullException(nameof(mode));
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            mode.GetMapChoices(s_Choices);
            var picked = Pick(mode, playerCount, random, true) ?? Pick(mode, playerCount, random, false);
            s_Choices.Clear();
            return picked;
        }

        /// <summary>Whether the mode has any map, unlocked in this build, to be played on at all.</summary>
        public static bool HasPlayableMap(GameModeDescription mode) => !RangeOf(mode, null).IsEmpty;

        /// <summary>
        /// Human player counts that can ready up under <paramref name="allowed"/>: at least one, at most its max. Bots
        /// make up any shortfall below its min.
        /// </summary>
        public static PlayerRange HumanRange(PlayerRange allowed)
            => allowed.IsEmpty ? PlayerRange.Empty : new PlayerRange(1, allowed.Max);

        /// <summary>
        /// Bot counts that, added to <paramref name="humans"/>, fit <paramref name="allowed"/>. Its min is the bots the
        /// match needs (0 unless short of players); empty when the humans alone don't fit.
        /// </summary>
        public static PlayerRange BotRange(PlayerRange allowed, int humans)
        {
            if (!HumanRange(allowed).Contains(humans))
                return PlayerRange.Empty;
            return new PlayerRange(Math.Max(0, allowed.Min - humans), allowed.Max - humans);
        }

        /// <summary><paramref name="bots"/> clamped to <see cref="BotRange"/>; 0 when the humans alone don't fit.</summary>
        public static int ClampBots(PlayerRange allowed, int humans, int bots)
        {
            var range = BotRange(allowed, humans);
            return range.IsEmpty ? 0 : Math.Clamp(bots, range.Min, range.Max);
        }

        /// <summary>Text for why a mode/map can't join the playlist, e.g. "Needs 2-4 players · Playlist: 1".</summary>
        public static string IncompatibleReason(PlayerRange needed, PlayerRange allowed)
            => TextTables.Ui("Playlist.IncompatibleReason", needed.ToDisplayString(), allowed.ToDisplayString());

        private static MapVariant Pick(GameModeDescription mode, int playerCount, Random random, bool requireFit)
        {
            s_Candidates.Clear();
            foreach (var choice in s_Choices) {
                if (!IsPickable(choice))
                    continue;
                if (requireFit && !RangeOf(mode).Intersect(RangeOf(choice.Map)).Contains(playerCount))
                    continue;
                s_Candidates.Add(choice.Variants[random.Next(choice.Variants.Count)]);
            }
            var picked = s_Candidates.Count > 0 ? s_Candidates[random.Next(s_Candidates.Count)] : null;
            s_Candidates.Clear();
            return picked;
        }

        private static bool IsPickable(MapChoice choice)
            => choice != null && choice.Map != null && choice.Variants.Count > 0 && choice.Map.IsAvailableInCurrentRelease;
    }
}
