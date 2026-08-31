using System;
using CQC.Game.Utils.ObjectPools;
using UnityEngine;
using UnityEngine.Pool;

namespace CQC.Game.ParticleSim
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SimulatedParticle : MonoBehaviour, IReturnToPool<GameObject>
    {
        private IObjectPool<GameObject> m_Pool;
        private SpriteRenderer m_Renderer;

        public SpriteRenderer Renderer => m_Renderer != null ? m_Renderer : m_Renderer = GetComponent<SpriteRenderer>();

        private void Awake()
        {
            m_Renderer = GetComponent<SpriteRenderer>();
        }

        public void SetPool(IObjectPool<GameObject> pool)
        {
            m_Pool = pool ?? throw new ArgumentNullException(nameof(pool));
        }

        public void Return()
        {
            // Unity keeps the managed component wrapper alive after its native
            // object has been destroyed. Accessing gameObject in that state
            // throws MissingReferenceException, so handle cleanup idempotently.
            if (this == null)
                return;

            if (m_Pool == null)
                throw new InvalidOperationException("The particle was not created by an object pool.");

            if (gameObject != null)
                m_Pool.Release(gameObject);
        }
    }
}
