using System;
using System.Collections.Generic;

namespace CQC.Game.Simulation.Analysis
{
    [Serializable]
    public struct SimMetric
    {
        public string Key;
        public float Value;
    }

    [Serializable]
    public sealed class SimPilotStats
    {
        public int Id;
        public string Name;
        public int Slot;
        public string Ship;
        public int Difficulty;
        public int Team;
        public bool CameraSlot;
        public float Score;
        public bool Won;
        public int Kills;
        public int Deaths;
        public int SpawnKilled;
        public float DamageDealt;
        public float DamageTaken;
        public int Shots;
        public int Hits;
        public int PowerUps;
        public int FlagPickups;
        public int Captures;
        public float LongestDowntime;
    }

    /// <summary>The numbers worked out from one <see cref="SimRun"/>. Metrics that don't apply (e.g. CTF ones in
    /// Deathmatch) are left out rather than zeroed so they don't skew averages.</summary>
    [Serializable]
    public sealed class SimRunMetrics
    {
        public List<SimMetric> Values = new();
        public List<SimPilotStats> Pilots = new();
        public int HeatmapCells;
        public float[] Occupancy;
        public float[] Fights;
        public float[] Deaths;
        public List<SimFlag> Flags = new();

        public void Set(string key, float value) => Values.Add(new SimMetric { Key = key, Value = value });

        public bool TryGet(string key, out float value)
        {
            foreach (var metric in Values)
            {
                if (metric.Key == key)
                {
                    value = metric.Value;
                    return true;
                }
            }
            value = 0f;
            return false;
        }
    }

