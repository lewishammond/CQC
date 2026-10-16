using CQC.Game.GameModes.Modes.Rules;
using NUnit.Framework;

namespace CQC.Game.Match.Tests
{
    public sealed class TimeLimitRuleStartTests
    {
        [Test]
        public void BeforeMatchStart_NoTimeElapsedAndNotExpired()
        {
            var rule = new TimeLimitRule();
            rule.Bind(null);

            Assert.That(rule.ElapsedSeconds, Is.Zero);
            Assert.That(rule.IsExpired, Is.False);
        }

        [Test]
        public void AfterUnbind_ClockStops()
        {
            var rule = new TimeLimitRule();
            rule.Bind(null);
            rule.OnMatchStarted(null);
            rule.Unbind(null);

            Assert.That(rule.ElapsedSeconds, Is.Zero);
        }

        [Test]
        public void RuleStore_NotifyMatchStarted_ThrowsWhenUnbound()
        {
            var store = new RuleStore();

            Assert.Throws<System.InvalidOperationException>(() => store.NotifyMatchStarted());
        }
    }
}
