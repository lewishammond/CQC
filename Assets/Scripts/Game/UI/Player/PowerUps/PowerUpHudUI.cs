using System;
using CQC.Game.PowerUps;
using CQC.Game.Ship;
using CQC.Game.UI.HudLayout;
using CQC.Game.UI.Player.Hud;
using DG.Tweening;
using Game.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.Player.PowerUps
{
    /// <summary>
    /// A row of small plates under the HUD pip rail, one per power-up running on the player's ship: the effect's icon over
    /// a thin bar in its colour that drains as it runs out. A plate rises in when an effect starts, settles when it is
    /// collected again, blinks its icon just before it ends and fades out when it does; the rest slide over to close the
    /// gap. Plates are built once, so pickups allocate nothing.
    /// </summary>
    public sealed class PowerUpHudUI : MonoBehaviour, IHudStackClient
    {
        // Running effects plus a couple still fading out.
        private const int PoolSize = ShipPowerUps.Capacity + 2;

        [SerializeField] private PowerUpHudJuice juice;
        [Tooltip("The pip rail plate; the row sits under it.")]
        [SerializeField] private RectTransform rail;

        private sealed class Plate
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Icon;
            public Image Bar;

            public PowerUpEffect Effect;
            public bool Leaving;
            public float X;
            public float FromX;
            public float ToX;
            public float SlideStart;
            public float EnterStart;
            public float SettleStart;
            public float LeaveStart;
        }

        private readonly Plate[] m_Plates = new Plate[PoolSize];
        private bool m_Arranged;
        private bool m_Mirrored;

        /// <summary>One plate row while any power-up shows, else nothing.</summary>
        public float StackHeight
        {
            get
            {
                foreach (Plate plate in m_Plates)
                {
                    if (plate != null && plate.Root.gameObject.activeSelf)
                        return juice != null ? juice.plateSize.y : 0f;
                }
                return 0f;
            }
        }

        /// <summary>A split-view HUD stack places the row itself; on the right edge the plates grow leftwards.</summary>
        public void OnArranged(bool arranged, bool mirrored)
        {
            m_Arranged = arranged;
            m_Mirrored = arranged && mirrored;
            foreach (Plate plate in m_Plates)
            {
                if (plate != null)
                    ApplySide(plate);
            }
        }

        private void ApplySide(Plate plate)
        {
            var corner = new Vector2(m_Mirrored ? 1f : 0f, 1f);
            plate.Root.anchorMin = plate.Root.anchorMax = corner;
            plate.Root.pivot = corner;
        }
        private RectTransform m_Rect;
        private ShipPowerUps m_PowerUps;
        private float m_GlowScale = 1f;
        private IPipRowPulse[] m_Rows = Array.Empty<IPipRowPulse>();
        // Active effects acting on each HudRow, so a row stays boosted until the last one ends.
        private readonly int[] m_RowBoosts = new int[3];

        private void Awake()
        {
            m_Rect = (RectTransform)transform;
        }

        private void OnDestroy() => Unsubscribe();

        public void AssignToPlayer(IPlayer player)
        {
            if (player == null)
                throw new InvalidOperationException("Failed to assign player");

            Unsubscribe();
            ClearPlates();
            if (player.SpawnedShip == null || !player.SpawnedShip.TryGetComponent(out m_PowerUps))
                return;

            m_Rows = (rail != null && rail.parent != null ? rail.parent : transform.parent).GetComponentsInChildren<IPipRowPulse>(true);
            m_GlowScale = juice != null ? Mathf.Pow(2f, juice.glowStops) : 1f;
            m_PowerUps.EffectStarted += OnStarted;
            m_PowerUps.EffectRefreshed += OnRefreshed;
            m_PowerUps.EffectEnded += OnEnded;
            for (int i = 0; i < m_PowerUps.Count; i++)
                OnStarted(m_PowerUps[i].Effect);
        }

        private void Unsubscribe()
        {
            if (m_PowerUps == null)
                return;
            m_PowerUps.EffectStarted -= OnStarted;
            m_PowerUps.EffectRefreshed -= OnRefreshed;
            m_PowerUps.EffectEnded -= OnEnded;
            m_PowerUps = null;
        }

        private void OnStarted(PowerUpEffect effect)
        {
            if (juice == null || effect == null)
                return;

            Plate plate = Claim();
            float now = Time.unscaledTime;
            plate.Effect = effect;
            plate.Leaving = false;
            plate.EnterStart = now;
            plate.SettleStart = float.NegativeInfinity;
            plate.X = plate.FromX = plate.ToX = SlotX(SlotOf(effect));
            plate.SlideStart = now;

            Color colour = effect.Color;
            plate.Icon.sprite = effect.Icon;
            plate.Icon.enabled = effect.Icon != null;
            plate.Icon.color = Glow(colour);
            plate.Bar.color = Glow(colour);
            plate.Root.gameObject.SetActive(true);
            PulseRows(effect);
            BoostRows(effect, +1);
        }

        private void OnRefreshed(PowerUpEffect effect)
        {
            Plate plate = Find(effect);
            if (plate != null)
                plate.SettleStart = Time.unscaledTime;
            PulseRows(effect);
        }

        // The pip rows an effect changes flash in its colour, so the HUD shows what it is acting on.
        private void PulseRows(PowerUpEffect effect)
        {
            if (effect == null)
                return;
            Color tint = effect.Color;
            foreach (IPipRowPulse row in m_Rows)
            {
                if (row != null && Affects(effect, row.Row))
                    row.Pulse(tint);
            }
        }

        private void BoostRows(PowerUpEffect effect, int delta)
        {
            if (effect == null)
                return;
            Color tint = effect.Color;
            foreach (IPipRowPulse row in m_Rows)
            {
                if (row == null || !Affects(effect, row.Row))
                    continue;
                int i = (int)row.Row;
                m_RowBoosts[i] = Mathf.Max(0, m_RowBoosts[i] + delta);
                if (delta > 0 || m_RowBoosts[i] == 0)
                    row.SetBoost(m_RowBoosts[i] > 0, tint);
            }
        }

        private static bool Affects(PowerUpEffect effect, HudRow row) => row switch
        {
            HudRow.Shield => effect.Affects(ShipStat.ShieldCapacity) || effect.Affects(ShipStat.ShieldRechargeRate) ||
                             effect.Affects(ShipStat.ShieldRechargeDelay),
            HudRow.Hull => effect.Affects(ShipStat.HullRegenPerSecond),
            HudRow.Energy => effect.Affects(ShipStat.EnergyRechargeRate) || effect.Affects(ShipStat.EnergyShotCost),
            _ => false,
        };

        private void OnEnded(PowerUpEffect effect)
        {
            Plate plate = Find(effect);
            if (plate == null)
                return;
            PulseRows(effect);
            BoostRows(effect, -1);
            plate.Leaving = true;
            plate.LeaveStart = Time.unscaledTime;
            plate.Effect = null;
            Relayout();
        }

        private void LateUpdate()
        {
            if (juice == null)
                return;

            FollowRail();
            float now = Time.unscaledTime;
            foreach (Plate plate in m_Plates)
            {
                if (plate != null && plate.Root.gameObject.activeSelf)
                    UpdatePlate(plate, now);
            }
        }

        // The rail grows and shrinks with its content, so keep the row tucked under it.
        private void FollowRail()
        {
            if (rail == null || m_Rect == null || m_Arranged)
                return;
            m_Rect.anchoredPosition = rail.anchoredPosition + Vector2.down * (rail.rect.height + juice.railGap);
        }

        private void UpdatePlate(Plate plate, float now)
        {
            var j = juice;
            float alpha;
            float rise;
            float scale = 1f;

            if (plate.Leaving)
            {
                float t = (now - plate.LeaveStart) / j.exitTime;
                if (t >= 1f)
                {
                    plate.Root.gameObject.SetActive(false);
                    return;
                }
                float k = DOVirtual.EasedValue(0f, 1f, t, Ease.InCubic);
                // The entrance reversed: sinks as it fades.
                alpha = 1f - k;
                rise = -j.entranceRise * k;
            }
            else
            {
                float k = DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01((now - plate.EnterStart) / j.entranceTime), Ease.OutCubic);
                alpha = k;
                rise = -j.entranceRise * (1f - k);
                float settle = (now - plate.SettleStart) / j.settleTime;
                if (settle < 1f)
                    scale = DOVirtual.EasedValue(j.refreshSettle, 1f, Mathf.Clamp01(settle), Ease.OutCubic);
                UpdateTimer(plate, now);
            }

            plate.X = DOVirtual.EasedValue(plate.FromX, plate.ToX, Mathf.Clamp01((now - plate.SlideStart) / j.slideTime), Ease.OutCubic);
            plate.Root.anchoredPosition = new Vector2(m_Mirrored ? -plate.X : plate.X, rise);
            plate.Root.localScale = Vector3.one * scale;
            plate.Group.alpha = alpha;
        }

        private void UpdateTimer(Plate plate, float now)
        {
            if (m_PowerUps == null)
                return;
            int slot = SlotOf(plate.Effect);
            if (slot < 0)
                return;

            ShipPowerUps.Active active = m_PowerUps[slot];
            plate.Bar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, juice.barSize.x * active.Remaining01);

            bool warn = active.Remaining <= juice.warnSeconds && (int)(now * juice.warnBlinkRate * 2f) % 2 == 1;
            Color icon = plate.Icon.color;
            icon.a = warn ? juice.warnAlpha : 1f;
            plate.Icon.color = icon;
        }

        // Plates line up in the order the effects started; slide them over when one leaves.
        private void Relayout()
        {
            float now = Time.unscaledTime;
            foreach (Plate plate in m_Plates)
            {
                if (plate == null || plate.Leaving || plate.Effect == null)
                    continue;
                float target = SlotX(SlotOf(plate.Effect));
                if (Mathf.Approximately(target, plate.ToX))
                    continue;
                plate.FromX = plate.X;
                plate.ToX = target;
                plate.SlideStart = now;
            }
        }

        private int SlotOf(PowerUpEffect effect)
        {
            if (m_PowerUps == null)
                return -1;
            for (int i = 0; i < m_PowerUps.Count; i++)
            {
                if (m_PowerUps[i].Effect == effect)
                    return i;
            }
            return -1;
        }

        private float SlotX(int slot) => Mathf.Max(0, slot) * (juice.plateSize.x + juice.plateGap);

        private Color Glow(Color colour) =>
            new(colour.r * m_GlowScale, colour.g * m_GlowScale, colour.b * m_GlowScale, colour.a);

        private Plate Find(PowerUpEffect effect)
        {
            foreach (Plate plate in m_Plates)
            {
                if (plate != null && !plate.Leaving && plate.Effect == effect)
                    return plate;
            }
            return null;
        }

        // A hidden plate, else the one furthest through its exit.
        private Plate Claim()
        {
            Plate leaving = null;
            for (int i = 0; i < PoolSize; i++)
            {
                m_Plates[i] ??= Build(i);
                Plate plate = m_Plates[i];
                if (!plate.Root.gameObject.activeSelf)
                    return plate;
                if (plate.Leaving && (leaving == null || plate.LeaveStart < leaving.LeaveStart))
                    leaving = plate;
            }
            return leaving ?? m_Plates[0];
        }

        private void ClearPlates()
        {
            foreach (Plate plate in m_Plates)
            {
                if (plate == null)
                    continue;
                plate.Effect = null;
                plate.Leaving = false;
                plate.Root.gameObject.SetActive(false);
            }
        }

        private Plate Build(int index)
        {
            var j = juice;
            var plate = new Plate();
            var root = new GameObject($"Power-Up {index}", typeof(RectTransform), typeof(CanvasGroup));
            plate.Root = (RectTransform)root.transform;
            plate.Root.SetParent(transform, false);
            ApplySide(plate);
            plate.Root.sizeDelta = j.plateSize;
            plate.Group = root.GetComponent<CanvasGroup>();
            plate.Group.blocksRaycasts = false;
            plate.Group.interactable = false;

            Image back = CreateImage("Plate", plate.Root, j.plateSprite, j.plateSize, Vector2.zero);
            back.type = j.plateSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            back.pixelsPerUnitMultiplier = 1f;
            back.color = j.plateColor;

            plate.Icon = CreateImage("Icon", plate.Root, null, j.iconSize, new Vector2(0f, j.iconOffset));
            plate.Icon.preserveAspect = true;

            Image empty = CreateImage("Bar Empty", plate.Root, null, j.barSize, new Vector2(0f, -j.barOffset));
            empty.color = j.barEmptyColor;

            // Drains from the right: anchored at its left edge.
            plate.Bar = CreateImage("Bar", plate.Root, null, j.barSize, new Vector2(-j.barSize.x * 0.5f, -j.barOffset));
            plate.Bar.rectTransform.pivot = new Vector2(0f, 0.5f);

            root.SetActive(false);
            return plate;
        }

        private static Image CreateImage(string objectName, RectTransform parent, Sprite sprite, Vector2 size, Vector2 offset)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = offset;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }
    }
}
