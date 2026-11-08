using CQC.Game.Localization;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace CQC.Game.PowerUps
{
    /// <summary>
    /// Shows the name of each power-up a ship collects ("SHIELD BOOST") in the effect's colour with a hard black outline. It
    /// pops out of the ship, hops to a slot above it (upright, following it), holds and leaves; several callouts stack with
    /// a stagger, and collecting the same effect again while it shows settles it in place. The texts live outside the
    /// ship's hierarchy so they never rotate with it. A small fixed pool, so a pickup allocates no components.
    /// </summary>
    public sealed class PowerUpCallout : MonoBehaviour
    {
        private const int PoolSize = 3;
        // TMP sizes are ~10 per world unit.
        private const float FontPerUnit = 10f;

        [SerializeField] private ShipPowerUps powerUps;
        [SerializeField] private PowerUpCalloutJuice juice;

        private sealed class Callout
        {
            public GameObject Root;
            public TextMeshPro Text;
            public Material Material;

            public bool Alive;
            public PowerUpEffect Effect;
            public Color Face;
            public int Stack;
            public float StartTime;
            public float HoldUntil;
            public float FlashUntil;
            public float SettleStart;
            public float StackFrom;
            public float StackTo;
            public float StackStart;
            public bool Burst;
            public int CharCount;
        }

        private struct Spark
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Vector2 From;
            public Vector2 Direction;
            public float Start;
            public Color Colour;
            public bool Alive;
        }

        private readonly Callout[] m_Callouts = new Callout[PoolSize];
        private Spark[] m_Sparks;
        private int m_NextSpark;
        private Sprite m_SparkSprite;
        private Texture2D m_SparkTexture;
        private Transform m_PoolRoot;
        private float m_LastStart = float.NegativeInfinity;

        private void Awake()
        {
            if (powerUps == null)
                powerUps = GetComponentInParent<ShipPowerUps>();
            // Upright text that follows the ship's position but never its rotation, so it lives outside its hierarchy.
            CreatePoolRoot();
        }

        /// <summary>
        /// The pool lives outside the ship's hierarchy, so put it in the ship's scene: created in whatever scene is active,
        /// it dies when that scene unloads while the ship lives on.
        /// </summary>
        private void CreatePoolRoot()
        {
            var root = new GameObject($"{name} Power-Up Callouts");
            if (gameObject.scene.IsValid() && gameObject.scene.isLoaded)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            m_PoolRoot = root.transform;
        }

        /// <summary>Rebuilds the pool if something destroyed it anyway. False when it can't be used this frame.</summary>
        private bool EnsurePool()
        {
            if (m_PoolRoot != null)
                return true;
            for (int i = 0; i < m_Callouts.Length; i++) {
                if (m_Callouts[i] != null && m_Callouts[i].Material != null)
                    Destroy(m_Callouts[i].Material);
                m_Callouts[i] = null;
            }
            m_Sparks = null; // its objects went with the root; texture and sprite are reused
            CreatePoolRoot();
            return m_PoolRoot != null;
        }

        private void OnEnable()
        {
            if (powerUps == null)
                return;
            powerUps.EffectStarted += Show;
            powerUps.EffectRefreshed += Show;
        }

        private void OnDisable()
        {
            if (powerUps != null)
            {
                powerUps.EffectStarted -= Show;
                powerUps.EffectRefreshed -= Show;
            }

            foreach (Callout callout in m_Callouts)
                Release(callout);
        }

        private void OnDestroy()
        {
            foreach (Callout callout in m_Callouts)
            {
                if (callout?.Material != null)
                    Destroy(callout.Material);
            }

            if (m_SparkSprite != null)
                Destroy(m_SparkSprite);
            if (m_SparkTexture != null)
                Destroy(m_SparkTexture);
            if (m_PoolRoot != null)
                Destroy(m_PoolRoot.gameObject);
        }

        /// <summary>Shows <paramref name="effect"/>'s name over the ship, or settles the callout already showing it.</summary>
        public void Show(PowerUpEffect effect)
        {
            if (juice == null || effect == null || !effect.DisplayName.IsSet() || !EnsurePool())
                return;

            var j = juice;
            float now = Time.unscaledTime;
            Callout callout = FindShowing(effect, now);
            if (callout != null)
            {
                callout.HoldUntil = Mathf.Max(callout.HoldUntil, now + j.holdTime);
                callout.FlashUntil = now + j.flashTime;
                callout.SettleStart = now;
                ThrowSparks(callout.Root.transform.position, callout.Face, j.sparkCount / 2);
                return;
            }

            callout = Claim();
            callout.Alive = true;
            callout.Effect = effect;
            callout.Face = effect.Color;
            // Dark effect colours sit under the bloom threshold; lift them so every callout glows about the same.
            float luma = Mathf.Max(0.05f, callout.Face.grayscale);
            float glow = Mathf.Pow(2f, j.glowStops) * Mathf.Clamp(j.glowLuminance / luma, 1f, 4f);
            callout.Material.SetColor(ShaderUtilities.ID_FaceColor, new Color(glow, glow, glow, 1f));
            callout.StartTime = Mathf.Max(now, m_LastStart + j.stagger);
            callout.HoldUntil = callout.StartTime + j.hopTime + j.holdTime;
            callout.FlashUntil = callout.StartTime + j.flashTime;
            callout.SettleStart = float.NegativeInfinity;
            callout.StackFrom = 0f;
            callout.StackTo = 0f;
            callout.StackStart = callout.StartTime;
            m_LastStart = callout.StartTime;

            callout.Text.fontSize = j.height * FontPerUnit;
            callout.Text.SetText(effect.DisplayName.Resolve().ToUpperForLocale());
            callout.Text.maxVisibleCharacters = 0;
            callout.Burst = false;
            callout.CharCount = 0;
            callout.Text.enabled = false;
            callout.Root.SetActive(true);
        }

        private void LateUpdate()
        {
            if (juice == null || !EnsurePool())
                return;

            float now = Time.unscaledTime;
            Vector2 ship = transform.position;
            foreach (Callout callout in m_Callouts)
            {
                if (callout != null && callout.Alive)
                    UpdateCallout(callout, ship, now);
            }

            UpdateSparks(now);
        }

        private void UpdateCallout(Callout callout, Vector2 ship, float now)
        {
            var j = juice;
            float age = now - callout.StartTime;
            if (age < 0f)
                return;

            float leaving = now - callout.HoldUntil;
            if (leaving >= j.exitTime)
            {
                Release(callout);
                return;
            }

            float hop = DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01(age / j.hopTime), Ease.OutCubic);
            float scale = DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01(age / j.popTime), Ease.OutBack, j.popOvershoot);
            float settle = (now - callout.SettleStart) / j.settleTime;
            if (settle < 1f)
                scale *= DOVirtual.EasedValue(j.refreshSettle, 1f, Mathf.Clamp01(settle), Ease.OutCubic);

            if (!callout.Burst)
            {
                callout.Burst = true;
                callout.CharCount = callout.Text.text.Length;
                ThrowSparks(ship, callout.Face, j.sparkCount);
            }

            // Letters roll in one by one.
            callout.Text.maxVisibleCharacters = j.letterRevealTime <= 0f
                ? int.MaxValue
                : Mathf.CeilToInt(Mathf.Clamp01(age / j.letterRevealTime) * callout.CharCount);

            float alpha = 1f;
            if (leaving > 0f)
            {
                float k = DOVirtual.EasedValue(0f, 1f, leaving / j.exitTime, Ease.InCubic);
                alpha = j.exitBlinks > 0 ? ((int)(k * j.exitBlinks * 2f) % 2 == 0 ? 1f : 0f) : 1f - k;
                scale *= Mathf.Lerp(1f, j.exitScale, k);
            }

            float stack = DOVirtual.EasedValue(callout.StackFrom, callout.StackTo,
                Mathf.Clamp01((now - callout.StackStart) / j.hopTime), Ease.OutCubic);
            Vector2 slot = ship + Vector2.up * (j.anchorHeight + stack);
            callout.Root.transform.SetPositionAndRotation(Snap(Vector2.LerpUnclamped(ship, slot, hop)), Quaternion.identity);
            callout.Root.transform.localScale = Vector3.one * Mathf.Max(0f, scale);

            Color face = now < callout.FlashUntil ? j.flashColor : callout.Face;
            face.a = alpha;
            if (callout.Text.color != face)
                callout.Text.color = face;
            callout.Text.enabled = true;
        }

        private Vector2 Snap(Vector2 position)
        {
            if (juice.pixelGrid <= 0)
                return position;
            float n = juice.pixelGrid;
            return new Vector2(Mathf.Round(position.x * n) / n, Mathf.Round(position.y * n) / n);
        }

        private void ThrowSparks(Vector2 from, Color face, int count)
        {
            if (count <= 0)
                return;
            EnsureSparks();
            for (int k = 0; k < count; k++)
            {
                ref Spark spark = ref m_Sparks[m_NextSpark];
                m_NextSpark = (m_NextSpark + 1) % m_Sparks.Length;

                // Fanned out evenly, with the length varying per spark.
                float angle = (k + 0.5f * (k % 2)) / count * Mathf.PI * 2f;
                spark.Direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (0.65f + 0.35f * (k % 3) / 2f);
                spark.From = from;
                spark.Start = Time.unscaledTime;
                spark.Colour = k % 2 == 0 ? face : juice.sparkAltColor;
                spark.Alive = true;
                spark.Transform.gameObject.SetActive(true);
            }
        }

        private void UpdateSparks(float now)
        {
            if (m_Sparks == null)
                return;
            for (int i = 0; i < m_Sparks.Length; i++)
            {
                ref Spark spark = ref m_Sparks[i];
                if (!spark.Alive)
                    continue;
                float t = (now - spark.Start) / juice.sparkTime;
                if (t >= 1f)
                {
                    spark.Alive = false;
                    spark.Transform.gameObject.SetActive(false);
                    continue;
                }

                float travel = DOVirtual.EasedValue(0f, 1f, t, Ease.OutCubic);
                spark.Transform.position = Snap(spark.From + spark.Direction * (juice.sparkDistance * travel));
                float size = juice.sparkSize * (1f - t);
                spark.Transform.localScale = Vector3.one * (juice.pixelGrid > 0 ? Mathf.Round(size * juice.pixelGrid) / juice.pixelGrid : size);
                Color colour = spark.Colour;
                colour.a = 1f - t * t;
                spark.Renderer.color = colour;
            }
        }

        private void EnsureSparks()
        {
            if (m_Sparks != null)
                return;
            if (m_SparkSprite == null)
            {
                m_SparkTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "Power-Up Spark" };
                m_SparkTexture.SetPixel(0, 0, Color.white);
                m_SparkTexture.Apply();
                m_SparkSprite = Sprite.Create(m_SparkTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            }

            m_Sparks = new Spark[Mathf.Max(1, PoolSize * juice.sparkCount)];
            for (int i = 0; i < m_Sparks.Length; i++)
            {
                var go = new GameObject("Spark");
                go.transform.SetParent(m_PoolRoot, false);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = m_SparkSprite;
                renderer.sortingOrder = juice.sortingOrder + 1;
                go.SetActive(false);
                m_Sparks[i] = new Spark { Transform = go.transform, Renderer = renderer };
            }
        }

        // The callout already showing this effect, unless it is on its way out.
        private Callout FindShowing(PowerUpEffect effect, float now)
        {
            foreach (Callout callout in m_Callouts)
            {
                if (callout != null && callout.Alive && callout.Effect == effect && now < callout.HoldUntil)
                    return callout;
            }
            return null;
        }

        // A fresh callout in the bottom slot; older ones move up one, and the oldest makes way if all are busy.
        private Callout Claim()
        {
            Callout free = null;
            Callout oldest = null;
            for (int i = 0; i < PoolSize; i++)
            {
                m_Callouts[i] ??= Build(i);
                Callout callout = m_Callouts[i];
                if (!callout.Alive)
                    free ??= callout;
                else if (oldest == null || callout.Stack > oldest.Stack)
                    oldest = callout;
            }

            Callout claimed = free ?? oldest;
            Release(claimed);

            float now = Time.unscaledTime;
            foreach (Callout callout in m_Callouts)
            {
                if (callout == null || !callout.Alive)
                    continue;
                callout.Stack++;
                callout.StackFrom = CurrentStack(callout, now);
                callout.StackTo = callout.Stack * juice.stackSpacing;
                callout.StackStart = now;
            }

            claimed.Stack = 0;
            return claimed;
        }

        private float CurrentStack(Callout callout, float now) =>
            DOVirtual.EasedValue(callout.StackFrom, callout.StackTo,
                Mathf.Clamp01((now - callout.StackStart) / juice.hopTime), Ease.OutCubic);

        private void Release(Callout callout)
        {
            if (callout == null)
                return;
            callout.Alive = false;
            callout.Effect = null;
            callout.Burst = false;
            if (callout.Root != null)
                callout.Root.SetActive(false);
        }

        private Callout Build(int index)
        {
            var j = juice;
            var callout = new Callout { Root = new GameObject($"Power-Up Callout {index}") };
            callout.Root.transform.SetParent(m_PoolRoot, false);

            callout.Text = callout.Root.AddComponent<TextMeshPro>();
            if (j.font != null)
                callout.Text.font = j.font;
            callout.Text.alignment = TextAlignmentOptions.CenterGeoAligned;
            callout.Text.textWrappingMode = TextWrappingModes.NoWrap;
            callout.Text.rectTransform.sizeDelta = Vector2.zero;
            callout.Text.sortingOrder = j.sortingOrder;

            // A hard outline on this callout's own material.
            callout.Material = new Material(callout.Text.fontSharedMaterial) { name = "Power-Up Callout" };
            callout.Material.EnableKeyword(ShaderUtilities.Keyword_Outline);
            callout.Material.SetFloat(ShaderUtilities.ID_OutlineWidth, j.outlineWidth);
            callout.Material.SetColor(ShaderUtilities.ID_OutlineColor, j.outlineColor);
            callout.Material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            callout.Material.SetColor(ShaderUtilities.ID_UnderlayColor, j.shadowColor);
            callout.Material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, j.shadowOffset);
            callout.Material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -j.shadowOffset);
            callout.Material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
            callout.Material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0f);
            // Push the face into HDR so the letters bloom like the rest of the match; the vertex colour tints it.
            float glow = Mathf.Pow(2f, j.glowStops);
            callout.Material.SetColor(ShaderUtilities.ID_FaceColor, new Color(glow, glow, glow, 1f));
            callout.Text.fontSharedMaterial = callout.Material;
            callout.Text.UpdateMeshPadding();

            callout.Root.SetActive(false);
            return callout;
        }
    }
}
