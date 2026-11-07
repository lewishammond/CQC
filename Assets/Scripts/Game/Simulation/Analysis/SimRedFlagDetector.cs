using System;
using System.Collections.Generic;

namespace CQC.Game.Simulation.Analysis
{
    public enum SimFlagSeverity
    {
        /// <summary>Worth a look; may be fine.</summary>
        Info,
        /// <summary>Probably a design or tuning problem.</summary>
        Warning,
        /// <summary>Probably a bug.</summary>
        Bug
    }

    /// <summary>Something in a run that looks wrong, with the evidence to find it again.</summary>
    [Serializable]
    public sealed class SimFlag
    {
        public string Code;
        public SimFlagSeverity Severity;
        public string Message;
        /// <summary>Ship id, or -1 for the whole match.</summary>
        public int Pilot = -1;
        public string PilotName;
        /// <summary>Game seconds the problem starts and ends (both 0 for whole-match flags).</summary>
        public float From;
        public float To;
        public float X;
        public float Y;
    }

    public static class SimFlagCodes
    {
        public const string RunFailed = "RunFailed";
        public const string NeverEnded = "NeverEnded";
        public const string ObjectiveNeverScored = "ObjectiveNeverScored";
        public const string FlagNeverTaken = "FlagNeverTaken";
        public const string NoKills = "NoKills";
        public const string Dragged = "Dragged";
        public const string SlowFirstFight = "SlowFirstFight";
        public const string Stuck = "Stuck";
        public const string Circling = "Circling";
        public const string Thrashing = "Thrashing";
        public const string LockedDecision = "LockedDecision";
        public const string NeverFires = "NeverFires";
        public const string LongOutOfBounds = "LongOutOfBounds";
        public const string BadPosition = "BadPosition";
        public const string ConsoleErrors = "ConsoleErrors";
        public const string ConsoleWarnings = "ConsoleWarnings";
        public const string NoFlagBases = "NoFlagBases";
        public const string NoHillZones = "NoHillZones";
        public const string HillNeverHeld = "HillNeverHeld";
        public const string FrameSpike = "FrameSpike";
        public const string SpawnKills = "SpawnKills";
    }