    /// <summary>Works out <see cref="SimRunMetrics"/> from a recorded run. Pure maths; no Unity.</summary>
    public static class SimRunAnalyzer
    {
        public static SimRunMetrics Analyze(SimRun run, SimThresholdValues limits)
        {
            limits ??= new SimThresholdValues();
            var metrics = new SimRunMetrics();
            float duration = Math.Max(run.Info.Duration, 0.001f);
            float minutes = duration / 60f;

            var stats = BuildPilotStats(run, limits);
            metrics.Pilots = stats;

            int kills = 0, outOfBounds = 0, powerUps = 0, shots = 0, shipHits = 0, pickups = 0, captures = 0;
            float firstFight = -1f, firstPickup = -1f, firstCapture = -1f, distanceSum = 0f;
            int distanceCount = 0;
            int firstBloodKiller = -1;
            var fightTimes = new List<float>();
            foreach (var e in run.Events)
            {
                switch (e.Type)
                {
                    case SimEventType.Kill:
                        kills++;
                        if (firstBloodKiller < 0 && e.B >= 0 && e.B != e.A)
                            firstBloodKiller = e.B;
                        break;
                    case SimEventType.Damage:
                    case SimEventType.ShieldDamage:
                        if (e.B >= 0 && e.B != e.A)
                        {
                            if (firstFight < 0f)
                                firstFight = e.T;
                            fightTimes.Add(e.T);
                            if (e.Distance >= 0f)
                            {
                                distanceSum += e.Distance;
                                distanceCount++;
                            }
                        }
                        break;
                    case SimEventType.OutOfBounds: outOfBounds++; break;
                    case SimEventType.PowerUp: powerUps++; break;
                    case SimEventType.Shot: shots++; break;
                    case SimEventType.Hit: if (e.B >= 0 && e.B != e.A) shipHits++; break;
                    case SimEventType.FlagPickedUp:
                        pickups++;
                        if (firstPickup < 0f) firstPickup = e.T;
                        break;
                    case SimEventType.FlagCaptured:
                        captures++;
                        if (firstCapture < 0f) firstCapture = e.T;
                        break;
                }
            }

            // ---- Pacing ----
            metrics.Set(SimMetricKeys.Duration, duration);
            metrics.Set(SimMetricKeys.EndedOnScore, run.Info.EndReason == SimEndReason.ScoreLimit ? 1f : 0f);
            metrics.Set(SimMetricKeys.KillsPerMinute, kills / minutes);
            metrics.Set(SimMetricKeys.TimeToFirstFight, firstFight >= 0f ? firstFight : duration);
            metrics.Set(SimMetricKeys.FightTimeShare, CoveredTime(fightTimes, limits.FightWindowSeconds, duration) / duration);
            float downtimeSum = 0f;
            foreach (var pilot in stats)
                downtimeSum += pilot.LongestDowntime;
            if (stats.Count > 0)
                metrics.Set(SimMetricKeys.LongestDowntime, downtimeSum / stats.Count);
            ScoreRace(run, out int leadChanges, out bool winnerTrailed);
            metrics.Set(SimMetricKeys.LeadChanges, leadChanges);
            metrics.Set(SimMetricKeys.Comeback, winnerTrailed ? 1f : 0f);
            metrics.Set(SimMetricKeys.FinalMargin, FinalMargin(run));
            if (kills > 0 && !run.Info.TeamBased && stats.Count > 1)
            {
                int least = int.MaxValue;
                foreach (var pilot in stats)
                    least = Math.Min(least, pilot.Kills);
                metrics.Set(SimMetricKeys.MinKillShare, least / (float)kills * stats.Count);
            }

            // ---- Map ----
            BuildHeatmaps(run, limits, metrics);
            int deaths = 0, spawnKills = 0;
            foreach (var pilot in stats)
            {
                deaths += pilot.Deaths;
                spawnKills += pilot.SpawnKilled;
            }
            if (deaths > 0)
                metrics.Set(SimMetricKeys.SpawnKillShare, spawnKills / (float)deaths);
            if (distanceCount > 0 && run.ArenaRadius > 0f)
                metrics.Set(SimMetricKeys.EngagementDistance, distanceSum / distanceCount / run.ArenaRadius);
            metrics.Set(SimMetricKeys.OutOfBoundsPerMinute, outOfBounds / minutes);

            // ---- Balance ----
            if (firstBloodKiller >= 0)
            {
                var killer = stats.Find(p => p.Id == firstBloodKiller);
                if (killer != null && !string.IsNullOrEmpty(run.Winner))
                    metrics.Set(SimMetricKeys.FirstBloodWins, killer.Won ? 1f : 0f);
            }
            if (shots > 0)
                metrics.Set(SimMetricKeys.Accuracy, shipHits / (float)shots);
            metrics.Set(SimMetricKeys.PowerUpsPerMinute, powerUps / minutes);

            // ---- Objective ----
            if (run.Info.Objective == "Flags")
            {
                metrics.Set(SimMetricKeys.FlagPickups, pickups);
                metrics.Set(SimMetricKeys.Captures, captures);
                metrics.Set(SimMetricKeys.TimeToFirstPickup, firstPickup >= 0f ? firstPickup : duration);
                metrics.Set(SimMetricKeys.TimeToFirstCapture, firstCapture >= 0f ? firstCapture : duration);
            }
            else if (run.Info.Objective == "Hill")
            {
                HillTimeline(run, duration, out float live, out float held, out float contested, out float firstHold, out int visited);
                metrics.Set(SimMetricKeys.HillHoldShare, live > 0f ? held / live : 0f);
                metrics.Set(SimMetricKeys.HillContestedShare, live > 0f ? contested / live : 0f);
                metrics.Set(SimMetricKeys.TimeToFirstHold, firstHold >= 0f ? firstHold : duration);
                metrics.Set(SimMetricKeys.HillsVisited, visited);
            }

            metrics.Flags = SimRedFlagDetector.Detect(run, metrics, limits);
            return metrics;
        }

        /// <summary>
        /// Walks the King of the Hill events: seconds a hill was live (from Live, or the first hold/contest, to Moved or
        /// the end), how much of that it was held alone or contested, the first hold, and how many hills went live.
        /// </summary>
        public static void HillTimeline(SimRun run, float duration, out float live, out float held, out float contested,
            out float firstHold, out int visited)
        {
            float liveSum = 0f, heldSum = 0f, contestedSum = 0f;
            firstHold = -1f;
            var hills = new HashSet<int>();
            bool isLive = false;
            int state = 0; // 0 empty, 1 held, 2 contested
            float since = 0f;

            void Close(float t)
            {
                float span = Math.Max(0f, t - since);
                if (isLive)
                    liveSum += span;
                if (state == 1)
                    heldSum += span;
                else if (state == 2)
                    contestedSum += span;
                since = t;
            }

            foreach (var e in run.Events)
            {
                switch (e.Type)
                {
                    case SimEventType.HillLive:
                        Close(e.T);
                        isLive = true;
                        state = 0;
                        hills.Add((int)e.Value);
                        break;
                    case SimEventType.HillCaptured:
                    case SimEventType.HillContested:
                        Close(e.T);
                        if (!isLive)
                            hills.Add((int)e.Value);
                        isLive = true;
                        state = e.Type == SimEventType.HillCaptured ? 1 : 2;
                        if (state == 1 && firstHold < 0f)
                            firstHold = e.T;
                        break;
                    case SimEventType.HillNeutral:
                        Close(e.T);
                        state = 0;
                        break;
                    case SimEventType.HillMoved:
                        Close(e.T);
                        isLive = false;
                        state = 0;
                        break;
                }
            }
            Close(Math.Max(duration, since));
            visited = hills.Count;
            live = liveSum;
            held = heldSum;
            contested = contestedSum;
        }

