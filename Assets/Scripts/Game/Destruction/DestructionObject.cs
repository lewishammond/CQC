using Unity.Collections;
using UnityEngine;

namespace CQC.Game.Destruction
{
    [RequireComponent(typeof(SpriteRenderer))]
    public partial class DestructionObject : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;

        [SerializeField, Min(0f)]
        [Tooltip(
            "Per-object multiplier applied to the global destruction radius, " +
            "pixel size, collision sampling radius, browning radius, and " +
            "browning strength.")]
        private float destructionMultiplier = 1f;

        [SerializeField]
        [Tooltip(
            "Optional grayscale map aligned with the source sprite texture. " +
            "Black is unbreakable, gray reduces the effective destruction radius, " +
            "and white is fully destructible. Read/Write is not required.")]
        private Texture2D destructionMapTexture;
        
        private DestructionObjectSettings settings;
        private DestructionMap m_DestructionMap;
        private bool m_CollisionParticleWarningLogged;

        public float DestructionMultiplier =>
            Mathf.Max(0f, destructionMultiplier);

        
        private void Awake()
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();

            if (targetCollider == null)
                targetCollider = GetComponent<Collider2D>();

            settings = DestructionObjectGlobalSettings.Instance.Settings;

            m_DestructionMap = new DestructionMap(destructionMapTexture);
        }

        private void OnDisable()
        {
            CompleteAndDisposeDestructionJobs();
        }

        private void OnDestroy()
        {
            CompleteAndDisposeDestructionJobs();
            m_DestructionMap?.Dispose();
            m_DestructionMap = null;
            DestroyRuntimeAssets();
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision.contactCount == 0 ||
                spriteRenderer == null ||
                spriteRenderer.sprite == null)
            {
                return;
            }

            ContactPoint2D contact = collision.GetContact(0);
            ScheduleDestruction(contact.point, contact.normal);
        }

        private void FixedUpdate()
        {
            if (!CompleteScheduledDestruction())
                return;

            try
            {
                EmitCollisionParticles();
                ReplaceSprite(spriteRenderer.sprite, workingPixels);
                ApplyColliderPaths();
            }
            finally
            {
                DisposeDestructionJobs();
            }
        }
    }
}
