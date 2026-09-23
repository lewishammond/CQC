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
            "Optional callback invoked after pixel destruction disconnects the " +
            "remaining opaque sprite into additional separate regions.")]
        private UnityEvent onSevered = new();
        
        private DestructionObjectSettings settings;
        private DestructionMap m_DestructionMap;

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

            if (targetArea == null)
                targetArea = GetComponent<PhysicsArea>();

            RouteContactCallbacks(targetArea);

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
