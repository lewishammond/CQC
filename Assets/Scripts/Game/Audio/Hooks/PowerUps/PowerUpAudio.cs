using System;
using CQC.Game.PowerUps;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Sounds for power-up effects running on a ship. Put it on the ship root. Every effect can have its own
    /// sounds: add a row to <b>Effects</b> (effect asset + cues). Effects without a row use the defaults.
    /// </summary>
    public sealed class PowerUpAudio : MonoBehaviour
    {
        [Serializable]
        private struct EffectSounds
        {
            [Tooltip("The power-up this row is for.")] public PowerUpEffect effect;
            public SoundCue started;
            public SoundCue refreshed;
            public SoundCue ended;
            [Tooltip("Loops while the effect is active (e.g. a speed-boost hum).")] public SoundCue whileActive;
        }

        [Header("Defaults (effects with no row below)")]
        [SerializeField] private SoundCue started;
        [SerializeField] private SoundCue refreshed;
        [SerializeField] private SoundCue ended;

        [Header("Per effect")]
        [SerializeField] private EffectSounds[] effects = Array.Empty<EffectSounds>();

        private ShipPowerUps m_PowerUps;
        private SoundLoop[] m_Loops;

        private void Awake()
        {
            m_PowerUps = GetComponentInChildren<ShipPowerUps>(true);
            m_Loops = new SoundLoop[effects.Length];
        }

        private void OnEnable()
        {
            if (m_PowerUps == null)
                return;
            m_PowerUps.EffectStarted += OnStarted;
            m_PowerUps.EffectRefreshed += OnRefreshed;
            m_PowerUps.EffectEnded += OnEnded;
        }

        private void OnDisable()
        {
            if (m_PowerUps != null)
            {
                m_PowerUps.EffectStarted -= OnStarted;
                m_PowerUps.EffectRefreshed -= OnRefreshed;
                m_PowerUps.EffectEnded -= OnEnded;
            }

            for (int i = 0; i < m_Loops.Length; i++)
                m_Loops[i].Stop(0.05f);
        }

        private int Find(PowerUpEffect effect)
        {
            for (int i = 0; i < effects.Length; i++)
                if (effects[i].effect == effect)
                    return i;
            return -1;
        }

        private void OnStarted(PowerUpEffect effect)
        {
            int i = Find(effect);
            Sound.Player.Play(i >= 0 && effects[i].started != null ? effects[i].started : started, transform, this);
            if (i >= 0 && effects[i].whileActive != null)
            {
                m_Loops[i].Stop(0.05f);
                m_Loops[i] = Sound.Player.StartLoop(effects[i].whileActive, transform, this);
            }
        }

        private void OnRefreshed(PowerUpEffect effect)
        {
            int i = Find(effect);
            Sound.Player.Play(i >= 0 && effects[i].refreshed != null ? effects[i].refreshed : refreshed, transform, this);
        }

        private void OnEnded(PowerUpEffect effect)
        {
            int i = Find(effect);
            if (i >= 0)
                m_Loops[i].Stop(0.2f);
            Sound.Player.Play(i >= 0 && effects[i].ended != null ? effects[i].ended : ended, transform, this);
        }
    }
}
