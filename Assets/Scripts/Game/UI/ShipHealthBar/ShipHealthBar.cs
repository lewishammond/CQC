using CQC.Game.Ship;
using CQC.Game.UI.Player.Hud;
using Shapes;
using UnityEngine;

namespace CQC.Game.UI.ShipHealthBar
{
    /// <summary>
    /// A small hull pip bar above a ship, so every player can read every ship's health. It follows the ship upright (it
    /// lives outside the ship's hierarchy so it never rotates), uses the HUD hull colours and critical pulse, flashes lost
    /// pips white with a small settle, hides while the ship is dead and fades back in on respawn. Built once from
    /// <see cref="ShipHealthBarJuice"/> as pooled Shapes rectangles, so it allocates nothing per frame.
    /// </summary>
    public sealed class ShipHealthBar : MonoBehaviour
    {
        [SerializeField] private ShipHealth health;
        [SerializeField] private ShipHealthBarJuice juice;

        private Transform m_Root;
        private Rectangle m_Plate;
        private Rectangle[] m_Pips;
        private float[] m_FlashUntil;
        private float m_HitTime = float.NegativeInfinity;
        private float m_EntranceTime = float.NegativeInfinity;

        private void Awake()
        {
            if (health == null)
                health = GetComponentInParent<ShipHealth>();
            Build();
        }

        private void OnEnable()
        {
            if (health != null)
                health.HealthChanged += OnHealthChanged;
            m_EntranceTime = Time.unscaledTime;
        }

        private void OnDisable()
        {
            if (health != null)
                health.HealthChanged -= OnHealthChanged;
            if (m_Root != null)
                m_Root.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (m_Root != null)
                Destroy(m_Root.gameObject);
        }

        private void Build()
        {
            if (juice == null || juice.hud == null)
                return;

            var root = new GameObject($"{name} Health Bar");
            // Lives outside the ship so it stays upright; keep it in the ship's scene so it unloads with it.
            if (gameObject.scene.IsValid() && gameObject.scene.isLoaded)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            m_Root = root.transform;

            int count = juice.pipCount;
            float width = count * juice.pipSize.x + (count - 1) * juice.gap;
            m_Plate = BuildRectangle("Plate", juice.sortingOrder - 1);
            m_Plate.Width = width + juice.platePadding * 2f;
            m_Plate.Height = juice.pipSize.y + juice.platePadding * 2f;
            m_Plate.Color = juice.plateColor;

            m_Pips = new Rectangle[count];
            m_FlashUntil = new float[count];
            float x0 = -width * 0.5f + juice.pipSize.x * 0.5f;
            for (int i = 0; i < count; i++)
            {
                var pip = BuildRectangle("Pip", juice.sortingOrder);
                pip.Width = juice.pipSize.x;
                pip.Height = juice.pipSize.y;
                pip.transform.localPosition = new Vector3(x0 + i * (juice.pipSize.x + juice.gap), 0f, 0f);
                m_Pips[i] = pip;
            }
        }

        private Rectangle BuildRectangle(string objectName, int order)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(m_Root, false);
            var rect = go.AddComponent<Rectangle>();
            rect.Type = Rectangle.RectangleType.HardSolid;
            rect.SortingOrder = order;
            return rect;
        }

        private void OnHealthChanged(HealthChanged change)
        {
            if (m_Pips == null)
                return;

            // Respawn: fade the bar back in rather than flashing every pip.
            if (change.PrevHealth <= 0f && change.CurrentHealth > 0f)
            {
                m_EntranceTime = Time.unscaledTime;
                return;
            }

            if (change.CurrentHealth >= change.PrevHealth || change.MaxHealth <= 0f)
                return;

            int count = m_Pips.Length;
            int before = Mathf.CeilToInt(change.PrevHealth / change.MaxHealth * count);
            int after = Mathf.CeilToInt(change.CurrentHealth / change.MaxHealth * count);
            float until = Time.unscaledTime + juice.flashTime;
            for (int i = Mathf.Max(0, after - 1); i < before && i < count; i++)
                m_FlashUntil[i] = until;
            m_HitTime = Time.unscaledTime;
        }

        private void LateUpdate()
        {
            if (m_Root == null || health == null)
                return;

            float health01 = health.Normalized;
            bool alive = health01 > 0f;
            if (m_Root.gameObject.activeSelf != alive)
                m_Root.gameObject.SetActive(alive);
            if (!alive)
                return;

            float now = Time.unscaledTime;
            m_Root.SetPositionAndRotation(health.transform.position + Vector3.up * juice.offset, Quaternion.identity);

            float settle = Mathf.Clamp01((now - m_HitTime) / juice.settleTime);
            float scale = Mathf.Lerp(juice.hitSettle, 1f, 1f - (1f - settle) * (1f - settle) * (1f - settle));
            m_Root.localScale = new Vector3(scale, scale, 1f);

            float entrance = Mathf.Clamp01((now - m_EntranceTime) / juice.entranceTime);
            float alpha = 1f - (1f - entrance) * (1f - entrance) * (1f - entrance);

            var hud = juice.hud;
            Color lit = HullPipColour.Lit(hud, health01);
            float glow = Mathf.Pow(2f, juice.glowStops);
            var litHdr = new Color(lit.r * glow, lit.g * glow, lit.b * glow, lit.a * alpha);
            var partial = new Color(lit.r, lit.g, lit.b, lit.a * juice.partialAlpha * alpha);
            var empty = new Color(hud.hull.empty.r, hud.hull.empty.g, hud.hull.empty.b, hud.hull.empty.a * alpha);
            var flash = juice.flashColor;
            flash.a *= alpha;

            int count = m_Pips.Length;
            float filled = health01 * count;
            for (int i = 0; i < count; i++)
            {
                Color c = filled >= i + 1 ? litHdr : filled > i ? partial : empty;
                if (now < m_FlashUntil[i])
                    c = flash;
                m_Pips[i].Color = c;
            }

            var plate = juice.plateColor;
            plate.a *= alpha;
            m_Plate.Color = plate;
        }
    }
}
