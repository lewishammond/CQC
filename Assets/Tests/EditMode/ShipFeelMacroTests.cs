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
        public void Speed_KeepsDashAndDriftProportional()
        {
            float dashRatio = profile.dashSpeed / profile.topSpeed;
            float driftRatio = profile.driftMaxSpeed / profile.topSpeed;

            ShipFeelMacros.All[0].Write(profile, 1f);

            Assert.That(profile.dashSpeed / profile.topSpeed, Is.EqualTo(dashRatio).Within(0.001f));
            Assert.That(profile.driftMaxSpeed / profile.topSpeed, Is.EqualTo(driftRatio).Within(0.001f));
        }
    }
}
