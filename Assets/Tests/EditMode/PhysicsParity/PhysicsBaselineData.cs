using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.Ship.Tests.PhysicsParity
{
    [Serializable]
    public struct BodySample
    {
        public Vector2 position;
        public float rotation;
        public Vector2 linearVelocity;
        public float angularVelocity;
    }

    [Serializable]
    public class FlightScenario
    {
        public string name;
        public bool flightAssist;
        public List<Vector2> rotationInput = new();
        public List<Vector2> moveInput = new();
        public List<BodySample> samples = new();
    }

    [Serializable]
    public class BulletScenario
    {
        public string name;
        public float launchAngle;
        public bool hasTarget;
        public Vector2 targetPosition;
        public int hitStep = -1;
        public Vector2 hitPoint;
        public Vector2 bulletNormal;
        public Vector2 targetNormal;
        public List<BodySample> samples = new();
    }

    [Serializable]
    public class PhysicsBaseline
    {
        public const string Path = "Assets/Tests/EditMode/PhysicsParity/physics-baseline.json";

        public string unityVersion;
        public float fixedDeltaTime;
        public float shipMass;
        public float shipInertia;
        public Vector2 shipCenterOfMass;
        public float bulletSpeed;
        public List<FlightScenario> flights = new();
        public List<BulletScenario> bullets = new();
    }
}
