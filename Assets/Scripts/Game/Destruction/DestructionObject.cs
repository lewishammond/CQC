using System;
using CQC.Game.Physics;
using Unity.Collections;
using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.Events;

namespace CQC.Game.Destruction
{
    [RequireComponent(typeof(SpriteRenderer))]
    public partial class DestructionObject : MonoBehaviour, PhysicsAreaCallbacks.IContactCallback
    {
        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_CompleteJobsMarker = new("DestructionObject.CompleteJobs");
        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_ParticlesMarker = new("DestructionObject.EmitParticles");
        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_SpriteMarker = new("DestructionObject.ReplaceSprite");
        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_ColliderMarker = new("DestructionObject.ApplyColliderPaths");
        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_ScheduleMarker = new("DestructionObject.ScheduleDestruction");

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
            "Never remove a pixel that would split the sprite into separate pieces. " +
            "Damage can notch and thin the shape but never cut part of it off.")]
        private bool keepConnected;

        [SerializeField]
        [Tooltip(
            "Optional callback invoked after pixel destruction disconnects the " +
            "remaining opaque sprite into additional separate regions.")]
        private UnityEvent onSevered = new();

        [SerializeField]
        [Tooltip(
            "When enabled, hits come from this object's own physics contacts. " +
            "Disable when another component (e.g. ImpactDestruction) reports " +
            "hits through ApplyImpact, so each hit is applied once.")]
        private bool useOwnContacts = true;

        [Header("Edge Depth Map Bake (Editor)")]
        [SerializeField, Range(0f, 1f)]
        [Tooltip(
            "How far in from the edge destructibility fades out, as a fraction " +
            "of the sprite's deepest point. Used when baking the destruction map.")]
        private float edgeFalloff = 0.3f;

        [SerializeField, Range(0f, 1f)]
        [Tooltip(
            "How much of the sprite's core can never be destroyed, as a fraction " +
            "of its deepest point. Used when baking the destruction map.")]
        private float indestructibleCore = 0.4f;

        private DestructionObjectSettings settings;
        private DestructionMap m_DestructionMap;

        public float DestructionMultiplier =>
            Mathf.Max(0f, destructionMultiplier);

        /// <summary>Edge falloff the destruction map is baked with, as a fraction of the sprite's deepest point.</summary>
        public float EdgeFalloff => edgeFalloff;

        /// <summary>Indestructible core the destruction map is baked with, as a fraction of the sprite's deepest point.</summary>
        public float IndestructibleCore => indestructibleCore;

        public SpriteRenderer SpriteRenderer => spriteRenderer;

        public bool KeepConnected
        {
            get => keepConnected;
            set => keepConnected = value;
        }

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

            if (targetArea == null)
                targetArea = GetComponent<PhysicsArea>();

            CacheIntactState();

            if (!DestructionObjectGlobalSettings.TryGetSettings(out settings))
            {
                Debug.LogWarning(
                    $"{nameof(DestructionObject)} disabled: the scene has no {nameof(DestructionObjectGlobalSettings)} " +
                    $"with a {nameof(DestructionObjectSettings)} asset (Game.unity provides one).",
                    this);
                enabled = false;
                return;
            }

            if (useOwnContacts)
                RouteContactCallbacks(targetArea);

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

        public void OnContactBegin2D(PhysicsAreaCallbacks.ContactBeginEvent beginEvent)
        {
            if (spriteRenderer == null ||
                spriteRenderer.sprite == null ||
                !PhysicsContacts2D.TryGetFirstPoint(beginEvent.beginEvent, out Vector2 point, out Vector2 normalAToB))
            {
                return;
            }

            Vector2 normalIntoThis = IsOwnArea(beginEvent.areaA) ? -normalAToB : normalAToB;
            using (s_ScheduleMarker.Auto())
                ScheduleDestruction(point, normalIntoThis);
        }

        /// <summary>
        /// Applies a hit reported by another system (e.g. a bullet hitting a ship), with
        /// <paramref name="normalIntoThis"/> pointing from the impacting object into this one.
        /// <paramref name="carrierVelocity"/> is this object's own velocity, which custom debris inherits.
        /// </summary>
        public void ApplyImpact(Vector2 worldPoint, Vector2 normalIntoThis, Vector2 carrierVelocity = default)
        {
            if (!isActiveAndEnabled || spriteRenderer == null || spriteRenderer.sprite == null)
                return;

            using (s_ScheduleMarker.Auto())
                ScheduleDestruction(worldPoint, normalIntoThis, carrierVelocity);
        }

        public void OnContactEnd2D(PhysicsAreaCallbacks.ContactEndEvent endEvent)
        {
        }

        private void FixedUpdate()
        {
            using (s_CompleteJobsMarker.Auto())
            {
                if (!CompleteScheduledDestruction())
                    return;
            }

            try
            {
                bool wasSevered = UpdateOpaqueRegionCount();

                using (s_ParticlesMarker.Auto())
                    EmitCollisionParticles();

                using (s_SpriteMarker.Auto())
                    ReplaceSprite(spriteRenderer.sprite, workingPixels);

                using (s_ColliderMarker.Auto())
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
