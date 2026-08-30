using UnityEditor;
using GUIContent = UnityEngine.GUIContent;
using Rect = UnityEngine.Rect;
using System;
using UnityEngine;

namespace CQC.Game.Weapons
{
    public enum FirePattern
    {
        OneBulletPerClick,
        PulseFire,
        BurstFire
    }

    [Serializable]
    public class FirePatternData
    {
        public FirePattern pattern = FirePattern.PulseFire;

        [Min(0.01f)] public float bulletsPerSecond = 10f;

        [Min(1)] public int burstCount = 3;

        [Min(0.01f)] public float burstInterval = 0.1f;
    }
}
