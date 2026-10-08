using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CQC.Game.Physics;
using CQC.Game.Ship.Tuning;
using NUnit.Framework;
using Unity.U2D.Physics;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    /// <summary>
    /// The real Aries prefab in the physics world flies every scenario exactly as the offline simulator predicts.
    /// This is what lets the inspector graphs be trusted: if they drift apart, the runtime path is broken.
    /// </summary>
    public class ShipFlightSimParityTests
    {
        private const string k_ShipPrefabPath = "Assets/Prefabs/Ships/Ship-Aries.prefab";
        private const float k_PositionTolerance = 0.05f;
        private const float k_SpeedTolerance = 0.05f;
        private const float k_HeadingTolerance = 1f;

        private GameObject m_Ship;

        private static IEnumerable<ShipScenarioKind> Scenarios => ShipFlightScenarios.All.Where(s => !s.RequiresWorld).Select(s => s.Kind);

        [TearDown]
        public void TearDown()
        {
            if (m_Ship != null)
                Object.DestroyImmediate(m_Ship);
        }

        [TestCaseSource(nameof(Scenarios))]
        public void RealShip_MatchesSimulatedFlight(ShipScenarioKind kind)
        {
            ShipFlightScenario scenario = ShipFlightScenarios.Get(kind);
            float dt = Time.fixedDeltaTime;

            m_Ship = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(k_ShipPrefabPath));
            var movement = m_Ship.GetComponent<ShipMovement>();
            typeof(ShipMovement).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(movement, null);
            PhysicsBody body = m_Ship.GetComponent<PhysicsPose>().body;
            Vector2 origin = ShipMovement.WorldCenterOfMass(body);

            List<ShipFlightSample> expected = ShipFlightSimulator.Run(movement.MovementProfile, scenario, dt);
            for (int i = 0; i < expected.Count; i++)
            {
                ShipFlightStep step = scenario.StepAt(i * dt);
                movement.SetFlightAssist(step.flightAssist);
                movement.UpdateMovement(step.aim, step.move, step.boost);
                PhysicsStepper2D.Step(dt);

                string label = $"{kind} step {i} (t={expected[i].time:0.00}s)";
                Assert.That(Vector2.Distance(ShipMovement.WorldCenterOfMass(body) - origin, expected[i].position), Is.LessThan(k_PositionTolerance), label + " position");
                Assert.That(Mathf.Abs(body.linearVelocity.magnitude - expected[i].Speed), Is.LessThan(k_SpeedTolerance), label + " speed");
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(body.rotation.degrees, expected[i].heading)), Is.LessThan(k_HeadingTolerance), label + " heading");
            }
        }
    }
}
