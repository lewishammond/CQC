using CQC.Game.Settings;
using CQC.Game.Physics;
using CQC.Game.Ship;
using DG.Tweening;
using Shapes;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CQC.Game.UI.DamageNumbers
{
    /// <summary>
    /// Damage numbers for one ship. Each bursts out of the impact point with a white flash and a springy overshoot, hops
    /// up to a slot above the ship (upright, following it), holds and blinks out, stepping on a pixel grid. Digits are
    /// chunky pixel-font text with a hard outline and a dark drop, in one palette swatch per hit size (Red for the kill). Every hit throws square sparks and a white
    /// cross flash; Accent hits add a ring shockwave and a light pulse, and the hit that kills slams in with two rings.
    /// Quick follow-ups count up on the number already showing; later hits stack a new number under the older ones. Hits the
    /// shield soaked get their own numbers in the shield colour, so a hit that breaks through shows one of each.
    /// Everything is built in code from <see cref="DamageNumberJuice"/> as pooled components, so a hit allocates nothing.
    /// </summary>
    public sealed class DamageNumberDrawer : MonoBehaviour
    {
        private const int PoolSize = 4;
        private const int RingPool = 3;
        private const int LightPool = 2;
        private const int SparkPool = 32;
        private const int CrossPool = 3;
        // Springs step at no more than this, so they stay stable when the frame rate dips.
        private const float SpringStep = 1f / 120f;
        // TMP sizes are ~10 per world unit.
        private const float FontPerUnit = 10f;

        [SerializeField] private ShipHealth health;
        [SerializeField] private DamageNumberJuice juice;

        private enum Tier { Normal, Accent, Climax }

        private sealed class Number
        {
            public GameObject Root;
            public TextMeshPro Text;
            public Material Material;

            public bool Alive;
            public Tier Tier;
            public DamageNumberJuice.Tier Colors;
            public float Total;
            public int ShownValue = -1;
            public float LastHit;
            public float HoldUntil;
            public int Stack;
            public float Height;
            public float Severity;
            public bool Lethal;
            public bool Shielded;
            public bool Slamming;
            public int Face = -1;
            public Vector2 From;
            public float Scale;
            public float ScaleVelocity;

            // Animated by tweens.
            public float Hop;
            public float Shown;
            public float StackOffset;
        }

        private sealed class Spark
        {
            public Rectangle Shape;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Age;
            public float Lifetime;
        }

        private sealed class Cross
        {
            public Rectangle Horizontal;
            public Rectangle Vertical;
            public float Until;
        }

        private sealed class Shock
        {
            public Disc Ring;
            public Vector2 Point;
            public float Radius;
            public float Progress;
            public Color Color;
        }

        private readonly Number[] m_Numbers = new Number[PoolSize];
        private readonly Spark[] m_Sparks = new Spark[SparkPool];
        private readonly Cross[] m_Crosses = new Cross[CrossPool];
        private readonly Shock[] m_Rings = new Shock[RingPool];
        private readonly Light2D[] m_Lights = new Light2D[LightPool];
        private Transform m_PoolRoot;
        private int m_NextSpark;
        private int m_NextCross;
        private int m_NextRing;
        private int m_NextLight;

        private object TweenId => this;

        private void Awake()
        {
            // Numbers and effects follow the ship's position but never its rotation, so they live outside its hierarchy.
            m_PoolRoot = new GameObject($"{name} Damage Numbers").transform;
        }

        private void OnEnable()
        {
            if (health == null)
                return;
            health.Damaged += OnDamaged;
            health.ShieldDamaged += OnDamaged;
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.ShieldDamaged -= OnDamaged;
            }
            DOTween.Kill(TweenId);
            foreach (var number in m_Numbers)
                Release(number);
            foreach (var spark in m_Sparks)
            {
                if (spark?.Shape != null)
                    spark.Shape.enabled = false;
            }
        }

        private void OnDestroy()
        {
            DOTween.Kill(TweenId);
            foreach (var number in m_Numbers)
            {
                if (number?.Material != null)
                    Destroy(number.Material);
            }

            if (m_PoolRoot != null)
                Destroy(m_PoolRoot.gameObject);
        }

        private void OnDamaged(ShipDamage hit) => Show(hit);

        /// <summary>Shows <paramref name="hit"/>: counts up on the number already showing for a quick follow-up, else
        /// pops a new one out of the impact.</summary>
        public void Show(ShipDamage hit)
        {
            if (juice == null || hit.Amount <= 0f || !AccessibilitySettings.DamageNumbers)
                return;

            var j = juice;
            float now = Time.unscaledTime;
            bool lethal = hit.Critical || hit.Fatal;
            Vector2 away = hit.Direction.sqrMagnitude > 1e-4f ? hit.Direction.normalized : Vector2.up;

            Number number = FindCombo(now, hit.Shielded);
            bool combo = number != null;
            if (!combo)
            {
                number = Claim();
                number.Shielded = hit.Shielded;
                number.From = hit.Point;
                number.Hop = 0f;
                number.Scale = 0f;
                number.ScaleVelocity = 0f;
                DOTween.To(() => number.Hop, v => number.Hop = v, 1f, j.hopTime).SetEase(Ease.OutCubic)
                    .SetUpdate(true).SetId(TweenId).SetLink(gameObject);
            }

            float countFrom = number.Shown;
            number.Total += hit.Amount;
            number.Lethal |= lethal;
            number.LastHit = now;
            Restyle(number, hit.MaxHealth);

            DOTween.Kill(number.Text);
            DOTween.To(() => number.Shown, v => number.Shown = v, number.Total, combo ? j.countUpTime : 0f)
                .SetEase(Ease.OutCubic).SetUpdate(true).SetId(number.Text).SetLink(gameObject);

            if (number.Tier == Tier.Climax && !number.Slamming)
            {
                // The kill slams in once, like GO, instead of springing.
                number.Slamming = true;
                number.Scale = j.climaxSlam;
                number.ScaleVelocity = 0f;
                DOTween.To(() => number.Scale, v => number.Scale = v, 1f, j.climaxSlamTime).SetEase(Ease.OutBack)
                    .SetUpdate(true).SetId(number).SetLink(gameObject)
                    .OnComplete(() => number.Slamming = false);
            }
            else if (!number.Slamming)
            {
                number.ScaleVelocity += combo ? j.comboKick : j.popKick * (1f + number.Severity * 0.5f);
            }

            float hold = number.Tier switch
            {
                Tier.Climax => j.climaxHold,
                Tier.Accent => j.accentHold,
                _ => j.normalHold,
            };
            number.HoldUntil = now + j.hopTime + hold;
            Impact(hit.Point, away, number);
        }

        // Size, colours and tier follow the running total, so a combo grows and heats up.
        private void Restyle(Number number, float maxHealth)
        {
            var j = juice;
            float fraction = maxHealth > 0f ? number.Total / maxHealth : 0f;
            number.Severity = number.Lethal ? 1f : Mathf.Clamp01(fraction / j.fullSizeAt);
            number.Tier = number.Lethal ? Tier.Climax : fraction >= j.accentFrom && !number.Shielded ? Tier.Accent : Tier.Normal;
            number.Colors = number.Lethal ? j.lethal : number.Shielded ? j.shield : TierFor(fraction);
            number.Height = Mathf.Lerp(j.minHeight, j.maxHeight, Mathf.Sqrt(number.Severity)) * (number.Lethal ? j.lethalScale : 1f);
            number.Text.fontSize = number.Height * FontPerUnit;
            number.Material.SetColor(ShaderUtilities.ID_UnderlayColor, number.Colors.extrude);
            number.Face = -1;
        }

        private DamageNumberJuice.Tier TierFor(float fraction)
        {
            var tiers = juice.tiers;
            if (tiers == null || tiers.Length == 0)
                return juice.lethal;
            var tier = tiers[0];
            for (int i = 1; i < tiers.Length; i++)
            {
                if (fraction >= tiers[i].from)
                    tier = tiers[i];
            }

            return tier;
        }

        // The newest live number of the same kind (shield or hull) still inside the combo window.
        private Number FindCombo(float now, bool shielded)
        {
            Number found = null;
            foreach (var number in m_Numbers)
            {
                if (number == null || !number.Alive || number.Shielded != shielded || now - number.LastHit > juice.comboWindow)
                    continue;
                if (found == null || number.Stack < found.Stack)
                    found = number;
            }

            return found;
        }

        // A fresh number at the bottom of the stack; older ones move up a slot, and the oldest makes way if all are busy.
        private Number Claim()
        {
            Number free = null;
            Number oldest = null;
            for (int i = 0; i < PoolSize; i++)
            {
                m_Numbers[i] ??= BuildNumber(i);
                var number = m_Numbers[i];
                if (!number.Alive)
                    free ??= number;
                else if (oldest == null || number.Stack > oldest.Stack)
                    oldest = number;
            }

            free ??= oldest;
            DOTween.Kill(free);
            DOTween.Kill(free.Text);

            foreach (var number in m_Numbers)
            {
                if (!number.Alive || number == free)
                    continue;
                number.Stack++;
                var n = number;
                DOTween.To(() => n.StackOffset, v => n.StackOffset = v, n.Stack * juice.stackSpacing, juice.hopTime)
                    .SetEase(Ease.OutCubic).SetUpdate(true).SetId(TweenId).SetLink(gameObject);
            }

            free.Alive = true;
            free.Stack = 0;
            free.StackOffset = 0f;
            free.Total = 0f;
            free.Shown = 0f;
            free.ShownValue = -1;
            free.Lethal = false;
            free.Shielded = false;
            free.Slamming = false;
            free.Root.SetActive(true);
            free.Text.enabled = true;
            return free;
        }

        private static void Release(Number number)
        {
            if (number == null)
                return;
            number.Alive = false;
            // The pool root lives outside the ship, so on scene unload it can be destroyed before this OnDisable runs.
            if (number.Root != null)
                number.Root.SetActive(false);
        }

        // The impact: sparks and a cross flash on every hit; rings and light for Accent and lethal hits.
        private void Impact(Vector2 point, Vector2 away, Number number)
        {
            var j = juice;
            var colors = number.Colors;
            int sparks = Mathf.RoundToInt(Mathf.Lerp(j.minSparks, j.maxSparks, number.Severity));
            for (int i = 0; i < sparks; i++)
            {
                m_Sparks[m_NextSpark] ??= new Spark { Shape = BuildRectangle("Damage Spark", j.sortingOrder - 1) };
                var spark = m_Sparks[m_NextSpark];
                m_NextSpark = (m_NextSpark + 1) % SparkPool;
                spark.Position = point;
                spark.Velocity = Rotate(away, Random.Range(-j.sparkFan, j.sparkFan)) * (j.sparkSpeed * Random.Range(0.4f, 1.2f));
                spark.Age = 0f;
                spark.Lifetime = j.sparkLifetime * Random.Range(0.6f, 1.3f);
                spark.Shape.Color = i % 3 == 0 ? j.flashColor : i % 3 == 1 ? colors.face : colors.extrude;
                spark.Shape.enabled = true;
            }

            m_Crosses[m_NextCross] ??= new Cross
            {
                Horizontal = BuildRectangle("Damage Cross", j.sortingOrder - 1),
                Vertical = BuildRectangle("Damage Cross", j.sortingOrder - 1),
            };
            var cross = m_Crosses[m_NextCross];
            m_NextCross = (m_NextCross + 1) % CrossPool;
            float arm = j.crossSize * (1f + number.Severity);
            cross.Horizontal.transform.position = Snap(point);
            cross.Vertical.transform.position = Snap(point);
            cross.Horizontal.Width = arm;
            cross.Horizontal.Height = j.crossStroke;
            cross.Vertical.Width = j.crossStroke;
            cross.Vertical.Height = arm;
            cross.Horizontal.Color = j.flashColor;
            cross.Vertical.Color = j.flashColor;
            cross.Horizontal.enabled = true;
            cross.Vertical.enabled = true;
            cross.Until = Time.unscaledTime + j.crossFlashTime;

            if (number.Tier == Tier.Normal)
                return;
            FireRing(point, j.ringRadius * (1f + number.Severity), 0f, dashed: false, colors.face);
            if (number.Tier == Tier.Climax)
                FireRing(point, j.ringRadius * 1.6f, j.climaxRingStagger, dashed: true, j.flashColor);
            if (j.impactLight)
                PulseLight(point, number.Tier == Tier.Climax ? 1.6f : 1f, colors.face);
        }

        private void FireRing(Vector2 point, float radius, float delay, bool dashed, Color color)
        {
            m_Rings[m_NextRing] ??= new Shock { Ring = BuildRing() };
            var shock = m_Rings[m_NextRing];
            m_NextRing = (m_NextRing + 1) % RingPool;

            DOTween.Kill(shock);
            shock.Point = point;
            shock.Radius = radius;
            shock.Color = color;
            shock.Progress = 0f;
            shock.Ring.Dashed = dashed;
            shock.Ring.enabled = false;
            DOTween.To(() => shock.Progress, v => shock.Progress = v, 1f, juice.ringTime).SetEase(Ease.OutCubic)
                .SetDelay(delay).SetUpdate(true).SetId(shock).SetLink(gameObject)
                .OnStart(() => shock.Ring.enabled = true)
                .OnComplete(() => shock.Ring.enabled = false);
        }

        private void PulseLight(Vector2 point, float strength, Color color)
        {
            var j = juice;
            m_Lights[m_NextLight] ??= BuildLight();
            var light = m_Lights[m_NextLight];
            m_NextLight = (m_NextLight + 1) % LightPool;

            DOTween.Kill(light);
            light.transform.position = point;
            light.color = color;
            light.pointLightOuterRadius = j.lightRadius * strength;
            light.enabled = true;
            light.intensity = 0f;
            DOTween.Sequence().SetUpdate(true).SetId(light).SetLink(gameObject)
                .Append(DOTween.To(() => light.intensity, v => light.intensity = v, j.lightIntensity * strength, 0.05f))
                .Append(DOTween.To(() => light.intensity, v => light.intensity = v, 0f, j.lightTime).SetEase(Ease.OutCubic))
                .OnComplete(() => light.enabled = false);
        }

        private void LateUpdate()
        {
            if (juice == null || health == null)
                return;

            var j = juice;
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;
            Vector2 anchor = (Vector2)health.transform.position + Vector2.up * j.anchorHeight;

            foreach (var number in m_Numbers)
            {
                if (number != null && number.Alive)
                    UpdateNumber(number, anchor, now, dt);
            }

            float drag = Mathf.Exp(-5f * dt);
            foreach (var spark in m_Sparks)
            {
                if (spark == null || !spark.Shape.enabled)
                    continue;
                spark.Age += dt;
                if (spark.Age >= spark.Lifetime)
                {
                    spark.Shape.enabled = false;
                    continue;
                }

                spark.Velocity *= drag;
                spark.Position += spark.Velocity * dt;
                // Square pixels that shrink in three steps.
                float size = j.sparkSize * Mathf.Ceil((1f - spark.Age / spark.Lifetime) * 3f) / 3f;
                spark.Shape.transform.position = Snap(spark.Position);
                spark.Shape.Width = size;
                spark.Shape.Height = size;
            }

            foreach (var cross in m_Crosses)
            {
                if (cross != null && cross.Horizontal.enabled && now >= cross.Until)
                {
                    cross.Horizontal.enabled = false;
                    cross.Vertical.enabled = false;
                }
            }

            foreach (var shock in m_Rings)
            {
                if (shock == null || !shock.Ring.enabled)
                    continue;
                float t = shock.Progress;
                shock.Ring.transform.position = Snap(shock.Point);
                shock.Ring.Radius = SnapLength(shock.Radius * Mathf.Lerp(1f, j.ringScale, t));
                // The stroke thins in steps rather than smoothly.
                float thin = Mathf.Ceil((1f - t) * j.ringSteps) / j.ringSteps;
                shock.Ring.Thickness = Mathf.Max(0.001f, shock.Radius * j.ringStroke * thin);
                shock.Ring.Color = WithAlpha(shock.Color, j.ringAlpha * (1f - t));
            }
        }

        private void UpdateNumber(Number number, Vector2 anchor, float now, float dt)
        {
            var j = juice;
            float leaving = now - number.HoldUntil;
            if (leaving >= j.exitTime)
            {
                Release(number);
                return;
            }

            if (!number.Slamming)
            {
                for (float left = dt; left > 0f; left -= SpringStep)
                {
                    float step = Mathf.Min(left, SpringStep);
                    number.ScaleVelocity += (j.popStiffness * (1f - number.Scale) - j.popDamping * number.ScaleVelocity) * step;
                    number.Scale += number.ScaleVelocity * step;
                }
            }

            int value = Mathf.Max(1, Mathf.CeilToInt(number.Shown));
            if (value != number.ShownValue)
            {
                number.ShownValue = value;
                number.Text.SetText("{0}", value);
            }

            Vector2 slot = anchor + Vector2.up * number.StackOffset;
            number.Root.transform.SetPositionAndRotation(Snap(Vector2.LerpUnclamped(number.From, slot, number.Hop)), Quaternion.identity);
            float scale = j.scaleStep > 0f ? Mathf.Round(number.Scale / j.scaleStep) * j.scaleStep : number.Scale;
            number.Root.transform.localScale = Vector3.one * Mathf.Max(0f, scale);

            // White as it pops (and on every follow-up), strobing white when lethal, then its two-tone face.
            float age = now - number.LastHit;
            bool flash = age < j.flashTime || (number.Lethal && (int)(age * j.lethalStrobe * 2f) % 2 == 1);
            int face = flash ? 1 : 0;
            if (face != number.Face)
            {
                number.Face = face;
                number.Text.color = flash ? j.flashColor : number.Colors.face;
            }
            number.Text.enabled = leaving < 0f || (int)(leaving * j.blinkRate) % 2 == 0;
        }

        private Number BuildNumber(int index)
        {
            var j = juice;
            var number = new Number { Root = new GameObject($"Damage Number {index}") };
            number.Root.transform.SetParent(m_PoolRoot, false);

            number.Text = number.Root.AddComponent<TextMeshPro>();
            if (j.font != null)
                number.Text.font = j.font;
            number.Text.alignment = TextAlignmentOptions.CenterGeoAligned;
            number.Text.textWrappingMode = TextWrappingModes.NoWrap;
            number.Text.rectTransform.sizeDelta = Vector2.zero;
            number.Text.sortingOrder = j.sortingOrder;
            number.Text.color = j.flashColor;

            // Chunky digits: a hard outline and a solid drop underneath, on this number's own material.
            number.Material = new Material(number.Text.fontSharedMaterial) { name = "Damage Number" };
            number.Material.EnableKeyword(ShaderUtilities.Keyword_Outline);
            number.Material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            number.Material.SetFloat(ShaderUtilities.ID_OutlineWidth, j.outlineWidth);
            number.Material.SetColor(ShaderUtilities.ID_OutlineColor, j.outlineColor);
            number.Material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            number.Material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, j.extrudeOffset);
            number.Material.SetFloat(ShaderUtilities.ID_UnderlayDilate, j.extrudeDilate);
            number.Material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
            number.Material.SetFloat(ShaderUtilities.ID_Sharpness, j.sharpness);
            number.Text.fontSharedMaterial = number.Material;
            number.Text.UpdateMeshPadding();

            number.Root.SetActive(false);
            return number;
        }

        private Rectangle BuildRectangle(string objectName, int order)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(m_PoolRoot, false);
            var rect = go.AddComponent<Rectangle>();
            rect.Type = Rectangle.RectangleType.HardSolid;
            rect.SortingOrder = order;
            rect.enabled = false;
            return rect;
        }

        private Disc BuildRing()
        {
            var go = new GameObject("Damage Shockwave");
            go.transform.SetParent(m_PoolRoot, false);
            var disc = go.AddComponent<Disc>();
            disc.Type = DiscType.Ring;
            disc.RadiusSpace = ThicknessSpace.Meters;
            disc.ThicknessSpace = ThicknessSpace.Meters;
            disc.SortingOrder = juice.sortingOrder - 2;
            disc.ZTest = UnityEngine.Rendering.CompareFunction.Always;
            disc.DashType = DashType.Basic;
            disc.DashSpace = DashSpace.FixedCount;
            disc.DashSize = juice.ringDashes;
            disc.DashSpacing = 0.45f;
            disc.DashSnap = DashSnapping.Tiling;
            disc.enabled = false;
            return disc;
        }

        private Light2D BuildLight()
        {
            var go = new GameObject("Damage Light");
            go.transform.SetParent(m_PoolRoot, false);
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.intensity = 0f;
            light.pointLightInnerRadius = 0f;
            var layers = SortingLayer.layers;
            var ids = new int[layers.Length];
            for (int i = 0; i < layers.Length; i++)
                ids[i] = layers[i].id;
            light.targetSortingLayers = ids;
            light.enabled = false;
            return light;
        }

        private Vector2 Snap(Vector2 point)
        {
            float pixel = juice.pixelSize;
            return pixel > 0f ? new Vector2(Mathf.Round(point.x / pixel) * pixel, Mathf.Round(point.y / pixel) * pixel) : point;
        }

        private float SnapLength(float length)
        {
            float pixel = juice.pixelSize;
            return pixel > 0f ? Mathf.Max(pixel, Mathf.Round(length / pixel) * pixel) : length;
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a *= Mathf.Clamp01(alpha);
            return color;
        }

        [ContextMenu("Preview/Normal Hit")]
        private void PreviewNormal() => Preview(0.08f, false);

        [ContextMenu("Preview/Accent Hit")]
        private void PreviewAccent() => Preview(0.3f, false);

        [ContextMenu("Preview/Lethal Hit")]
        private void PreviewLethal() => Preview(0.8f, true);

        [ContextMenu("Preview/Shield Hit")]
        private void PreviewShield() => Preview(0.08f, false, shielded: true);

        private void Preview(float fraction, bool lethal, bool shielded = false)
        {
            float max = health != null && health.Max > 0f ? health.Max : 100f;
            Vector2 away = Random.insideUnitCircle.normalized;
            Show(new ShipDamage(max * fraction, shielded ? ImpactSource.Bullet : ImpactSource.Wall,
                (Vector2)transform.position - away * 0.5f, away, lethal, lethal, max, shielded: shielded));
        }
    }
}
