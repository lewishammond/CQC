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
        }

        private readonly Callout[] m_Callouts = new Callout[PoolSize];
        private Transform m_PoolRoot;
        private float m_LastStart = float.NegativeInfinity;

        private void Awake()
        {
            if (powerUps == null)
                powerUps = GetComponentInParent<ShipPowerUps>();
            // Upright text that follows the ship's position but never its rotation, so it lives outside its hierarchy.
            m_PoolRoot = new GameObject($"{name} Power-Up Callouts").transform;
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

            if (m_PoolRoot != null)
                Destroy(m_PoolRoot.gameObject);
        }

        /// <summary>Shows <paramref name="effect"/>'s name over the ship, or settles the callout already showing it.</summary>
        public void Show(PowerUpEffect effect)
        {
            if (juice == null || effect == null || !effect.DisplayName.IsSet())
                return;

            var j = juice;
            float now = Time.unscaledTime;
            Callout callout = FindShowing(effect, now);
            if (callout != null)
            {
                callout.HoldUntil = Mathf.Max(callout.HoldUntil, now + j.holdTime);
                callout.FlashUntil = now + j.flashTime;
                callout.SettleStart = now;
                return;
            }

            callout = Claim();
            callout.Alive = true;
            callout.Effect = effect;
            callout.Face = effect.Color;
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
            callout.Text.enabled = false;
            callout.Root.SetActive(true);
        }

        private void LateUpdate()
        {
            if (juice == null)
                return;

            float now = Time.unscaledTime;
            Vector2 ship = transform.position;
            foreach (Callout callout in m_Callouts)
            {
                if (callout != null && callout.Alive)
                    UpdateCallout(callout, ship, now);
            }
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

            float alpha = 1f;
            if (leaving > 0f)
            {
                float k = DOVirtual.EasedValue(0f, 1f, leaving / j.exitTime, Ease.InCubic);
                alpha = 1f - k;
                scale *= Mathf.Lerp(1f, j.exitScale, k);
            }

            float stack = DOVirtual.EasedValue(callout.StackFrom, callout.StackTo,
                Mathf.Clamp01((now - callout.StackStart) / j.hopTime), Ease.OutCubic);
            Vector2 slot = ship + Vector2.up * (j.anchorHeight + stack);
            callout.Root.transform.SetPositionAndRotation(Vector2.LerpUnclamped(ship, slot, hop), Quaternion.identity);
            callout.Root.transform.localScale = Vector3.one * Mathf.Max(0f, scale);

            Color face = now < callout.FlashUntil ? j.flashColor : callout.Face;
            face.a = alpha;
            if (callout.Text.color != face)
                callout.Text.color = face;
            callout.Text.enabled = true;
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
            callout.Text.fontSharedMaterial = callout.Material;
            callout.Text.UpdateMeshPadding();

            callout.Root.SetActive(false);
            return callout;
        }
    }
}
