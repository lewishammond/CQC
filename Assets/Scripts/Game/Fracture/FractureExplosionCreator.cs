using System;
using System.Collections;
using System.Collections.Generic;
using CQC.Game.Utils;
using CQC.Game.Utils.ObjectPools;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Serialization;
using Random = UnityEngine.Random;

namespace CQC.Game.Fracture
{
    public class FractureExplosionCreator : MonoBehaviour
    {
        [SerializeField] private Vector2 minMaxExplosionDelayTime = new Vector2(0.01f, 0.25f);
        [SerializeField] private AssetReferenceGameObject explosionPrefab;
        [SerializeField] private BreakableObject breakableObject;
        
        private GameObjectPool m_GamePool;
        
        private void Awake()
        {
            if (breakableObject != null)
            {
                breakableObject.Broken += OnBroken;
            }
        }

        private void Start()
        {
            m_GamePool = PrefabPoolManager.Instance.GetPool(explosionPrefab);
        }

        private void OnBroken(BreakableObject obj, FractureBreakResult breakResult)
        {
            transform.SetParent(null, true);
            var positions = breakResult.BreakEffectPositions;
            StartCoroutine(PlaceExplosionsStaggered(positions));
        }

        private IEnumerator PlaceExplosionsStaggered(IReadOnlyList<Vector3> positions)
        {
            var randomList = new List<Vector3>(positions);
            randomList.Shuffle();
            foreach (var position in randomList)
            {
                var explosionGO = m_GamePool.Pool.Get();
                explosionGO.transform.position = position;
                yield return new WaitForSeconds(Random.Range(minMaxExplosionDelayTime.x, minMaxExplosionDelayTime.y));
            }
            
            Destroy(gameObject);
        }
    }
}