    /// <summary>Looks through a run for signs of bugs (stuck or circling bots, objectives nobody scores, errors) and
    /// design problems (matches that drag, exposed spawns). Each check is a few lines so new ones are easy to add.</summary>
    public static class SimRedFlagDetector
    {
        public static List<SimFlag> Detect(SimRun run, SimRunMetrics metrics, SimThresholdValues limits)
        {
            var flags = new List<SimFlag>();
            var info = run.Info;
            float duration = info.Duration;

            if (info.EndReason == SimEndReason.Failed)
                flags.Add(Match(SimFlagCodes.RunFailed, SimFlagSeverity.Bug,
                    $"The run failed before finishing: {info.FailureMessage}"));
            if (info.EndReason == SimEndReason.Timeout)
                flags.Add(Match(SimFlagCodes.NeverEnded, SimFlagSeverity.Bug,
                    $"The match never ended by itself; stopped after {info.WallSeconds:0}s real time ({duration:0}s game time)."));

            if (info.Objective == "Flags")
            {
                metrics.TryGet(SimMetricKeys.FlagPickups, out float pickups);
                metrics.TryGet(SimMetricKeys.Captures, out float captures);
                if (info.FlagBases == 0)
                    flags.Add(Match(SimFlagCodes.NoFlagBases, SimFlagSeverity.Bug,
                        "The level has no flag bases, so no flags ever spawned. Add Flag Base markers to the level."));
                else if (pickups <= 0f)
                    flags.Add(Match(SimFlagCodes.FlagNeverTaken, SimFlagSeverity.Bug,
                        "Nobody ever picked up a flag. Bots may not find a route to the flags, or the flag AI layer isn't scoring."));
                else if (captures <= 0f)
                    flags.Add(Match(SimFlagCodes.ObjectiveNeverScored, SimFlagSeverity.Bug,
                        $"Flags were picked up {pickups:0} times but never captured. Check the route home and what carriers do (circling? dying?)."));
            }
            else if (info.Objective == "Hill")
            {
                bool everHeld = false;
                foreach (var e in run.Events)
                {
                    if (e.Type == SimEventType.HillCaptured)
                    {
                        everHeld = true;
                        break;
                    }
                }
                float bestScore = 0f;
                foreach (var score in run.FinalScores)
                    bestScore = Math.Max(bestScore, score.Score);
                if (info.HillZones == 0)
                    flags.Add(Match(SimFlagCodes.NoHillZones, SimFlagSeverity.Bug,
                        "The level has no hills, so nobody can score. Add hills (Objective Zone markers) with the Level Editor."));
                else if (!everHeld)
                    flags.Add(Match(SimFlagCodes.HillNeverHeld, SimFlagSeverity.Bug,
                        "Nobody ever held a hill. Bots may not reach the hills (route), the KOTH layer isn't winning, or the hill is always contested."));
                else if (bestScore <= 0f)
                    flags.Add(Match(SimFlagCodes.ObjectiveNeverScored, SimFlagSeverity.Bug,
                        "Hills were held but no score was recorded. Check ScoreOnHold and the HillHeld events."));
            }

            metrics.TryGet(SimMetricKeys.KillsPerMinute, out float kpm);
            if (kpm <= 0f && duration > 30f)
                flags.Add(Match(SimFlagCodes.NoKills, SimFlagSeverity.Warning,
                    "Nobody died all match. Damage too low, health too high, or bots avoid fights?"));

            if (info.EndReason == SimEndReason.TimeLimit && info.ScoreLimit > 0f)
            {
                float top = 0f;
                foreach (var score in run.FinalScores)
                    top = Math.Max(top, score.Score);
                if (top < info.ScoreLimit * limits.DraggedScoreFraction)
                    flags.Add(Match(SimFlagCodes.Dragged, SimFlagSeverity.Warning,
                        $"Ended on the clock with the top score {top:0} of a {info.ScoreLimit:0} limit: the match dragged."));
            }

            if (metrics.TryGet(SimMetricKeys.TimeToFirstFight, out float firstFight) && firstFight > limits.FirstFightSeconds)
                flags.Add(Match(SimFlagCodes.SlowFirstFight, SimFlagSeverity.Warning,
                    $"First damage between ships after {firstFight:0}s."));

            if (metrics.TryGet(SimMetricKeys.SpawnKillShare, out float spawnKills) && spawnKills > limits.SpawnKillShare)
                flags.Add(Match(SimFlagCodes.SpawnKills, SimFlagSeverity.Warning,
                    $"{spawnKills:P0} of deaths came within {limits.SpawnKillSeconds:0}s of spawning."));

            int errors = 0;
            SimEvent firstError = default;
            foreach (var e in run.Events)
            {
                if (e.Type != SimEventType.LogError)
                    continue;
                if (errors++ == 0)
                    firstError = e;
            }
            if (errors > 0)
            {
                var flag = Match(SimFlagCodes.ConsoleErrors, SimFlagSeverity.Bug,
                    $"{errors} console error(s)/exception(s). First at {firstError.T:0.0}s: {Trim(firstError.Text, 300)}");
                flag.From = flag.To = firstError.T;
                flags.Add(flag);
            }

            var warnings = new List<string>();
            int warningCount = 0;
            foreach (var e in run.Events)
            {
                if (e.Type != SimEventType.LogWarning)
                    continue;
                warningCount++;
                string first = FirstLine(e.Text, 200);
                if (warnings.Count < 5 && !warnings.Contains(first))
                    warnings.Add(first);
            }
            if (warningCount > 0)
                flags.Add(Match(SimFlagCodes.ConsoleWarnings, SimFlagSeverity.Info,
                    $"{warningCount} console warning(s). Distinct: " + string.Join(" | ", warnings)));

            if (run.FrameMsMax > limits.FrameSpikeMs)
                flags.Add(Match(SimFlagCodes.FrameSpike, SimFlagSeverity.Info,
                    $"Slowest frame {run.FrameMsMax:0}ms (99th percentile {run.FrameMsP99:0}ms). Profile if it repeats."));

            foreach (var pilot in run.Pilots)
            {
                var samples = SamplesOf(run, pilot.Id);
                DetectMovement(run, pilot, samples, limits, flags);
                DetectBadPositions(run, pilot, samples, limits, flags);
                DetectDecisions(run, pilot, limits, flags);
                DetectNeverFires(run, pilot, samples, limits, flags);
                DetectOutOfBounds(run, pilot, limits, flags);
            }

            return flags;
        }

