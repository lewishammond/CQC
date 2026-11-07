using System;
using System.Collections.Generic;

namespace CQC.Game.Simulation.Analysis
{
    /// <summary>What happened in a <see cref="SimEvent"/>. Stored as a number in run.json, so only add to the end.</summary>
    public enum SimEventType
    {
        MatchStarted,
        MatchEnded,
        /// <summary>A = victim, B = killer (-1 for none/suicide).</summary>
        Kill,
        /// <summary>A = victim, B = instigator, Value = hull damage, Text = source, Distance = between the ships.</summary>
        Damage,
        /// <summary>As <see cref="Damage"/>, absorbed by the shield.</summary>
        ShieldDamage,
        /// <summary>A = shooter.</summary>
        Shot,
        /// <summary>A = shooter, B = ship struck (-1 if not a ship), Value = damage.</summary>
        Hit,
        /// <summary>A = ship.</summary>
        Respawn,
        /// <summary>A = ship that left the arena.</summary>
        OutOfBounds,
        /// <summary>A = ship whose out-of-bounds countdown stopped.</summary>
        BackInBounds,
        /// <summary>A = carrier, Value = flag's team.</summary>
        FlagPickedUp,
        /// <summary>Value = flag's team.</summary>
        FlagDropped,
        /// <summary>Value = flag's team.</summary>
        FlagReturned,
        /// <summary>A = carrier, Value = scoring team.</summary>
        FlagCaptured,
        /// <summary>A = ship, Text = effect.</summary>
        PowerUp,
        /// <summary>A = ship, Text = "Brain:Action".</summary>
        ActionChanged,
        /// <summary>Text = message.</summary>
        LogError,
        /// <summary>Text = scorer name, Value = new total.</summary>
        Score,
        /// <summary>Text = message. Recorded from loading onwards (T = 0 before GO).</summary>
        LogWarning,
        /// <summary>King of the Hill: A = a ship of the new holder, B = a ship of the previous holder (-1), Value = hill index.</summary>
        HillCaptured,
        /// <summary>King of the Hill: rivals share the hill. B = a ship of the holder before, Value = hill index.</summary>
        HillContested,
        /// <summary>King of the Hill: the hill was scored out and closed. Value = hill index.</summary>
        HillMoved,
        /// <summary>King of the Hill: the hill emptied. Value = hill index.</summary>
        HillNeutral,
        /// <summary>King of the Hill: a hill finished its activation delay and scores. Value = hill index.</summary>
        HillLive
    }

    /// <summary>One thing that happened. A struct so recording a shot doesn't allocate; build with <see cref="Of"/>.</summary>
    [Serializable]
    public struct SimEvent
    {
        public float T;
        public SimEventType Type;
        /// <summary>Main ship id, or -1.</summary>
        public int A;
        /// <summary>Other ship id, or -1.</summary>
        public int B;
        public float X;
        public float Y;
        public float Value;
        /// <summary>Distance between A and B, or -1 when unknown.</summary>
        public float Distance;
        public string Text;

        public static SimEvent Of(float t, SimEventType type, int a = -1, int b = -1) =>
            new() { T = t, Type = type, A = a, B = b, Distance = -1f };
    }

    /// <summary>One ship at one moment (sampled a few times a second).</summary>
    [Serializable]
    public struct SimSample
    {
        public float T;
        public int Pilot;
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Heading;
        public float Health01;
        public bool Alive;
    }

    /// <summary>One combatant. <see cref="Id"/> is the game's ship id (ShipOwner).</summary>
    [Serializable]
    public sealed class SimPilot
    {
        public int Id;
        public string Name;
        /// <summary>0-based position in the match roster (camera slots first, then bots). Proxy for spawn slot.</summary>
        public int Slot;
        /// <summary>Flies a player's ship (seen through the split screen) under a bot pilot.</summary>
        public bool CameraSlot;
        /// <summary>0 Easy, 1 Normal, 2 Hard.</summary>
        public int Difficulty;
        /// <summary>0 none, 1 team A, 2 team B.</summary>
        public int Team;
        public string Ship;
    }

    [Serializable]
    public sealed class SimScore
    {
        public string Name;
        public int Team;
        public float Score;
    }

    public static class SimEndReason
    {
        public const string ScoreLimit = "ScoreLimit";
        public const string TimeLimit = "TimeLimit";
        public const string Timeout = "Timeout";
        public const string Failed = "Failed";
    }

    [Serializable]
    public sealed class SimRunInfo
    {
        public string Batch;
        public string Variant;
        public int VariantIndex;
        public int Repetition;
        public int Seed;
        public string Map;
        public string Mode;
        public bool TeamBased;
        /// <summary>"Flags" when the level has CTF flags, "Hill" in King of the Hill; empty otherwise.</summary>
        public string Objective;
        /// <summary>Most CTF flag bases seen during the match.</summary>
        public int FlagBases;
        /// <summary>Most King of the Hill hills seen during the match.</summary>
        public int HillZones;
        /// <summary>Kill, capture or hold-seconds limit; 0 when unlimited/unknown.</summary>
        public float ScoreLimit;
        public float TimeLimitSeconds;
        public float Speed;
        public string StartedUtc;
        public float WallSeconds;
        /// <summary>One of <see cref="SimEndReason"/>.</summary>
        public string EndReason;
        /// <summary>Game seconds from GO to the end.</summary>
        public float Duration;
        public string FailureMessage;
    }

    /// <summary>Everything recorded about one simulated match.</summary>
    [Serializable]
    public sealed class SimRun
    {
        public SimRunInfo Info = new();
        public float ArenaX;
        public float ArenaY;
        public float ArenaRadius;
        public List<SimPilot> Pilots = new();
        public List<SimEvent> Events = new();
        public List<SimSample> Samples = new();
        public List<SimScore> FinalScores = new();
        /// <summary>Highest final score's name; empty on a tie or no scores.</summary>
        public string Winner;
        public float FrameMsP99;
        public float FrameMsMax;

        public SimPilot FindPilot(int id)
        {
            foreach (var pilot in Pilots)
            {
                if (pilot.Id == id)
                    return pilot;
            }
            return null;
        }
    }
}
