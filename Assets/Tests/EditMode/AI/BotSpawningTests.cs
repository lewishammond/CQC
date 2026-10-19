using System.Collections.Generic;
using CQC.Game.AI.Bots;
using CQC.Game.Loading;
using CQC.Game.ShipSpawner;
using CQC.Game.UI.Palette;
using Game.Player;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Tests
{
    public class BotSpawningTests
    {
        private sealed class FakeSpawner : IStartingSpawner
        {
            private readonly int slot;
            public FakeSpawner(int slot) => this.slot = slot;
            public bool CanSpawnNow() => true;
            public void SpawnShipStarting(GameObject ship) { }
            public bool IsStartingSpawnerForPlayer(IPlayer player) => player != null && player.PlayerID == slot;
            public bool IsStartingSpawnerForSlot(int s) => s == slot;
        }

        private readonly List<Object> cleanup = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in cleanup)
                Object.DestroyImmediate(obj);
            cleanup.Clear();
        }

        private BotDatabase NewDatabase()
        {
            var go = new GameObject("BotDatabase (test)");
            cleanup.Add(go);
            return go.AddComponent<BotDatabase>();
        }

        private T NewAsset<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            cleanup.Add(asset);
            return asset;
        }

        [Test]
        public void BotDatabase_SameNameIsSameBotAcrossMatches()
        {
            var database = NewDatabase();
            var first = database.GetOrCreate(new Bot("Viper", BotDifficulty.Easy), false);
            var again = database.GetOrCreate(new Bot("viper", BotDifficulty.Hard), true);

            Assert.AreSame(first, again);
            Assert.AreEqual(BotDatabase.FirstBotId, first.ParticipantId);
            Assert.AreEqual(BotDifficulty.Hard, again.Difficulty, "difficulty follows the latest Bot Setup");
            Assert.IsTrue(again.CountsForLeaderboard);
            Assert.IsTrue(again.IsBot);
        }

        [Test]
        public void BotDatabase_GivesNewBotsNewIdsAndColoursPlayersDontHave()
        {
            var database = NewDatabase();
            var taken = new List<Color> { Superficial35Palette.Blue, Superficial35Palette.Red };
            var a = database.GetOrCreate(new Bot("A", BotDifficulty.Normal), false, taken);
            var b = database.GetOrCreate(new Bot("B", BotDifficulty.Normal), false, taken);

            Assert.AreEqual(BotDatabase.FirstBotId + 1, b.ParticipantId);
            Assert.AreNotEqual(a.Color, b.Color);
            CollectionAssert.DoesNotContain(taken, a.Color);
            CollectionAssert.DoesNotContain(taken, b.Color);
        }

        [Test]
        public void BotDatabase_ReplacesAColourAPlayerHasTakenSince()
        {
            var database = NewDatabase();
            var bot = database.GetOrCreate(new Bot("A", BotDifficulty.Normal), false);
            var clash = bot.Color;

            database.GetOrCreate(new Bot("A", BotDifficulty.Normal), false, new List<Color> { clash });

            Assert.AreNotEqual(clash, bot.Color);
        }

        [Test]
        public void PickSpawner_PrefersTheSlotThenAnyFreeOne()
        {
            var spawners = new IStartingSpawner[] { new FakeSpawner(1), new FakeSpawner(2), new FakeSpawner(3) };
            var used = new HashSet<IStartingSpawner> { spawners[0] };

            Assert.AreSame(spawners[2], BotShipInstaller.PickSpawner(3, spawners, used));
            Assert.AreSame(spawners[1], BotShipInstaller.PickSpawner(7, spawners, used), "no slot 7: falls back to a free one");
            used.Add(spawners[1]);
            used.Add(spawners[2]);
            Assert.IsNull(BotShipInstaller.PickSpawner(4, spawners, used));
        }

        [Test]
        public void DifficultyTable_FallsBackToNormal()
        {
            var normal = NewAsset<BotDifficultyProfile>();
            var hard = NewAsset<BotDifficultyProfile>();
            var table = NewAsset<BotDifficultyTable>();
            table.Set(null, normal, hard);

            Assert.AreSame(hard, table.Get(BotDifficulty.Hard));
            Assert.AreSame(normal, table.Get(BotDifficulty.Easy), "missing Easy uses Normal");
        }

        [Test]
        public void DifficultyProfile_UsesFallbackShipWhenNoneListed()
        {
            var profile = NewAsset<BotDifficultyProfile>();
            Assert.IsNull(profile.PickShip(0, null));
        }

        [Test]
        public void ResolveParameters_DifficultyOverrideReplacesGraphDefault()
        {
            var brain = new BotBrainBuilder();
            brain.Parameter("FleeHealth", 0.3f);
            var compiled = brain.Build();
            cleanup.Add(compiled);
            var profile = NewAsset<BotDifficultyProfile>();
            profile.Set(compiled, BotSkill.Hard, new[] { new BrainParameterOverride { Name = "FleeHealth", Value = 0.1f } });

            var values = BotAgent.ResolveParameters(profile.Brain, profile.BrainOverrides);

            Assert.AreEqual(0.1f, values[compiled.FindParameter("FleeHealth")], 1e-5f);
        }
    }
}