        /// <summary>Stuck: barely moves for a whole window. Circling: moves fast but stays inside a small circle,
        /// looping, without fighting.</summary>
        private static void DetectMovement(SimRun run, SimPilot pilot, List<SimSample> samples, SimThresholdValues limits,
            List<SimFlag> flags)
        {
            if (run.ArenaRadius <= 0f || samples.Count < 4)
                return;
            float stuckRadius = limits.StuckRadiusFraction * run.ArenaRadius;
            float circleRadius = limits.CirclingRadiusFraction * run.ArenaRadius;
            float window = limits.MovementWindowSeconds;
            SimFlag stuck = null, circling = null;

            int start = 0;
            for (int end = 0; end < samples.Count; end++)
            {
                if (!samples[end].Alive)
                {
                    Close(stuck, flags, $"{pilot.Name} barely moved (within {stuckRadius:0.#} units)");
                    Close(circling, flags, $"{pilot.Name} flew in circles without fighting (within {circleRadius:0.#} units)");
                    stuck = circling = null;
                    start = end + 1;
                    continue;
                }
                while (samples[end].T - samples[start].T > window)
                    start++;
                if (samples[end].T - samples[start].T < window * 0.95f)
                    continue;

                Spread(samples, start, end, out float cx, out float cy, out float radius, out float path);
                float t0 = samples[start].T, t1 = samples[end].T;
                if (radius < stuckRadius)
                    stuck = Extend(stuck, SimFlagCodes.Stuck, SimFlagSeverity.Bug, pilot, t0, t1, cx, cy);
                else if (radius < circleRadius && path >= limits.CirclingMinLoops * 2f * MathF.PI * radius &&
                         (!limits.CirclingIgnoresFights || !Fought(run, pilot.Id, t0, t1)))
                    circling = Extend(circling, SimFlagCodes.Circling, SimFlagSeverity.Bug, pilot, t0, t1, cx, cy);
                else
                {
                    Close(stuck, flags, $"{pilot.Name} barely moved (within {stuckRadius:0.#} units)");
                    Close(circling, flags, $"{pilot.Name} flew in circles without fighting (within {circleRadius:0.#} units)");
                    stuck = circling = null;
                }
            }
            Close(stuck, flags, $"{pilot.Name} barely moved (within {stuckRadius:0.#} units)");
            Close(circling, flags, $"{pilot.Name} flew in circles without fighting (within {circleRadius:0.#} units)");
        }

        private static void DetectBadPositions(SimRun run, SimPilot pilot, List<SimSample> samples,
            SimThresholdValues limits, List<SimFlag> flags)
        {
            float limit = run.ArenaRadius * limits.BadPositionRadiusMultiple;
            foreach (var s in samples)
            {
                bool nan = float.IsNaN(s.X) || float.IsNaN(s.Y) || float.IsInfinity(s.X) || float.IsInfinity(s.Y);
                float dx = s.X - run.ArenaX, dy = s.Y - run.ArenaY;
                if (!nan && (run.ArenaRadius <= 0f || dx * dx + dy * dy <= limit * limit))
                    continue;
                flags.Add(new SimFlag
                {
                    Code = SimFlagCodes.BadPosition, Severity = SimFlagSeverity.Bug, Pilot = pilot.Id,
                    PilotName = pilot.Name, From = s.T, To = s.T, X = s.X, Y = s.Y,
                    Message = nan ? $"{pilot.Name}'s position became NaN/infinite."
                        : $"{pilot.Name} was {MathF.Sqrt(dx * dx + dy * dy):0} units from the centre (arena radius {run.ArenaRadius:0})."
                });
                return;
            }
        }

