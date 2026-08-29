using System;
using System.Collections;
using Game.Utils.ObjectPools;
using Game.Weapons;
using UnityEngine;
using UnityEngine.VFX;

namespace CQC.Utils.VFX
{
    public class DestroyAfterVFXComplete : MonoBehaviour
    {
        [SerializeField] private ReturnToPool pool;
        [SerializeField] private float destroyAfter = 3f;
        private Coroutine m_DestroyCR;

        private void OnEnable()
        {
            m_DestroyCR = StartCoroutine(DestroyAfterSeconds(destroyAfter));
        }

        private void OnDisable()
        {
            StopCoroutine(m_DestroyCR);
        }

        private IEnumerator DestroyAfterSeconds(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            pool.Return();
        }
    }
}