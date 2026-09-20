using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Fracture
{
    [DisallowMultipleComponent]
    internal sealed class RuntimeFractureManager : MonoBehaviour
    {
        private const float FadeDurationSeconds = 3f;
        private const float CleanupIntervalSeconds = 1f;

        private sealed class FragmentState
        {
            public int FragmentId;
            public GameObject Fragment;
            public Sprite RuntimeSprite;
            public Texture2D RuntimeTexture;
            public SpriteRenderer Renderer;
            public Collider2D[] Colliders;
            public float InitialAlpha;
            public float Lifetime;
            public float Elapsed;
            public bool IsDespawning;
            public bool IsFading;
        }

        private readonly Dictionary<int, FragmentState> m_Fragments = new();
        private readonly List<FragmentState> m_Despawning = new();
        private readonly List<int> m_DestroyedFragmentIds = new();
        private float m_NextCleanupTime;

        public static RuntimeFractureManager GetOrCreate(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                RuntimeFractureManager existing =
                    roots[i].GetComponent<RuntimeFractureManager>();
                if (existing != null)
                    return existing;
            }

            var managerObject = new GameObject("Runtime Fracture Manager");
            SceneManager.MoveGameObjectToScene(managerObject, scene);
            return managerObject.AddComponent<RuntimeFractureManager>();
        }

        public void Register(
            GameObject fragment,
            Sprite runtimeSprite,
            Texture2D runtimeTexture)
        {
            int fragmentId = fragment.GetEntityId().GetHashCode();
            m_Fragments.Add(fragmentId, new FragmentState
            {
                FragmentId = fragmentId,
                Fragment = fragment,
                RuntimeSprite = runtimeSprite,
                RuntimeTexture = runtimeTexture
            });
        }

        public void DespawnAfter(GameObject fragment, float lifetime)
        {
            if (fragment == null ||
                !m_Fragments.TryGetValue(
                    fragment.GetEntityId().GetHashCode(),
                    out FragmentState state))
            {
                return;
            }

            state.Renderer = fragment.GetComponent<SpriteRenderer>();
            state.Colliders = fragment.GetComponents<Collider2D>();
            state.InitialAlpha = state.Renderer != null
                ? state.Renderer.color.a
                : 0f;
            state.Lifetime = Mathf.Max(0f, lifetime);
            state.Elapsed = 0f;
            state.IsFading = false;
            if (!state.IsDespawning)
            {
                state.IsDespawning = true;
                m_Despawning.Add(state);
            }

            EnableColliders(state.Colliders);
            if (state.Lifetime > 0f)
                return;

            SetAlpha(state, 0f);
            DestroyFragment(state);
        }

        private void Update()
        {
            UpdateDespawningFragments();
            if (Time.unscaledTime < m_NextCleanupTime)
                return;

            m_NextCleanupTime = Time.unscaledTime + CleanupIntervalSeconds;
            CleanupDestroyedFragments();
        }

        private void UpdateDespawningFragments()
        {
            for (int i = m_Despawning.Count - 1; i >= 0; i--)
            {
                FragmentState state = m_Despawning[i];
                if (state.Fragment == null)
                {
                    m_Despawning.RemoveAt(i);
                    RemoveAndRelease(state);
                    continue;
                }

                state.Elapsed += Time.deltaTime;
                float fadeDuration = Mathf.Min(
                    FadeDurationSeconds,
                    state.Lifetime);
                float fadeStart = state.Lifetime - fadeDuration;
                if (state.Elapsed > fadeStart)
                {
                    BeginFade(state);
                    float normalizedFade = Mathf.Clamp01(
                        (state.Elapsed - fadeStart) /
                        Mathf.Max(Mathf.Epsilon, fadeDuration));
                    SetAlpha(
                        state,
                        Mathf.Lerp(state.InitialAlpha, 0f, normalizedFade));
                }

                if (state.Elapsed < state.Lifetime)
                    continue;

                SetAlpha(state, 0f);
                m_Despawning.RemoveAt(i);
                DestroyFragment(state);
            }
        }

        private static void BeginFade(FragmentState state)
        {
            if (state.IsFading)
                return;

            state.IsFading = true;
            for (int i = 0; i < state.Colliders.Length; i++)
                state.Colliders[i].enabled = false;
        }

        private static void EnableColliders(Collider2D[] colliders)
        {
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider2D collider = colliders[i];
                collider.enabled = collider is not PolygonCollider2D polygon ||
                    polygon.pathCount > 0;
            }
        }

        private static void SetAlpha(FragmentState state, float alpha)
        {
            if (state.Renderer == null)
                return;

            Color color = state.Renderer.color;
            color.a = alpha;
            state.Renderer.color = color;
        }

        private void DestroyFragment(FragmentState state)
        {
            state.IsDespawning = false;
            if (state.Fragment != null)
                Destroy(state.Fragment);
            RemoveAndRelease(state);
        }

        private void CleanupDestroyedFragments()
        {
            m_DestroyedFragmentIds.Clear();
            foreach (KeyValuePair<int, FragmentState> pair in m_Fragments)
            {
                if (pair.Value.Fragment == null)
                    m_DestroyedFragmentIds.Add(pair.Key);
            }

            for (int i = 0; i < m_DestroyedFragmentIds.Count; i++)
            {
                int instanceId = m_DestroyedFragmentIds[i];
                FragmentState state = m_Fragments[instanceId];
                m_Fragments.Remove(instanceId);
                m_Despawning.Remove(state);
                ReleaseAssets(state);
            }
        }

        private void RemoveAndRelease(FragmentState state)
        {
            m_Fragments.Remove(state.FragmentId);
            ReleaseAssets(state);
        }

        private static void ReleaseAssets(FragmentState state)
        {
            if (state.RuntimeSprite != null)
                Destroy(state.RuntimeSprite);
            if (state.RuntimeTexture != null)
                Destroy(state.RuntimeTexture);

            state.RuntimeSprite = null;
            state.RuntimeTexture = null;
        }

        private void OnDestroy()
        {
            foreach (FragmentState state in m_Fragments.Values)
                ReleaseAssets(state);

            m_Fragments.Clear();
            m_Despawning.Clear();
        }
    }
}