        private static void DetectDecisions(SimRun run, SimPilot pilot, SimThresholdValues limits, List<SimFlag> flags)
        {
            // Per brain: change times, and the current decision with its start.
            var changes = new Dictionary<string, List<float>>();
            var current = new Dictionary<string, (string action, float since)>();
            bool lockedFlagged = false;
            foreach (var e in run.Events)
            {
                if (e.A != pilot.Id)
                    continue;
                if (e.Type == SimEventType.Kill)
                {
                    current.Clear(); // a death resets what the bot was doing
                    continue;
                }
                if (e.Type != SimEventType.ActionChanged || string.IsNullOrEmpty(e.Text))
                    continue;
                int colon = e.Text.IndexOf(':');
                string brain = colon > 0 ? e.Text.Substring(0, colon) : "Brain";
                if (!changes.TryGetValue(brain, out var list))
                    changes[brain] = list = new List<float>();
                list.Add(e.T);
                if (current.TryGetValue(brain, out var held) && !lockedFlagged &&
                    e.T - held.since > limits.LockedDecisionSeconds && brain.IndexOf("Move", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    lockedFlagged = true;
                    flags.Add(new SimFlag
                    {
                        Code = SimFlagCodes.LockedDecision, Severity = SimFlagSeverity.Info, Pilot = pilot.Id,
                        PilotName = pilot.Name, From = held.since, To = e.T,
                        Message = $"{pilot.Name} kept '{held.action}' for {e.T - held.since:0}s."
                    });
                }
                current[brain] = (e.Text, e.T);
            }

            var ignored = (limits.ThrashIgnoredBrains ?? string.Empty).Split(',');
            foreach (var pair in changes)
            {
                if (Matches(pair.Key, ignored))
                    continue;
                var times = pair.Value;
                int worst = 0;
                float worstAt = 0f;
                for (int i = 0, j = 0; i < times.Count; i++)
                {
                    while (times[i] - times[j] > 2f)
                        j++;
                    if (i - j + 1 > worst)
                    {
                        worst = i - j + 1;
                        worstAt = times[j];
                    }
                }
                if (worst > limits.ThrashChangesPer2Seconds)
                    flags.Add(new SimFlag
                    {
                        Code = SimFlagCodes.Thrashing, Severity = SimFlagSeverity.Warning, Pilot = pilot.Id,
                        PilotName = pilot.Name, From = worstAt, To = worstAt + 2f,
                        Message = $"{pilot.Name}'s {pair.Key} brain changed its mind {worst} times in 2s (flip-flopping)."
                    });
            }
        }

        private static void DetectNeverFires(SimRun run, SimPilot pilot, List<SimSample> samples,
            SimThresholdValues limits, List<SimFlag> flags)
        {
            foreach (var e in run.Events)
            {
                if (e.Type == SimEventType.Shot && e.A == pilot.Id)
                    return;
            }
            float alive = 0f;
            for (int i = 1; i < samples.Count; i++)
            {
                if (samples[i].Alive && samples[i - 1].Alive)
                    alive += samples[i].T - samples[i - 1].T;
            }
            if (alive >= limits.NeverFiresAfterSeconds)
                flags.Add(new SimFlag
                {
                    Code = SimFlagCodes.NeverFires, Severity = SimFlagSeverity.Bug, Pilot = pilot.Id,
                    PilotName = pilot.Name, From = 0f, To = run.Info.Duration,
                    Message = $"{pilot.Name} never fired in {alive:0}s alive."
                });
        }

        private static void DetectOutOfBounds(SimRun run, SimPilot pilot, SimThresholdValues limits, List<SimFlag> flags)
        {
            float leftAt = -1f;
            foreach (var e in run.Events)
            {
                if (e.A != pilot.Id)
                    continue;
                if (e.Type == SimEventType.OutOfBounds)
                    leftAt = e.T;
                else if ((e.Type == SimEventType.BackInBounds || e.Type == SimEventType.Kill) && leftAt >= 0f)
                {
                    if (e.T - leftAt > limits.LongOutOfBoundsSeconds)
                    {
                        flags.Add(new SimFlag
                        {
                            Code = SimFlagCodes.LongOutOfBounds, Severity = SimFlagSeverity.Warning, Pilot = pilot.Id,
                            PilotName = pilot.Name, From = leftAt, To = e.T, X = e.X, Y = e.Y,
                            Message = $"{pilot.Name} stayed out of bounds for {e.T - leftAt:0}s."
                        });
                        return;
                    }
                    leftAt = -1f;
                }
            }
        }

        public static List<SimSample> SamplesOf(SimRun run, int pilot)
        {
            var list = new List<SimSample>();
            foreach (var s in run.Samples)
            {
                if (s.Pilot == pilot)
                    list.Add(s);
            }
            return list;
        }

        /// <summary>Centre, radius (largest distance from the centre) and path length of samples [start, end].</summary>
        public static void Spread(List<SimSample> samples, int start, int end, out float cx, out float cy,
            out float radius, out float path)
        {
            cx = cy = 0f;
            for (int i = start; i <= end; i++)
            {
                cx += samples[i].X;
                cy += samples[i].Y;
            }
            int count = end - start + 1;
            cx /= count;
            cy /= count;
            radius = 0f;
            path = 0f;
            for (int i = start; i <= end; i++)
            {
                float dx = samples[i].X - cx, dy = samples[i].Y - cy;
                radius = MathF.Max(radius, MathF.Sqrt(dx * dx + dy * dy));
                if (i > start)
                {
                    float sx = samples[i].X - samples[i - 1].X, sy = samples[i].Y - samples[i - 1].Y;
                    path += MathF.Sqrt(sx * sx + sy * sy);
                }
            }
        }

        private static bool Fought(SimRun run, int pilot, float from, float to)
        {
            foreach (var e in run.Events)
            {
                if (e.T < from || e.T > to)
                    continue;
                if ((e.Type == SimEventType.Damage || e.Type == SimEventType.ShieldDamage || e.Type == SimEventType.Shot) &&
                    (e.A == pilot || e.B == pilot))
                    return true;
            }
            return false;
        }

        private static SimFlag Extend(SimFlag open, string code, SimFlagSeverity severity, SimPilot pilot, float from,
            float to, float x, float y)
        {
            if (open != null)
            {
                open.To = to;
                return open;
            }
            return new SimFlag
            {
                Code = code, Severity = severity, Pilot = pilot.Id, PilotName = pilot.Name, From = from, To = to,
                X = x, Y = y
            };
        }

        private static void Close(SimFlag open, List<SimFlag> flags, string message)
        {
            if (open == null)
                return;
            open.Message = $"{message} from {open.From:0}s to {open.To:0}s, around ({open.X:0}, {open.Y:0}).";
            flags.Add(open);
        }

        private static bool Matches(string name, string[] parts)
        {
            foreach (var part in parts)
            {
                string trimmed = part.Trim();
                if (trimmed.Length > 0 && name.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static SimFlag Match(string code, SimFlagSeverity severity, string message) =>
            new() { Code = code, Severity = severity, Message = message };

        private static string FirstLine(string text, int max)
        {
            text ??= string.Empty;
            int newline = text.IndexOf('\n');
            return Trim(newline >= 0 ? text.Substring(0, newline) : text, max);
        }

        private static string Trim(string text, int max) =>
            string.IsNullOrEmpty(text) || text.Length <= max ? text : text.Substring(0, max) + "…";
    }
}
