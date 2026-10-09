using CQC.Game.Ship.Tuning;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    public class ShipFeelMacroTests
    {
        private ShipMovementProfile profile;

        [SetUp]
        public void SetUp() => profile = ScriptableObject.CreateInstance<ShipMovementProfile>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(profile);

        [Test]
        public void EveryMacro_ReadsBackWhatWasWritten([Values(0f, 0.25f, 0.5f, 0.9f, 1f)] float value)
        {
            foreach (ShipFeelMacros.Macro macro in ShipFeelMacros.All)
            {
                macro.Write(profile, value);
                Assert.That(macro.Read(profile), Is.EqualTo(value).Within(0.001f), macro.Name);
            }
        }

        [Test]
        public void Macros_DoNotDisturbEachOther()
        {
            var positions = new float[ShipFeelMacros.All.Count];
            for (int i = 0; i < positions.Length; i++)
            {
                positions[i] = 0.05f + 0.9f * i / positions.Length;
                ShipFeelMacros.All[i].Write(profile, positions[i]);
            }

            for (int i = 0; i < positions.Length; i++)
                Assert.That(ShipFeelMacros.All[i].Read(profile), Is.EqualTo(positions[i]).Within(0.001f), ShipFeelMacros.All[i].Name);
        }

        [Test]
        public void Speed_KeepsDriftProportional()
        {
            float driftRatio = profile.driftMaxSpeed / profile.topSpeed;

            ShipFeelMacros.All[0].Write(profile, 1f);

            Assert.That(profile.driftMaxSpeed / profile.topSpeed, Is.EqualTo(driftRatio).Within(0.001f));
        }

        [Test]
        public void Speed_ReadsAriesCruiseSpeedAtEightyPercent()
        {
            profile.topSpeed = 12f;

            Assert.That(ShipFeelMacros.All[0].Read(profile), Is.EqualTo(0.8f).Within(0.001f));
        }

        [Test]
        public void Acceleration_Braking_AndTurnAgility_CentreOnTheirPlayTestedValues()
        {
            Write("Acceleration", 0.5f);
            Write("Braking", 0.5f);
            Write("Turn Agility", 0.5f);

            Assert.That(profile.accelTime, Is.EqualTo(ShipFeelMacros.AccelTimeMid).Within(0.001f));
            Assert.That(profile.stopTime, Is.EqualTo(ShipFeelMacros.StopTimeMid).Within(0.001f));
            Assert.That(profile.turnSettleTime, Is.EqualTo(ShipFeelMacros.TurnSettleTimeMid).Within(0.001f));
            Assert.That(profile.maxTurnRate, Is.EqualTo(ShipFeelMacros.MaxTurnRateMid).Within(0.01f));
        }

        [Test]
        public void Acceleration_And_Braking_AreIndependent()
        {
            Write("Braking", 0.2f);
            float stopTime = profile.stopTime;

            Write("Acceleration", 0.9f);

            Assert.That(profile.stopTime, Is.EqualTo(stopTime));
        }

        private void Write(string name, float value)
        {
            foreach (ShipFeelMacros.Macro macro in ShipFeelMacros.All)
            {
                if (macro.Name == name)
                {
                    macro.Write(profile, value);
                    return;
                }
            }

            Assert.Fail($"No feel slider named {name}");
        }
    }
}