        private static List<SimPilotStats> BuildPilotStats(SimRun run, SimThresholdValues limits)
        {
            var stats = new List<SimPilotStats>();
            var byId = new Dictionary<int, SimPilotStats>();
            var lastSpawn = new Dictionary<int, float>();
            var lastInvolved = new Dictionary<int, float>();
            foreach (var pilot in run.Pilots)
            {
                var s = new SimPilotStats
                {
                    Id = pilot.Id, Name = pilot.Name, Slot = pilot.Slot, Ship = pilot.Ship,
                    Difficulty = pilot.Difficulty, Team = pilot.Team, CameraSlot = pilot.CameraSlot
                };
                stats.Add(s);
                byId[pilot.Id] = s;
                lastSpawn[pilot.Id] = 0f;
                lastInvolved[pilot.Id] = 0f;
            }

            void Involve(int id, float t)
            {
                if (!byId.TryGetValue(id, out var s))
                    return;
                s.LongestDowntime = Math.Max(s.LongestDowntime, t - lastInvolved[id]);
                lastInvolved[id] = t;
            }

            foreach (var e in run.Events)
            {
                byId.TryGetValue(e.A, out var a);
                byId.TryGetValue(e.B, out var b);
                switch (e.Type)
                {
                    case SimEventType.Kill:
                        if (a != null)
                        {
                            a.Deaths++;
                            if (e.T - lastSpawn[e.A] <= limits.SpawnKillSeconds)
                                a.SpawnKilled++;
                        }
                        if (b != null && e.B != e.A)
                            b.Kills++;
                        break;
                    case SimEventType.Damage:
                    case SimEventType.ShieldDamage:
                        if (e.B == e.A || e.B < 0)
                            break;
                        if (a != null) a.DamageTaken += e.Value;
                        if (b != null) b.DamageDealt += e.Value;
                        Involve(e.A, e.T);
                        Involve(e.B, e.T);
                        break;
                    case SimEventType.Respawn:
                        if (a != null)
                            lastSpawn[e.A] = e.T;
                        break;
                    case SimEventType.Shot: if (a != null) a.Shots++; break;
                    case SimEventType.Hit: if (a != null && e.B >= 0 && e.B != e.A) a.Hits++; break;
                    case SimEventType.PowerUp: if (a != null) a.PowerUps++; break;
                    case SimEventType.FlagPickedUp: if (a != null) a.FlagPickups++; break;
                    case SimEventType.FlagCaptured: if (a != null) a.Captures++; break;
                }
            }

            float end = run.Info.Duration;
            foreach (var s in stats)
            {
                s.LongestDowntime = Math.Max(s.LongestDowntime, end - lastInvolved[s.Id]);
                s.Score = ScoreOf(run, s);
                s.Won = IsWinner(run, s);
            }
            return stats;
        }

        private static float ScoreOf(SimRun run, SimPilotStats pilot)
        {
            foreach (var score in run.FinalScores)
            {
                if (score.Name == pilot.Name)
                    return score.Score;
            }
            if (pilot.Team != 0)
            {
                foreach (var score in run.FinalScores)
                {
                    if (score.Team == pilot.Team)
                        return score.Score;
                }
            }
            return 0f;
        }

        private static bool IsWinner(SimRun run, SimPilotStats pilot)
        {
            if (string.IsNullOrEmpty(run.Winner))
                return false;
            if (pilot.Name == run.Winner)
                return true;
            foreach (var score in run.FinalScores)
            {
                if (score.Name == run.Winner)
                    return score.Team != 0 && score.Team == pilot.Team;
            }
            return false;
        }

        /// <summary>Lead changes (a different sole leader) and whether the eventual winner was ever behind.</summary>
        public static void ScoreRace(SimRun run, out int leadChanges, out bool winnerTrailed)
        {
            leadChanges = 0;
            winnerTrailed = false;
            var scores = new Dictionary<string, float>();
            string leader = null;
            foreach (var e in run.Events)
            {
                if (e.Type != SimEventType.Score || string.IsNullOrEmpty(e.Text))
                    continue;
                scores[e.Text] = e.Value;

                string best = null;
                float bestScore = float.MinValue;
                bool tie = false;
                foreach (var pair in scores)
                {
                    if (pair.Value > bestScore)
                    {
                        best = pair.Key;
                        bestScore = pair.Value;
                        tie = false;
                    }
                    else if (pair.Value == bestScore)
                        tie = true;
                }
                if (!tie && best != null && bestScore > 0f && best != leader)
                {
                    if (leader != null)
                        leadChanges++;
                    leader = best;
                }

                if (!string.IsNullOrEmpty(run.Winner))
                {
                    scores.TryGetValue(run.Winner, out float winnerScore);
                    if (bestScore > winnerScore)
                        winnerTrailed = true;
                }
            }
        }

