using CQC.Game.UI.Palette;
using DG.Tweening;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// A ship's shield bubble. Invisible during normal play: each shot the shield soaks lights a thin arc of the bubble's rim
    /// where it landed, fading out to the sides (brighter for the hit that breaks it), pops a light there and jolts the
    /// pilot's own view (the shooter's gets a small tap). When a broken shield comes back
    /// online the whole rim flashes, a ring pulses out with a light.
    /// The bubble is a quad drawn with the CQC/Ship/Shield shader, only enabled while something is showing.
    /// Tune it with a <see cref="ShipShieldJuice"/>.
    /// </summary>
    public sealed class ShipShieldFx : MonoBehaviour
    {
        private const int HitCount = 4;
        private const int SortingOrder = 50;

        [NoAutoStaticsCleanup] private static readonly int s_HitsId = Shader.PropertyToID("_Hits");
        [NoAutoStaticsCleanup] private static readonly int s_FlashId = Shader.PropertyToID("_Flash");
        [NoAutoStaticsCleanup] private static readonly int s_ColorId = Shader.PropertyToID("_Color");
        [NoAutoStaticsCleanup] private static readonly int s_CoreColorId = Shader.PropertyToID("_CoreColor");
        [NoAutoStaticsCleanup] private static readonly int s_ExtentId = Shader.PropertyToID("_Extent");

        // Everything here is optional: empty fields fall back to the shared ShipLifecycleFxSettings and the ship's own parts.
        [SerializeField] private ShipHealth health;
        [SerializeField, Tooltip("Leave empty for the shared look.")] private ShipShieldJuice juice;
        [SerializeField, Tooltip("Sizes and sorts the bubble. Empty = the ship's hull sprite.")] private SpriteRenderer hull;

        private readonly Vector4[] m_Hits = new Vector4[HitCount];
        private readonly float[] m_HitStart = new float[HitCount];
        private int m_NextHit;
        private float m_Flash;
        private float m_Radius = 1f;
        private float m_Extent = 1.25f;
        private Mesh m_Quad;
        private MeshRenderer m_Bubble;
        private MaterialPropertyBlock m_Block;
        private WorldFxPool m_Fx;
        private ShipCameraShake m_Shake;

        private void Awake()
        {
            ResolveDefaults();
            if (juice == null || juice.material == null || hull == null)
                return;

            for (int i = 0; i < HitCount; i++)
                m_Hits[i] = new Vector4(0f, 1f, 1f, 0f);

            Vector2 size = Vector2.Scale(hull.sprite.bounds.extents, hull.transform.lossyScale);
            m_Radius = Mathf.Max(size.x, size.y) * juice.radiusScale;
            m_Extent = juice.material.HasFloat(s_ExtentId) ? juice.material.GetFloat(s_ExtentId) : 1.25f;
            BuildBubble();
            m_Fx = new WorldFxPool($"{name} Shield FX", gameObject.scene, 1, 2, SortingOrder);
            m_Shake = ShipCameraShake.Of(gameObject);
        }

        private void ResolveDefaults()
        {
            ShipLifecycleFxGlobalSettings.TryGetSettings(out ShipLifecycleFxSettings shared);
            if (juice == null && shared != null)
                juice = shared.shieldJuice;
            TryGetComponent(out ShipLifecycle lifecycle);
            if (health == null)
                health = lifecycle != null && lifecycle.Health != null ? lifecycle.Health : GetComponentInChildren<ShipHealth>(true);
            if (hull == null && lifecycle != null)
                hull = ShipLifecycleRig.FindHull(lifecycle);
            if (hull != null && hull.sprite == null)
                hull = null;
        }

        private void OnEnable()
        {
            if (health == null)
                return;
            health.ShieldDamaged += OnShieldDamaged;
            health.ShieldRestored += OnShieldRestored;
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.ShieldDamaged -= OnShieldDamaged;
                health.ShieldRestored -= OnShieldRestored;
            }
            Clear();
        }

        private void OnDestroy()
        {
            DOTween.Kill(this);
            m_Fx?.Dispose();
            if (m_Bubble != null)
                Destroy(m_Bubble.gameObject);
            if (m_Quad != null)
                Destroy(m_Quad);
        }

        private void OnShieldDamaged(ShipDamage hit)
        {
            if (m_Bubble == null)
                return;

            Vector2 centre = health.transform.position;
            Vector2 toImpact = hit.Point - centre;
            if (toImpact.sqrMagnitude < 1e-4f)
                toImpact = -hit.Direction;
            if (toImpact.sqrMagnitude < 1e-4f)
                toImpact = Vector2.up;
            toImpact.Normalize();

            var j = juice;
            bool broke = !health.Shield.IsOnline;
            float strength = broke ? j.breakStrength : j.hitStrength;
            m_Hits[m_NextHit] = new Vector4(toImpact.x, toImpact.y, 0f, strength);
            m_HitStart[m_NextHit] = Time.time;
            m_NextHit = (m_NextHit + 1) % HitCount;
            m_Bubble.enabled = true;

            Vector2 rim = centre + toImpact * m_Radius;
            if (j.hitLightIntensity > 0f)
                m_Fx.Light(rim, Superficial35PaletteUtility.Get(j.colour), j.hitLightIntensity * strength, j.hitLightRadius,
                    0.02f, j.hitLightTime, 0f);

            Vector2 push = -toImpact;
            if (m_Shake != null)
                m_Shake.Shake(push, broke ? j.breakShake : j.hitShake, j.shakeCooldown);
            if (j.shooterShake > 0f)
            {
                var shooter = ShipCameraShake.Of(hit.Instigator);
                if (shooter != null && shooter != m_Shake)
                    shooter.Shake(push, j.shooterShake, j.shakeCooldown);
            }
        }

        private void OnShieldRestored()
        {
            if (m_Bubble == null)
                return;

            var j = juice;
            DOTween.Kill(this);
            m_Flash = j.onlineFlash;
            m_Bubble.enabled = true;
            DOTween.To(() => m_Flash, v => m_Flash = v, 0f, j.onlineFlashTime).SetEase(Ease.OutCubic).SetId(this).SetLink(gameObject);

            Vector2 point = health.transform.position;
            Color colour = Superficial35PaletteUtility.Get(j.colour);
            m_Fx.Ring(point, m_Radius, m_Radius * j.onlineRingScale, m_Radius * j.onlineRingStroke, colour * j.glow,
                j.onlineRingTime, 0f, Ease.OutCubic);
            m_Fx.Light(point, colour, j.onlineLightIntensity, j.onlineLightRadius, 0.03f, j.onlineLightTime, 0f);
        }

        private void LateUpdate()
        {
            if (m_Bubble == null || !m_Bubble.enabled)
                return;

            float now = Time.time;
            bool showing = m_Flash > 0.001f;
            for (int i = 0; i < HitCount; i++)
            {
                float age = Mathf.Clamp01((now - m_HitStart[i]) / juice.hitTime);
                m_Hits[i].z = age;
                showing |= age < 1f && m_Hits[i].w > 0f;
            }

            if (!showing)
            {
                Clear();
                return;
            }

            // Upright and centred on the ship, whichever way it faces.
            m_Bubble.transform.SetPositionAndRotation(health.transform.position, Quaternion.identity);
            m_Block.SetVectorArray(s_HitsId, m_Hits);
            m_Block.SetFloat(s_FlashId, m_Flash);
            m_Bubble.SetPropertyBlock(m_Block);
        }

        private void Clear()
        {
            for (int i = 0; i < HitCount; i++)
                m_Hits[i].w = 0f;
            m_Flash = 0f;
            if (m_Bubble != null)
                m_Bubble.enabled = false;
        }

        // A quad the bubble's shader fills, sized so the rim sits at the bubble radius with room for the glow outside it.
        private void BuildBubble()
        {
            float half = m_Radius * m_Extent;
            m_Quad = new Mesh { name = "Shield Quad" };
            m_Quad.SetVertices(new[]
            {
                new Vector3(-half, -half), new Vector3(-half, half), new Vector3(half, half), new Vector3(half, -half)
            });
            m_Quad.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            m_Quad.SetTriangles(new[] { 0, 1, 2, 2, 3, 0 }, 0);
            m_Quad.RecalculateBounds();

            var go = new GameObject($"{name} Shield");
            // Under the ship's visuals so it hides with them, but never inheriting their rotation or scale.
            Transform parent = hull.transform.parent != null ? hull.transform.parent : transform;
            go.transform.SetParent(parent, false);
            float parentScale = parent.lossyScale.x;
            go.transform.localScale = Vector3.one / (Mathf.Abs(parentScale) > 1e-4f ? parentScale : 1f);
            go.AddComponent<MeshFilter>().sharedMesh = m_Quad;
            m_Bubble = go.AddComponent<MeshRenderer>();
            m_Bubble.sharedMaterial = juice.material;
            m_Bubble.sortingLayerID = hull.sortingLayerID;
            m_Bubble.sortingOrder = hull.sortingOrder + juice.sortingOffset;
            m_Bubble.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Bubble.receiveShadows = false;
            m_Bubble.enabled = false;

            m_Block = new MaterialPropertyBlock();
            m_Block.SetColor(s_ColorId, Superficial35PaletteUtility.Get(juice.colour) * juice.glow);
            m_Block.SetColor(s_CoreColorId, Superficial35PaletteUtility.Get(juice.impactColour) * juice.glow);
            m_Block.SetVectorArray(s_HitsId, m_Hits);
            m_Block.SetFloat(s_FlashId, 0f);
            m_Bubble.SetPropertyBlock(m_Block);
        }
    }
}
