using CQC.Game.AI.Ship.Implementations;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Ship.Tests
{
    /// <summary><see cref="ArriveTranslator"/>: how move intent becomes a clean stick.</summary>
    public sealed class ArriveTranslatorTests : PilotTestFixture
    {
        [Test]
        public void Translator_FarFromPoint_PushesStraightAtIt()
        {
            Target.At = new Vector2(0f, 50f);
            ShipPilot pilot = Pilot(Make<ChaseTarget>("Chase"), Make<ArriveTranslator>("Arrive"));

            Step(pilot, Target);

            Vector2 stick = pilot.Translated.Move;
            Assert.That(stick.magnitude, Is.GreaterThan(0.9f));
            Assert.That(Vector2.Angle(stick, Vector2.up), Is.LessThan(1f));
        }

        [Test]
        public void Translator_InsideArriveRadius_ReleasesStickSoAssistBrakes()
        {
            Target.At = new Vector2(0f, 3f); // Chase stops 6 m short
            ShipPilot pilot = Pilot(Make<ChaseTarget>("Chase"), Make<ArriveTranslator>("Arrive"));

            Step(pilot, Target);

            Assert.That(pilot.Translated.Move, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Translator_FastAndClose_EasesOffToStopInTime()
        {
            Target.At = new Vector2(9f, 0f); // 3 m left before the 6 m follow distance
            Self.Moving = new Vector2(10f, 0f);
            Self.Heading = -90f; // nose along +X
            ShipPilot pilot = Pilot(Make<ChaseTarget>("Chase"), Make<ArriveTranslator>("Arrive"));

            Step(pilot, Target);

            Assert.That(pilot.Translated.Move.x, Is.LessThan(0.5f), "should not keep pushing at full speed");
        }

        [Test]
        public void Translator_LeavesAimAndTriggerToTheAimTranslator()
        {
            ShipPilot pilot = FullPilot(Make<ChaseTarget>("Chase"), Make<FaceMoveIntent>("Face"),
                Make<AlwaysFire>("Fire"), Translators(Make<ArriveTranslator>("Arrive")));
            Target.At = new Vector2(30f, 0f);

            Step(pilot, Target);

            Assert.That(pilot.Translated.Move, Is.Not.EqualTo(Vector2.zero));
            Assert.That(pilot.Translated.Aim, Is.EqualTo(Vector2.zero));
            Assert.That(pilot.Translated.PrimaryFire, Is.False);
        }
    }
}
