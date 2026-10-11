using System.Collections.Generic;
using CQC.Game.Destruction;
using Unity.Scripting.LifecycleManagement;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Fracture
{
    [DisallowMultipleComponent]
    internal sealed class RuntimeFractureManager : MonoBehaviour
    {
        private const float FadeDurationSeconds = 3f;
        private const string PreparedRootName = "Prepared Fragments";

        // Cleared manually in ResetStatics.
        [NoAutoStaticsCleanup]
        private static readonly Dictionary<ulong, RuntimeFractureManager>
            s_Managers = new();

        private sealed class FragmentState
        {
            public int FragmentId;
            public GameObject Fragment;
            public Sprite RuntimeSprite;
            public Texture2D RuntimeTexture;
            public Texture2D RuntimeHeightTexture;
            public SpriteRenderer Renderer;
            public PhysicsArea[] Colliders;
            public Transform Group;
            public float InitialAlpha;
            public float FadeStartTime;
            public float DestroyTime;
            public bool IsDespawning;
            public bool IsFading;
        }

        private readonly Dictionary<int, FragmentState> m_Fragments = new();
        private readonly Dictionary<int, int> m_GroupFragmentCounts = new();
        private readonly List<FragmentState> m_PendingFade = new();
        private readonly List<FragmentState> m_Fading = new();
        private Transform m_PreparedRoot;
        private bool m_PendingNeedsSort;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Managers.Clear();
        }

        private void Awake()
        {
            s_Managers[gameObject.scene.handle.GetRawData()] = this;
            enabled = false;
        }

        public static RuntimeFractureManager GetOrCreate(Scene scene)
        {
            if (s_Managers.TryGetValue(
                    scene.handle.GetRawData(),
                    out RuntimeFractureManager cached) &&
                cached != null &&
                cached.gameObject.scene == scene)
            {
                return cached;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                RuntimeFractureManager existing =
                    roots[i].GetComponent<RuntimeFractureManager>();
                if (existing != null)
                {
                    s_Managers[scene.handle.GetRawData()] = existing;
                    return existing;
                }
            }

            var managerObject = new GameObject("Runtime Fracture Manager");
            SceneManager.MoveGameObjectToScene(managerObject, scene);
            return managerObject.AddComponent<RuntimeFractureManager>();
        }

        public Transform CreatePreparedGroup(string groupName)
        {
            if (m_PreparedRoot == null)
            {
                var rootObject = new GameObject(PreparedRootName);
                SceneManager.MoveGameObjectToScene(
                    rootObject,
                    gameObject.scene);
                rootObject.transform.SetParent(transform, false);
                m_PreparedRoot = rootObject.transform;
            }

            var groupObject = new GameObject(groupName);
            SceneManager.MoveGameObjectToScene(groupObject, gameObject.scene);
            groupObject.transform.SetParent(m_PreparedRoot, false);
            return groupObject.transform;
        }

        public void Register(
            GameObject fragment,
            Sprite runtimeSprite,
            Texture2D runtimeTexture,
            Transform group,
            Texture2D runtimeHeightTexture = null)
        {
            int fragmentId = fragment.GetEntityId().GetHashCode();
            int groupId = group.GetEntityId().GetHashCode();
            m_Fragments.Add(fragmentId, new FragmentState
            {
                FragmentId = fragmentId,
                Fragment = fragment,
                RuntimeSprite = runtimeSprite,
                RuntimeTexture = runtimeTexture,
                RuntimeHeightTexture = runtimeHeightTexture,
                Group = group
            });
            m_GroupFragmentCounts.TryGetValue(groupId, out int count);
            m_GroupFragmentCounts[groupId] = count + 1;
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

            // Re-scheduling a pooled fragment must remove its old queue entry first.
            // This also restores the invariant that colliders are enabled only before
            // the final fade window begins.
            if (state.IsDespawning)
            {
                m_PendingFade.Remove(state);
                m_Fading.Remove(state);
                state.IsDespawning = false;
            }

            state.Renderer = fragment.GetComponent<SpriteRenderer>();
            state.Colliders = fragment.GetComponents<PhysicsArea>();
            state.InitialAlpha = state.Renderer != null
                ? state.Renderer.color.a
                : 0f;
            float clampedLifetime = Mathf.Max(0f, lifetime);
            float fadeDuration = Mathf.Min(
                FadeDurationSeconds,
                clampedLifetime);
            state.FadeStartTime = Time.time + clampedLifetime - fadeDuration;
            state.DestroyTime = Time.time + clampedLifetime;
            state.IsFading = false;
            EnableColliders(state.Colliders);
            if (clampedLifetime <= 0f)
            {
                SetAlpha(state, 0f);
                DestroyFragment(state);
                return;
            }

            if (!state.IsDespawning)
            {
                state.IsDespawning = true;
                m_PendingFade.Add(state);
                m_PendingNeedsSort = true;
            }
            else if (!state.IsFading)
            {
                m_PendingNeedsSort = true;
            }

            enabled = true;
        }

        public void Unregister(GameObject fragment)
        {
            if (fragment == null ||
                !m_Fragments.TryGetValue(
                    fragment.GetEntityId().GetHashCode(),
                    out FragmentState state))
            {
                return;
            }

            m_PendingFade.Remove(state);
            m_Fading.Remove(state);
            RemoveAndRelease(state);
            if (m_PendingFade.Count == 0 && m_Fading.Count == 0)
                enabled = false;
        }

        private void Update()
        {
            if (m_PendingNeedsSort)
            {
                m_PendingFade.Sort(CompareFadeStartDescending);
                m_PendingNeedsSort = false;
            }

            float currentTime = Time.time;
            while (m_PendingFade.Count > 0)
            {
                int lastIndex = m_PendingFade.Count - 1;
                FragmentState state = m_PendingFade[lastIndex];
                if (state.FadeStartTime > currentTime)
                    break;

                m_PendingFade.RemoveAt(lastIndex);
                if (state.Fragment == null)
                {
                    RemoveAndRelease(state);
                    continue;
                }

                BeginFade(state);
                m_Fading.Add(state);
            }

            UpdateFadingFragments(currentTime);
            if (m_PendingFade.Count == 0 && m_Fading.Count == 0)
                enabled = false;
        }

        private void UpdateFadingFragments(float currentTime)
        {
            for (int i = m_Fading.Count - 1; i >= 0; i--)
            {
                FragmentState state = m_Fading[i];
                if (state.Fragment == null)
                {
                    m_Fading.RemoveAt(i);
                    RemoveAndRelease(state);
                    continue;
                }

                float normalizedFade = Mathf.InverseLerp(
                    state.FadeStartTime,
                    state.DestroyTime,
                    currentTime);
                SetAlpha(
                    state,
                    Mathf.Lerp(state.InitialAlpha, 0f, normalizedFade));

                if (currentTime < state.DestroyTime)
                    continue;

                SetAlpha(state, 0f);
                m_Fading.RemoveAt(i);
                DestroyFragment(state);
            }
        }

        private static int CompareFadeStartDescending(
            FragmentState first,
            FragmentState second)
        {
            return second.FadeStartTime.CompareTo(first.FadeStartTime);
        }

        private static void BeginFade(FragmentState state)
        {
            if (state.IsFading)
                return;

            state.IsFading = true;
            for (int i = 0; i < state.Colliders.Length; i++)
                state.Colliders[i].enabled = false;
        }

        private static void EnableColliders(PhysicsArea[] colliders)
        {
            for (int i = 0; i < colliders.Length; i++)
            {
                PhysicsArea collider = colliders[i];
                collider.enabled = collider is not OutlineArea destructionArea ||
                    destructionArea.PathCount > 0;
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

        private void RemoveAndRelease(FragmentState state)
        {
            if (!m_Fragments.Remove(state.FragmentId))
                return;

            ReleaseAssets(state);
            ReleaseGroup(state.Group);
        }

        private void ReleaseGroup(Transform group)
        {
            if (group == null)
                return;

            int groupId = group.GetEntityId().GetHashCode();
            if (!m_GroupFragmentCounts.TryGetValue(groupId, out int count))
                return;

            if (count > 1)
            {
                m_GroupFragmentCounts[groupId] = count - 1;
                return;
            }

            m_GroupFragmentCounts.Remove(groupId);
            Destroy(group.gameObject);
        }

        private static void ReleaseAssets(FragmentState state)
        {
            if (state.RuntimeSprite != null)
                Destroy(state.RuntimeSprite);
            if (state.RuntimeTexture != null)
                Destroy(state.RuntimeTexture);
            if (state.RuntimeHeightTexture != null)
                Destroy(state.RuntimeHeightTexture);

            state.RuntimeSprite = null;
            state.RuntimeTexture = null;
            state.RuntimeHeightTexture = null;
        }

        private void OnDestroy()
        {
            ulong sceneHandle = gameObject.scene.handle.GetRawData();
            if (s_Managers.TryGetValue(
                    sceneHandle,
                    out RuntimeFractureManager manager) &&
                manager == this)
            {
                s_Managers.Remove(sceneHandle);
            }

            foreach (FragmentState state in m_Fragments.Values)
                ReleaseAssets(state);

            m_Fragments.Clear();
            m_GroupFragmentCounts.Clear();
            m_PendingFade.Clear();
            m_Fading.Clear();
        }
    }
}
