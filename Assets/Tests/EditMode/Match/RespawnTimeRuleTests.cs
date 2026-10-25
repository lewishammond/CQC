using System.Collections.Generic;
using CQC.Game.GameModes.Modes.Rules;
using NUnit.Framework;

namespace CQC.Game.Match.Tests
{
    public sealed class RespawnTimeRuleTests
    {
        private static RuleSetting SettingOf(RespawnTimeRule rule)
        {
            var settings = new List<RuleSetting>();
            rule.GetSettings(settings);
            Assert.That(settings, Has.Count.EqualTo(1));
            return settings[0];
        }

        [Test]
        public void Default_IsThreeSeconds()
        {
            Assert.That(new RespawnTimeRule().RespawnSeconds, Is.EqualTo(3f));
        }

        [Test]
        public void Setting_StepsDownToInstant()
        {
            var rule = new RespawnTimeRule();
            var setting = SettingOf(rule);

            while (setting.StepBy(-1)) { }

            Assert.That(rule.RespawnSeconds, Is.Zero);
            Assert.That(setting.CanDecrease, Is.False);
        }

        [Test]
        public void Setting_NamesZeroAndIsNeverUnlimited()
        {
            var setting = SettingOf(new RespawnTimeRule());

            Assert.That(setting.ZeroLabel, Is.Not.Null);
            Assert.That(setting.AllowsUnlimited, Is.False);
        }

        [Test]
        public void Setting_ClampsToMax()
        {
            var rule = new RespawnTimeRule();
            SettingOf(rule).Value = 999f;

            Assert.That(rule.RespawnSeconds, Is.EqualTo(10f));
        }
    }
}
