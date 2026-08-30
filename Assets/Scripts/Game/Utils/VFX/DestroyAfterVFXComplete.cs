using System;
using System.Collections;
using CQC.Game.Utils.ObjectPools;
using UnityEngine;
using UnityEngine.VFX;

namespace CQC.Game.Utils.VFX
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
