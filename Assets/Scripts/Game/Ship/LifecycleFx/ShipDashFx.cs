using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// The dash burst: a short trail of hull afterimages dropped along the dash that shrink and fade. Listens to <see cref="ShipMovement.Dashed"/>; tune it with a <see cref="ShipDashJuice"/>.
    /// Ghosts are created once and reused, so a dash allocates nothing.
    /// </summary>
    public sealed class ShipDashFx : MonoBehaviour
    {
        [SerializeField] private ShipDashJuice juice;
        [SerializeField, Tooltip("Empty = the ship's own ShipMovement.")] private ShipMovement movement;
        [SerializeField, Tooltip("Hull sprite the ghosts copy. Empty = the ship's hull sprite.")] private SpriteRenderer hull;

        private SpriteRenderer[] m_Ghosts;
        private float[] m_GhostBorn;
        private float[] m_GhostAlpha;
        private Vector3[] m_GhostScale;
        private int m_NextGhost;
        private int m_GhostsLeft;
        private float m_NextDropTime;
        private int m_DropIndex;

        private void Awake()
        {
            if (movement == null)
                movement = GetComponentInChildren<ShipMovement>(true);
            if (hull == null && TryGetComponent(out ShipLifecycle lifecycle))
                hull = ShipLifecycleRig.FindHull(lifecycle);
            if (hull != null && hull.sprite == null)
                hull = null;
            if (juice == null)
                return;

            int count = Mathf.Max(1, juice.ghostCount);
            m_Ghosts = new SpriteRenderer[count];
            m_GhostBorn = new float[count];
            m_GhostAlpha = new float[count];
            m_GhostScale = new Vector3[count];
            if (hull != null)
            {
                for (int i = 0; i < count; i++)
                {
                    var ghost = new GameObject($"{name} Dash Ghost").AddComponent<SpriteRenderer>();
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ghost.gameObject, gameObject.scene);
                    ghost.sharedMaterial = hull.sharedMaterial;
                    ghost.sortingLayerID = hull.sortingLayerID;
                    ghost.sortingOrder = hull.sortingOrder + juice.ghostSortingOffset;
                    ghost.enabled = false;
                    m_Ghosts[i] = ghost;
                }
            }
        }

        private void OnEnable()
        {
            if (movement != null)
                movement.Dashed += OnDashed;
        }

        private void OnDisable()
        {
            if (movement != null)
                movement.Dashed -= OnDashed;
            m_GhostsLeft = 0;
            HideGhosts();
        }

        private void OnDestroy()
        {
            if (m_Ghosts != null)
            {
                foreach (SpriteRenderer ghost in m_Ghosts)
                {
                    if (ghost != null)
                        Destroy(ghost.gameObject);
                }
            }
        }

        private void OnDashed(int side)
        {
            if (juice == null)
                return;

            m_GhostsLeft = m_Ghosts != null && hull != null ? juice.ghostCount : 0;
            m_DropIndex = 0;
            m_NextDropTime = Time.time;
        }

        private void LateUpdate()
        {
            if (m_Ghosts == null)
                return;

            float now = Time.time;
            while (m_GhostsLeft > 0 && now >= m_NextDropTime)
            {
                DropGhost(now);
                m_GhostsLeft--;
                m_NextDropTime += juice.ghostInterval;
            }

            Color tint = Superficial35PaletteUtility.Get(juice.ghostColour);
            for (int i = 0; i < m_Ghosts.Length; i++)
            {
                SpriteRenderer ghost = m_Ghosts[i];
                if (ghost == null || !ghost.enabled)
                    continue;
                float t = (now - m_GhostBorn[i]) / juice.ghostLife;
                if (t >= 1f)
                {
                    ghost.enabled = false;
                    continue;
                }
                float fade = 1f - t;
                tint.a = m_GhostAlpha[i] * fade * fade;
                ghost.color = tint;
                ghost.transform.localScale = m_GhostScale[i] * Mathf.Lerp(1f, juice.ghostEndScale, t);
            }
        }

        // A ghost freezes the hull's current pose; later ghosts in a dash start fainter so the trail tapers.
        private void DropGhost(float now)
        {
            int index = m_NextGhost;
            SpriteRenderer ghost = m_Ghosts[index];
            m_NextGhost = (m_NextGhost + 1) % m_Ghosts.Length;
            if (ghost == null)
                return;

            Transform source = hull.transform;
            ghost.sprite = hull.sprite;
            ghost.flipX = hull.flipX;
            ghost.flipY = hull.flipY;
            ghost.transform.SetPositionAndRotation(source.position, source.rotation);
            m_GhostScale[index] = source.lossyScale;
            ghost.transform.localScale = source.lossyScale;

            m_GhostBorn[index] = now;
            float taper = juice.ghostCount > 1 ? 1f - 0.6f * m_DropIndex / (juice.ghostCount - 1f) : 1f;
            m_GhostAlpha[index] = juice.ghostAlpha * taper;
            m_DropIndex++;
            ghost.enabled = true;
        }

        private void HideGhosts()
        {
            if (m_Ghosts == null)
                return;
            foreach (SpriteRenderer ghost in m_Ghosts)
            {
                if (ghost != null)
                    ghost.enabled = false;
            }
        }
    }
}
