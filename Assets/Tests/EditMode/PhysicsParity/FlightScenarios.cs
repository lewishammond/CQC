using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.Ship.Tests.PhysicsParity
{
    public static class FlightScenarios
    {
        public static IEnumerable<FlightScenario> Create(int steps)
        {
            int half = steps / 2;
            Vector2 diagonal = new Vector2(1f, 1f).normalized;

            yield return Build("thrust_forward", true, steps,
                step => Vector2.up,
                step => step < half ? Vector2.up : Vector2.zero);

            yield return Build("turn_and_stop", true, steps,
                step => step < steps / 3 ? Vector2.right : step < steps * 2 / 3 ? Vector2.down : Vector2.zero,
                step => Vector2.zero);

            yield return Build("strafe_fa_on", true, steps,
                step => Vector2.up,
                step => step < half ? Vector2.right : Vector2.zero);

            yield return Build("diagonal_fa_off", false, steps,
                step => step < half ? Vector2.left : Vector2.zero,
                step => step < half ? diagonal : Vector2.zero);

            yield return Build("circle", true, steps,
                step => Circle(step),
                step => Circle(step) * 0.8f);
        }

        private static Vector2 Circle(int step)
        {
            float angle = step * 0.04f;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private static FlightScenario Build(string name, bool flightAssist, int steps, System.Func<int, Vector2> rotation, System.Func<int, Vector2> move)
        {
            var scenario = new FlightScenario { name = name, flightAssist = flightAssist };
            for (int step = 0; step < steps; step++)
            {
                scenario.rotationInput.Add(rotation(step));
                scenario.moveInput.Add(move(step));
            }

            return scenario;
        }
    }
}
