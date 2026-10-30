using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Props
{
    /// <summary>
    /// Gives a prop a slow, gently wobbling spin; <see cref="AsteroidSpinSystem"/> drives every copy in one job.
    /// Static bodies turn kinematic at runtime so they can rotate; dynamic ones are eased toward the spin. Either way
    /// the body only writes its Transform while a camera can see it. Each copy's spin comes from its placed position,
    /// so a level spins the same way every match.
    /// </summary>
    [RequireComponent(typeof(PhysicsPose))]
    public sealed class AsteroidSpin : MonoBehaviour
    {
        [SerializeField, Min(0f)]
        [Tooltip("Slowest spin, in degrees per second.")]
        private float minSpin = 2f;

        [SerializeField, Min(0f)]
        [Tooltip("Fastest spin, in degrees per second.")]
        private float maxSpin = 8f;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("How much the spin speeds up and slows down over time. 0 = steady.")]
        private float wobble = 0.35f;

        [SerializeField, Min(0.1f)]
        [Tooltip("Seconds for one speed-up and slow-down.")]
        private float wobblePeriod = 10f;

        private PhysicsPose pose;

        internal AsteroidSpinSystem.SpinParams Params { get; private set; }

        /// <summary>Radius that covers the art at any rotation, for checking whether a camera can see it.</summary>
        internal float CullRadius { get; private set; }

        /// <summary>Slot in <see cref="AsteroidSpinSystem"/>'s arrays while spinning, otherwise -1.</summary>
        internal int SystemIndex { get; set; } = -1;

        /// <summary>How the body writes its Transform while a camera can see it.</summary>
        internal PhysicsBody.TransformWriteMode ShownWriteMode { get; private set; } = PhysicsBody.TransformWriteMode.Current;

        private void Awake()
        {
            pose = GetComponent<PhysicsPose>();
            Params = CreateParams(transform.position, minSpin, maxSpin, wobble, wobblePeriod);

            // Physics Core writes Transforms in parallel per root hierarchy. A level's rocks all sit under one Props
            // group, which makes every write one serial batch, so spinning rocks leave it; the group only organises
            // the editor.
            transform.SetParent(null, true);
        }

        private void OnEnable()
        {
            AsteroidSpinSystem.Register(this);
        }

        private void OnDisable()
        {
            AsteroidSpinSystem.Unregister(this);
        }

        /// <summary>
        /// The body to spin, once it exists. A static body is switched to kinematic so it can turn; its spin is under
        /// 0.2° a step, too slow for interpolation to show, so it writes its current pose. Dynamic bodies keep
        /// reacting to hits, are eased back to their spin and keep their own write mode. Either stops writing its
        /// Transform until <see cref="AsteroidSpinSystem"/> finds it in view.
        /// </summary>
        internal bool TryPrepareBody(out PhysicsBody body)
        {
            body = pose != null ? pose.body : default;
            if (!body.isValid)
                return false;

            if (body.type == PhysicsBody.BodyType.Static)
                body.type = PhysicsBody.BodyType.Kinematic;
            else if (body.type == PhysicsBody.BodyType.Dynamic &&
                     body.transformWriteMode != PhysicsBody.TransformWriteMode.Off)
                ShownWriteMode = body.transformWriteMode;

            body.transformWriteMode = PhysicsBody.TransformWriteMode.Off;
            CullRadius = ArtRadius();
            return true;
        }

        private float ArtRadius()
        {
            if (!TryGetComponent(out SpriteRenderer spriteRenderer) || spriteRenderer.sprite == null)
                return 1f;

            Bounds bounds = spriteRenderer.sprite.bounds;
            Vector2 farthest = Vector2.Max(Abs(bounds.min), Abs(bounds.max));
            Vector3 scale = transform.lossyScale;
            return farthest.magnitude * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
        }

        private static Vector2 Abs(Vector3 value) => new(Mathf.Abs(value.x), Mathf.Abs(value.y));

        /// <summary>Deterministic spin for a copy placed at <paramref name="position"/>.</summary>
        internal static AsteroidSpinSystem.SpinParams CreateParams(Vector2 position, float minSpin, float maxSpin, float wobble, float wobblePeriod)
        {
            uint hash = Hash(position);
            float speed = Mathf.Lerp(minSpin, Mathf.Max(minSpin, maxSpin), Unit(hash));
            float direction = (hash & 1u) == 0u ? 1f : -1f;
            return new AsteroidSpinSystem.SpinParams
            {
                BaseSpin = speed * direction,
                Wobble = wobble,
                Frequency = 2f * Mathf.PI / Mathf.Max(0.1f, wobblePeriod),
                Phase = Unit(hash * 747796405u + 2891336453u) * 2f * Mathf.PI
            };
        }

        private static uint Hash(Vector2 position)
        {
            uint x = (uint)Mathf.RoundToInt(position.x * 100f);
            uint y = (uint)Mathf.RoundToInt(position.y * 100f);
            uint h = x * 73856093u ^ y * 19349663u;
            h ^= h >> 16;
            h *= 0x7feb352du;
            h ^= h >> 15;
            h *= 0x846ca68bu;
            h ^= h >> 16;
            return h;
        }

        private static float Unit(uint hash) => (hash >> 8) * (1f / 16777216f);
    }
}
