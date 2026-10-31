using System.Collections.Generic;
using CQC.Game.Destruction;
using CQC.Game.Physics;
using Unity.Collections;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Props
{
    /// <summary>
    /// Base class for props that do something: a shield recharge pad, a speed gate, a mine. Subclass it (in a runtime
    /// assembly), then add it to the prop's prefab like any component.
    /// Values set on the prefab reach every placed copy; change one copy in its Inspector to make it different.
    /// <para>
    /// Override the hooks you need: <see cref="OnTouchStart"/> / <see cref="OnTouching"/> / <see cref="OnTouchEnd"/>
    /// for bodies (ships, rocks) inside <see cref="TouchRadius"/>, <see cref="OnHit"/> when something hits the prop,
    /// and <see cref="OnCut"/> when shooting cuts a piece off. <see cref="TryUse"/> gives a simple cooldown.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(LevelProp))]
    public abstract class PropScript : MonoBehaviour
    {
        [SerializeField, Min(0f), Tooltip("How close a body's centre must be to count as touching, in world units. 0 uses the prop's size.")]
        private float touchRadius;
        [SerializeField, Min(0f), Tooltip("Seconds after TryUse succeeds before it can succeed again.")]
        private float cooldown = 5f;

        private readonly HashSet<Transform> m_Touching = new();
        private readonly HashSet<Transform> m_StillTouching = new();
        private readonly List<Transform> m_Left = new();
        private ImpactReceiver m_Receiver;
        private DestructionObject m_Destruction;
        private float m_ReadyTime;

        /// <summary>The placed prop this script belongs to.</summary>
        protected LevelProp Prop { get; private set; }

        /// <summary>Touch range in world units (the prop's half-width when the field is 0).</summary>
        public float TouchRadius
        {
            get
            {
                if (touchRadius > 0f)
                    return touchRadius;
                Sprite sprite = Prop != null ? Prop.Sprite : null;
                return sprite != null ? Mathf.Max(sprite.rect.width, sprite.rect.height) / sprite.pixelsPerUnit * 0.5f : PropUnits.ShipSize * 0.5f;
            }
        }

        /// <summary>True when the cooldown has run out.</summary>
        public bool IsReady => Time.time >= m_ReadyTime;

        /// <summary>Seconds until <see cref="IsReady"/>; 0 when ready.</summary>
        public float ReadyIn => Mathf.Max(0f, m_ReadyTime - Time.time);

        /// <summary>Seconds <see cref="TryUse"/> waits before it can succeed again.</summary>
        protected float Cooldown
        {
            get => cooldown;
            set => cooldown = Mathf.Max(0f, value);
        }

        /// <summary>Uses the prop if it is ready and starts the cooldown. False while cooling down.</summary>
        protected bool TryUse()
        {
            if (!IsReady)
                return false;
            m_ReadyTime = Time.time + cooldown;
            return true;
        }

        /// <summary>Makes the prop wait <paramref name="seconds"/> from now before it is ready, e.g. a delayed first use.</summary>
        protected void StartCooldown(float seconds)
        {
            m_ReadyTime = Time.time + Mathf.Max(0f, seconds);
        }

        /// <summary>A body came within <see cref="TouchRadius"/>. <paramref name="other"/> is the body's transform; look up your components on it (e.g. a ship's).</summary>
        protected virtual void OnTouchStart(Transform other) { }

        /// <summary>Every physics step while <paramref name="other"/> stays in range.</summary>
        protected virtual void OnTouching(Transform other) { }

        /// <summary><paramref name="other"/> left the range, or was destroyed.</summary>
        protected virtual void OnTouchEnd(Transform other) { }

        /// <summary>Something hit the prop (needs pixel destruction, or fracture without it).</summary>
        protected virtual void OnHit(ImpactInfo impact) { }

        /// <summary>Shooting cut a piece off the prop (needs pixel destruction).</summary>
        protected virtual void OnCut() { }

        /// <summary>Set false in a subclass that never uses touch, to skip the per-step overlap query.</summary>
        protected virtual bool UsesTouch => true;

        protected virtual void Awake()
        {
            Prop = GetComponent<LevelProp>();
            if (TryGetComponent(out m_Receiver))
                m_Receiver.Impacted += OnHit;
            if (TryGetComponent(out m_Destruction))
                m_Destruction.Severed += OnSevered;
        }

        protected virtual void OnDestroy()
        {
            if (m_Receiver != null)
                m_Receiver.Impacted -= OnHit;
            if (m_Destruction != null)
                m_Destruction.Severed -= OnSevered;
        }

        protected virtual void OnDisable()
        {
            foreach (Transform other in m_Touching)
                OnTouchEnd(other);
            m_Touching.Clear();
        }

        private void OnSevered(DestructionObject _) => OnCut();

        protected virtual void FixedUpdate()
        {
            if (!UsesTouch)
                return;

            PhysicsWorld world = PhysicsStepper2D.World;
            var geometry = new CircleGeometry { center = transform.position, radius = TouchRadius };
            var filter = new PhysicsQuery.QueryFilter(PhysicsMask.All, PhysicsMask.All, PhysicsWorld.IgnoreFilter.IgnoreTriggerShapes);
            m_StillTouching.Clear();
            using (var results = world.OverlapGeometry(geometry, filter, Allocator.Temp))
            {
                for (int i = 0; i < results.Length; i++)
                {
                    PhysicsBody body = results[i].shape.body;
                    if (!body.isValid)
                        continue;
                    Transform other = body.transformObject;
                    if (other == null || other == transform || other.GetComponentInParent<IProjectile>() != null)
                        continue;
                    m_StillTouching.Add(other);
                }
            }

            m_Left.Clear();
            foreach (Transform other in m_Touching)
            {
                if (!m_StillTouching.Contains(other))
                    m_Left.Add(other);
            }

            foreach (Transform other in m_Left)
            {
                m_Touching.Remove(other);
                OnTouchEnd(other);
            }

            foreach (Transform other in m_StillTouching)
            {
                if (m_Touching.Add(other))
                    OnTouchStart(other);
                OnTouching(other);
            }
        }

#if UNITY_EDITOR
        protected virtual void OnDrawGizmosSelected()
        {
            Prop ??= GetComponent<LevelProp>();
            UnityEditor.Handles.color = CQC.Game.UI.Palette.Superficial35Palette.Mint;
            UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.forward, TouchRadius, 2f);
        }
#endif
    }
}
