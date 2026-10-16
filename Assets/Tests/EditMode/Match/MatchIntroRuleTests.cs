using System.Threading;
using CQC.Game.GameModes.Modes.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Match.Tests
{
    public sealed class MatchIntroRuleTests
    {
        private sealed class StubIntroAnimation : MatchIntroAnimation
        {
            public override Awaitable PlayAsync(IMatchIntroStage stage, CancellationToken cancellationToken)
                => Awaitable.NextFrameAsync(cancellationToken);
        }

        private StubIntroAnimation m_Animation;

        [TearDown]
        public void TearDown()
        {
            if (m_Animation != null)
                Object.DestroyImmediate(m_Animation);
        }

        private StubIntroAnimation CreateAnimation(bool replacesCard, bool replacesCountdown)
        {
            m_Animation = ScriptableObject.CreateInstance<StubIntroAnimation>();
            var so = new SerializedObject(m_Animation);
            so.FindProperty("replacesModeCard").boolValue = replacesCard;
            so.FindProperty("replacesCountdown").boolValue = replacesCountdown;
            so.ApplyModifiedPropertiesWithoutUndo();
            return m_Animation;
        }

        [Test]
        public void DefaultRule_PlaysEverythingWithThreeBeatCountdown()
        {
            var rule = new MatchIntroRule();

            Assert.That(rule.ShowShipTags, Is.True);
            Assert.That(rule.ShowModeCard, Is.True);
            Assert.That(rule.CountdownBeats, Is.EqualTo(3));
        }

        [Test]
        public void NoCountdown_HasZeroBeats()
        {
            var rule = new MatchIntroRule(true, true, hasCountdown: false, countdownSeconds: 5);

            Assert.That(rule.HasCountdown, Is.False);
            Assert.That(rule.CountdownBeats, Is.Zero);
        }

        [TestCase(1)]
        [TestCase(5)]
        public void Countdown_HasOneBeatPerSecond(int seconds)
        {
            var rule = new MatchIntroRule(true, true, true, seconds);

            Assert.That(rule.CountdownBeats, Is.EqualTo(seconds));
        }

        [Test]
        public void SpecialAnimationReplacingCountdown_SkipsDefaultCountdown()
        {
            var rule = new MatchIntroRule(true, true, true, 3, CreateAnimation(false, true));

            Assert.That(rule.CountdownBeats, Is.Zero);
            Assert.That(rule.ShowModeCard, Is.True);
        }

        [Test]
        public void SpecialAnimationReplacingCard_SkipsModeCardButKeepsCountdown()
        {
            var rule = new MatchIntroRule(true, true, true, 3, CreateAnimation(true, false));

            Assert.That(rule.ShowModeCard, Is.False);
            Assert.That(rule.CountdownBeats, Is.EqualTo(3));
        }
    }
}
