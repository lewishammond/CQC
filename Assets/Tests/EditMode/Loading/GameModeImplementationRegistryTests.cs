using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Loading.Tests
{
    public sealed class GameModeImplementationRegistryTests
    {
        private sealed class TestImplementation : AbstractGameModeImplementation
        {
            protected override Awaitable PrepareGameMode_Internal() => Awaitable.EndOfFrameAsync();
            protected override IScoreboard CreateScoreboard() => new IntScoreboard<int>();
            protected override bool ShouldEndMatch_Internal() => false;
            protected override void TickGameMode_Internal() { }
        }

        private GameModeImplementationRegistry m_Registry;
        private GameModeDescription m_Mode;
        private TestImplementation m_ImplementationA;
        private TestImplementation m_ImplementationB;

        [SetUp]
        public void SetUp()
        {
            m_Registry = ScriptableObject.CreateInstance<GameModeImplementationRegistry>();
            m_Mode = ScriptableObject.CreateInstance<GameModeDescription>();
            m_ImplementationA = ScriptableObject.CreateInstance<TestImplementation>();
            m_ImplementationB = ScriptableObject.CreateInstance<TestImplementation>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Registry);
            Object.DestroyImmediate(m_Mode);
            Object.DestroyImmediate(m_ImplementationA);
            Object.DestroyImmediate(m_ImplementationB);
        }

        [Test]
        public void GetImplementation_ReturnsNull_WhenModeIsUnassigned()
        {
            Assert.That(m_Registry.GetImplementation(m_Mode), Is.Null);
        }

        [Test]
        public void SetImplementation_ReplacesExistingAssignment()
        {
            m_Registry.SetImplementation(m_Mode, m_ImplementationA);
            m_Registry.SetImplementation(m_Mode, m_ImplementationB);

            Assert.That(m_Registry.GetImplementation(m_Mode), Is.SameAs(m_ImplementationB));
        }

        [Test]
        public void SetImplementation_WithNull_RemovesAssignment()
        {
            m_Registry.SetImplementation(m_Mode, m_ImplementationA);
            m_Registry.SetImplementation(m_Mode, null);

            Assert.That(m_Registry.GetImplementation(m_Mode), Is.Null);
        }
    }
}
