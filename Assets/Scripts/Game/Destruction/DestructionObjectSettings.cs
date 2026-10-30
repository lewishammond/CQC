using UnityEngine.AddressableAssets;
using UnityEngine;

namespace CQC.Game.Destruction
{
    [CreateAssetMenu(
        fileName = "Destruction Object Settings",
        menuName = "CQC/World/Destruction Object Settings",
        order = -938)]
    public sealed class DestructionObjectSettings : ScriptableObject
    {
        [Header("Damage Shape")]
        [SerializeField, Min(0.01f)]
        [Tooltip("Radius of the damaged area in world units.")]
        private float destructionRadius = 0.35f;

        [SerializeField, Min(0.001f)]
        [Tooltip("Approximate world-space size of each square destruction pixel.")]
        private float destructionPixelSize = 0.08f;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("How ragged a shot's hole is: how far its rim wobbles in and out, as a fraction of its radius. 0 = perfect circle.")]
        private float edgeRoughness = 0.35f;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("How ragged a hole from a collision (ramming, scraping) is. 0 = perfect circle.")]
        private float collisionEdgeRoughness = 0.55f;

        [SerializeField, Range(1f, 4f)]
        [Tooltip("How much a collision hole stretches along the struck surface into a gouge. 1 = round.")]
        private float collisionElongation = 1.8f;

        [Header("Collision Sampling")]
        [SerializeField, Min(0.001f)]
        [Tooltip("World-space radius used to find the nearest opaque impact pixel.")]
        private float collisionSearchRadius = 0.1f;

        [SerializeField, Range(1, 255)]
        [Tooltip("Minimum source alpha that counts as solid.")]
        private int alphaThreshold = 1;

        [Header("Impact Browning")]
        [SerializeField]
        [Tooltip("Colour that surviving pixels beside newly destroyed pixels move toward.")]
        private Color browningColor = new(0.36f, 0.16f, 0.05f, 1f);

        [SerializeField, Range(0f, 1f)]
        [Tooltip("Amount adjacent pixels move toward the browning colour per shot.")]
        private float browningStrength = 0.15f;

        [SerializeField, Min(0f)]
        [Tooltip(
            "Browning radius in world units. Strength falls off with distance.")]
        private float browningRadius = 0.08f;

        [Header("Impact Crater (Height-Lit Sprites)")]
        [SerializeField, Range(0f, 1f)]
        [Tooltip(
            "How far surviving pixels beside newly destroyed pixels sink, as a fraction " +
            "of the full height range, per shot. Only used when the sprite has a _HeightMap.")]
        private float craterDepth = 0.2f;

        [SerializeField, Min(0f)]
        [Tooltip("Crater rim radius in world units. Depth falls off with distance.")]
        private float craterRadius = 0.12f;

        [Header("Collision Particles")]
        [SerializeField]
        [Tooltip(
            "Addressable CPU particle spawner used by the shared collision emitter. " +
            "The prefab must also be configured in PrefabPoolManager.")]
        private AssetReferenceGameObject collisionParticleSpawnerPrefab;

        [SerializeField, Min(1)]
        [Tooltip("Particles emitted by the collision particle spawner for each destroyed impact pixel.")]
        private int collisionParticleBurstCount = 24;

        public float DestructionRadius => Mathf.Max(0.01f, destructionRadius);
        public float DestructionPixelSize => Mathf.Max(0.001f, destructionPixelSize);
        public float EdgeRoughness => Mathf.Clamp01(edgeRoughness);
        public float CollisionEdgeRoughness => Mathf.Clamp01(collisionEdgeRoughness);
        public float CollisionElongation => Mathf.Max(1f, collisionElongation);
        public float CollisionSearchRadius => Mathf.Max(0.001f, collisionSearchRadius);
        public byte AlphaThreshold => (byte)Mathf.Clamp(alphaThreshold, 1, 255);
        public Color32 BrowningColor => browningColor;
        public float BrowningStrength => Mathf.Clamp01(browningStrength);
        public float BrowningRadius => Mathf.Max(0f, browningRadius);
        public float CraterDepth => Mathf.Clamp01(craterDepth);
        public float CraterRadius => Mathf.Max(0f, craterRadius);
        public AssetReferenceGameObject CollisionParticleSpawnerPrefab => collisionParticleSpawnerPrefab;
        public int CollisionParticleBurstCount => Mathf.Max(1, collisionParticleBurstCount);
    }
}