        /// <summary>(top − second) / top of the final scores: 0 = dead heat, 1 = only one scorer.</summary>
        public static float FinalMargin(SimRun run)
        {
            float top = 0f, second = 0f;
            foreach (var score in run.FinalScores)
            {
                if (score.Score > top)
                {
                    second = top;
                    top = score.Score;
                }
                else if (score.Score > second)
                    second = score.Score;
            }
            return top > 0f ? (top - second) / top : 0f;
        }

        /// <summary>Total length of the union of [t, t + window] over <paramref name="times"/> (sorted or not), clipped to the match.</summary>
        public static float CoveredTime(List<float> times, float window, float duration)
        {
            if (times.Count == 0)
                return 0f;
            times.Sort();
            float covered = 0f, start = times[0], end = times[0] + window;
            for (int i = 1; i < times.Count; i++)
            {
                if (times[i] <= end)
                {
                    end = Math.Max(end, times[i] + window);
                    continue;
                }
                covered += Math.Min(end, duration) - start;
                start = times[i];
                end = times[i] + window;
            }
            covered += Math.Min(end, duration) - start;
            return Math.Min(covered, duration);
        }

        private static void BuildHeatmaps(SimRun run, SimThresholdValues limits, SimRunMetrics metrics)
        {
            int n = Math.Max(4, limits.HeatmapCells);
            metrics.HeatmapCells = n;
            metrics.Occupancy = new float[n * n];
            metrics.Fights = new float[n * n];
            metrics.Deaths = new float[n * n];
            if (run.ArenaRadius <= 0f)
                return;

            foreach (var sample in run.Samples)
            {
                if (sample.Alive && SimHeatmap.TryCell(run, n, sample.X, sample.Y, out int cell))
                    metrics.Occupancy[cell]++;
            }
            foreach (var e in run.Events)
            {
                if (!SimHeatmap.TryCell(run, n, e.X, e.Y, out int cell))
                    continue;
                if ((e.Type == SimEventType.Damage || e.Type == SimEventType.ShieldDamage) && e.B >= 0 && e.B != e.A)
                    metrics.Fights[cell]++;
                else if (e.Type == SimEventType.Kill)
                    metrics.Deaths[cell]++;
            }

            int inside = 0, unvisited = 0;
            var fightCells = new List<float>();
            float fightTotal = 0f;
            for (int i = 0; i < n * n; i++)
            {
                if (!SimHeatmap.CellInsideArena(n, i))
                    continue;
                inside++;
                if (metrics.Occupancy[i] <= 0f)
                    unvisited++;
                fightCells.Add(metrics.Fights[i]);
                fightTotal += metrics.Fights[i];
            }
            if (inside > 0)
                metrics.Set(SimMetricKeys.UnvisitedShare, unvisited / (float)inside);
            if (fightTotal > 0f)
            {
                fightCells.Sort((x, y) => y.CompareTo(x));
                int top = Math.Max(1, fightCells.Count / 10);
                float topSum = 0f;
                for (int i = 0; i < top; i++)
                    topSum += fightCells[i];
                metrics.Set(SimMetricKeys.FightConcentration, topSum / fightTotal);
            }
        }
    }

    /// <summary>Square grid over the arena's bounding box, row 0 at the bottom (−Y).</summary>
    public static class SimHeatmap
    {
        public static bool TryCell(SimRun run, int n, float x, float y, out int cell)
        {
            float size = run.ArenaRadius * 2f;
            int cx = (int)Math.Floor((x - (run.ArenaX - run.ArenaRadius)) / size * n);
            int cy = (int)Math.Floor((y - (run.ArenaY - run.ArenaRadius)) / size * n);
            cell = cy * n + cx;
            return cx >= 0 && cy >= 0 && cx < n && cy < n;
        }

        public static bool CellInsideArena(int n, int cell)
        {
            float u = (cell % n + 0.5f) / n * 2f - 1f;
            float v = (cell / n + 0.5f) / n * 2f - 1f;
            return u * u + v * v <= 1f;
        }
    }
}
