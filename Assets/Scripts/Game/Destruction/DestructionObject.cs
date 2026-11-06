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
        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_ColliderMarker = new("DestructionObject.ApplyColliderPaths");        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_ScheduleMarker = new("DestructionObject.ScheduleDestruction");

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

        [Header("Toughness")]
        [SerializeField, Min(0f)]
        [Tooltip(
            "Non-projectile hits slower than this (relative speed, units/s) leave no mark. " +
            "0 = every touch digs a hole. Projectiles always dig.")]
        private float minImpactSpeed;

        [SerializeField, Min(0f)]
        [Tooltip(
            "Relative speed at which a non-projectile hit digs a full-size hole; slower hits " +
            "dig smaller ones. 0 = always full size.")]
        private float fullImpactSpeed;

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
        private PhysicsPose m_Pose;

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

        /// <summary>Damage was applied to the pixels (a chip, a cut). Fires often under sustained fire; listeners should throttle.</summary>
        public event Action<DestructionObject> Chipped;

        /// <summary>Inspector-configurable sever callback.</summary>
        public UnityEvent OnSevered => onSevered;

        
        private void Awake()
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();

            if (targetArea == null)
                targetArea = GetComponent<PhysicsArea>();

            TryGetComponent(out m_Pose);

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

            // Read the art now, while loading, so the first hit doesn't wait on the GPU. Copies of a prop share it.
            if (spriteRenderer.sprite != null)
                TexturePixelReader.Prewarm(spriteRenderer.sprite.texture);
            if (HeightMapSource.TryGetHeightTexture(spriteRenderer, out Texture2D heightTexture))
                TexturePixelReader.Prewarm(heightTexture, true);
        }

        private void OnDisable()
        {
            DestructionObjectTicker.Remove(this);
            CompleteAndDisposeDestructionJobs();
        }

        private void OnDestroy()
        {
            DestructionObjectTicker.Remove(this);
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

            if (!beginEvent.beginEvent.shapeA.isValid || !beginEvent.beginEvent.shapeB.isValid)
                return;

            bool ownIsA = IsOwnArea(beginEvent.areaA);
            PhysicsBody own = ownIsA ? beginEvent.beginEvent.shapeA.body : beginEvent.beginEvent.shapeB.body;
            PhysicsBody other = ownIsA ? beginEvent.beginEvent.shapeB.body : beginEvent.beginEvent.shapeA.body;
            Transform otherTransform = other.isValid ? other.transformObject : null;
            bool projectile = otherTransform != null && otherTransform.GetComponentInParent<IProjectile>() != null;
            float holeScale = projectile ? 1f : ImpactHoleScale(own, other);
            if (holeScale <= 0f)
                return;

            Vector2 normalIntoThis = ownIsA ? -normalAToB : normalAToB;
            using (s_ScheduleMarker.Auto())
                ScheduleDestruction(point, normalIntoThis, default, holeScale, rammed: !projectile);
        }

        // 0 = too slow to mark; otherwise the hole radius scale for this hit.
        private float ImpactHoleScale(PhysicsBody own, PhysicsBody other)
        {
            if (minImpactSpeed <= 0f && fullImpactSpeed <= 0f)
                return 1f;

            Vector2 ownVelocity = own.isValid ? own.linearVelocity : Vector2.zero;
            Vector2 otherVelocity = other.isValid ? other.linearVelocity : Vector2.zero;
            float speed = (otherVelocity - ownVelocity).magnitude;
            if (speed < minImpactSpeed)
                return 0f;

            return fullImpactSpeed > 0f ? Mathf.Clamp(speed / fullImpactSpeed, 0.25f, 1f) : 1f;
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

        private const int MaxDestructionWaitSteps = 3;
        private int destructionWaitSteps;

        /// <summary>
        /// Whether the jobs in flight can be applied without the main thread waiting on them. Jobs scheduled by a
        /// hit late in one physics step are often still running at the start of the next, especially when several
        /// steps run in one frame, so they get up to <see cref="MaxDestructionWaitSteps"/> more steps.
        /// </summary>
        internal bool IsDestructionReady()
        {
            if (!colliderPathScheduled || CompleteOutputDependency().IsCompleted)
                return true;

            return ++destructionWaitSteps > MaxDestructionWaitSteps;
        }

        // Ticked by DestructionObjectTicker only while destruction jobs are in flight, so idle objects cost nothing.
        internal void ApplyScheduledDestruction()
        {
            destructionWaitSteps = 0;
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

                // A split leaves the old collider spanning both pieces, so never defer it.
                ApplyColliderPaths(immediate: wasSevered);

                Chipped?.Invoke(this);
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
