using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Events;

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

        [SerializeField]
        [Tooltip(
            "When enabled, schedules an additional connectivity job after " +
            "destruction so this object can report severed sections.")]
        private bool detectSevering;

        [SerializeField]
        [Tooltip(
            "Optional callback invoked after pixel destruction disconnects the " +
            "remaining opaque sprite into additional separate regions.")]
        private UnityEvent onSevered = new();
        
        private DestructionObjectSettings settings;
        private DestructionMap m_DestructionMap;
        private bool m_CollisionParticleWarningLogged;

        public float DestructionMultiplier =>
            Mathf.Max(0f, destructionMultiplier);

        public bool DetectSevering
        {
            get => detectSevering;
            set => detectSevering = value;
        }

        /// <summary>
        /// Runtime callback invoked with this object after a sever has been
        /// applied to both the sprite and its collider.
        /// </summary>
        public event Action<DestructionObject> Severed;

        /// <summary>Inspector-configurable sever callback.</summary>
        public UnityEvent OnSevered => onSevered;

        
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
                bool wasSevered = UpdateOpaqueRegionCount();
                EmitCollisionParticles();
                ReplaceSprite(spriteRenderer.sprite, workingPixels);
                ApplyColliderPaths();

                if (wasSevered)
                    NotifySevered();
            }
            finally
            {
                DisposeDestructionJobs();
            }
        }

        private void NotifySevered()
        {
            onSevered?.Invoke();
            Severed?.Invoke(this);
        }
    }
}
