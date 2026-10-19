using System;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Tests
{
    public class AimSolverTests
    {
        [Test]
        public void StationaryTarget_AimsStraightAtIt()
        {
            bool hit = AimSolver.TryIntercept(Vector2.zero, Vector2.zero, 20f, new Vector2(10f, 0f), Vector2.zero, 5f,
                out var aim, out float time);

            Assert.IsTrue(hit);
            Assert.AreEqual(10f, aim.x, 1e-4f);
            Assert.AreEqual(0.5f, time, 1e-4f);
        }

        [Test]
        public void MovingTarget_ProjectileMeetsIt()
        {
            var targetPosition = new Vector2(20f, 0f);
            var targetVelocity = new Vector2(0f, 8f);
            const float speed = 30f;

            Assert.IsTrue(AimSolver.TryIntercept(Vector2.zero, Vector2.zero, speed, targetPosition, targetVelocity, 5f,
                out var aim, out float time));

            var projectileAt = aim.normalized * speed * time;
            var targetAt = targetPosition + targetVelocity * time;
            Assert.Less(Vector2.Distance(projectileAt, targetAt), 0.01f);
        }

        [Test]
        public void InheritedVelocity_IsAccountedFor()
        {
            var shooterVelocity = new Vector2(0f, 10f);
            var targetPosition = new Vector2(25f, 0f);
            const float speed = 30f;

            Assert.IsTrue(AimSolver.TryIntercept(Vector2.zero, shooterVelocity, speed, targetPosition, Vector2.zero, 5f,
                out var aim, out float time));

            var projectileAt = (aim.normalized * speed + shooterVelocity) * time;
            Assert.Less(Vector2.Distance(projectileAt, targetPosition), 0.01f);
        }

        [Test]
        public void OutrunningTarget_HasNoSolution()
        {
            Assert.IsFalse(AimSolver.TryIntercept(Vector2.zero, Vector2.zero, 5f, new Vector2(10f, 0f), new Vector2(20f, 0f), 5f,
                out _, out _));
        }

        [Test]
        public void TooFarForProjectileLifetime_HasNoSolution()
        {
            Assert.IsFalse(AimSolver.TryIntercept(Vector2.zero, Vector2.zero, 10f, new Vector2(100f, 0f), Vector2.zero, 1f,
                out _, out _));
        }
    }

    public class ContextSteeringTests
    {
        private static ContextSteering.Input Wish(Vector2 direction) => new() {
            Position = Vector2.zero,
            Radius = 0.8f,
            DesiredDirection = direction,
            DesiredSpeed = 10f,
            Lookahead = 0.8f,
            SelfId = 1,
        };

        [Test]
        public void ClearSurroundings_FliesWhereWanted()
        {
            var sensor = new SteeringSensor();
            sensor.SetClear(10f);

            var direction = ContextSteering.Solve(Wish(Vector2.right), sensor, ReadOnlySpan<AgentData>.Empty, out float scale);

            Assert.AreEqual(1f, Vector2.Dot(direction, Vector2.right), 1e-4f);
            Assert.AreEqual(1f, scale);
        }

        [Test]
        public void ShipInTheWay_SteersAround()
        {
            var sensor = new SteeringSensor();
            sensor.SetClear(10f);
            var others = new[] {
                new AgentData { Id = 2, Alive = true, Position = new Vector2(1.8f, 0f), Radius = 0.8f },
            };

            var direction = ContextSteering.Solve(Wish(Vector2.right), sensor, others, out _);

            Assert.Less(Vector2.Dot(direction, Vector2.right), 0.9f);
        }

        [Test]
        public void NoWish_StaysStill()
        {
            var sensor = new SteeringSensor();
            sensor.SetClear(10f);

            Assert.AreEqual(Vector2.zero, ContextSteering.Solve(Wish(Vector2.zero), sensor, ReadOnlySpan<AgentData>.Empty, out _));
        }
    }

    public class BotMemoryTests
    {
        [Test]
        public void See_RemembersPositionAndExtrapolates()
        {
            var memory = new BotMemory();
            memory.See(new AgentData { Id = 4, Position = Vector2.zero, Velocity = Vector2.right }, AgentRelation.Hostile, 0f, 0f);

            Assert.AreEqual(1, memory.Count);
            Assert.AreEqual(1f, memory[0].EstimatePosition(1f).x, 1e-4f);
            Assert.AreEqual(1.5f, memory[0].EstimatePosition(10f).x, 1e-4f, "extrapolation is capped");
        }

        [Test]
        public void Forget_DropsUnseenAfterMemorySpan()
        {
            var memory = new BotMemory();
            memory.See(new AgentData { Id = 4, Alive = true }, AgentRelation.Hostile, 0f, 0f);
            memory.BeginLook();

            memory.Forget(1f, 2f, null);
            Assert.AreEqual(1, memory.Count);

            memory.Forget(3f, 2f, null);
            Assert.AreEqual(0, memory.Count);
        }
    }

    public class BotIntentTests
    {
        [Test]
        public void Hold_LastsForTheTimeAsked()
        {
            var intent = new BotIntent();
            intent.BeginStep(0f);
            intent.Hold(new Ship.ShipButton(3), 0.5f);

            intent.BeginStep(0.4f);
            Assert.AreEqual(1u << 3, intent.HeldButtons);

            intent.BeginStep(0.6f);
            Assert.AreEqual(0u, intent.HeldButtons);
        }
    }
}
