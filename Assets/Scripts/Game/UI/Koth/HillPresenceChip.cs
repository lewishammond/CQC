using CQC.Game.GameModes;
using CQC.Game.Localization;
using CQC.Game.Ship;
using CQC.Game.UI.GameModeHud;
using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.UI.Koth
{
    /// <summary>
    /// A small chip at the bottom of one player's view while their ship is inside the live hill: "HOLDING" with a strip
    /// in their colour while they (or their team) score, "CONTESTED" in the warning colour while a rival is in with them.
    /// Hidden otherwise. Per-player: goes in King of the Hill's player HUD prefab; built in code from <see cref="KothHudJuice"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class HillPresenceChip : GameModeHudElement
    {
        private enum Shown { None, Holding, Contested }

        [SerializeField] private KothHudJuice juice;

        private readonly HillHudTracker m_Hill = new();
        private KothPlate m_Plate;
        private Shown m_Shown;
        private GameObject m_OwnShipObject;
        private ShipMovement m_OwnShip;

        /// <summary>The tracker this chip follows; the HUD debug scene pushes made-up hill events into it.</summary>
        internal HillHudTracker Hill => m_Hill;

        protected override void OnObserve(GameModeHudContext context)
        {
            gameObject.SetActive(context.IsPerPlayer);
            if (!context.IsPerPlayer)
                return;
            if (m_Plate == null)
                m_Plate = new KothPlate("Chip", transform, juice, new Vector2(0.5f, 0f), gameObject);
            m_Plate.Hide();
            m_Shown = Shown.None;
            m_Hill.Bind(context.Events);
        }

        protected override void OnStopObserving(GameModeHudContext context)
        {
            m_Hill.Unbind();
            m_Plate?.Kill();
        }

        protected override void OnDestroy()
        {
            m_Plate?.Kill();
            base.OnDestroy();
        }

        private void LateUpdate()
        {
            if (m_Plate == null || juice == null || Context?.Viewer == null)
                return;

            Shown want = Shown.None;
            RefreshOwnShip();
            if (m_OwnShip != null && m_OwnShip.IsTrackable && !m_Hill.IsPending && m_Hill.Contains(m_OwnShip.transform.position))
            {
                if (m_Hill.IsContested)
                    want = Shown.Contested;
                else if (m_Hill.IsHeld && IsMine(m_Hill.HolderShipId))
                    want = Shown.Holding;
            }

            if (want == m_Shown)
                return;
            var previous = m_Shown;
            m_Shown = want;
            if (want == Shown.None)
            {
                m_Plate.Exit(juice.chipExitTime);
                return;
            }

            bool contested = want == Shown.Contested;
            Color accent = contested ? Superficial35PaletteUtility.Get(juice.contestedColour) : Context.Viewer.PlayerColor;
            string text = TextTables.Ui(contested ? "KOTH.Contested" : "KOTH.Holding").ToUpperForLocale();
            m_Plate.Set(text, juice.chipTextSize, accent, juice.chipPadding);
            if (previous == Shown.None || !m_Plate.IsShowing)
                m_Plate.Play(new Vector2(0f, juice.chipBottomOffset), juice.chipSettleFrom, juice.chipEnterTime, -1f, juice.chipExitTime);
            else
                m_Plate.Settle(juice.chipSettleFrom, juice.chipEnterTime);
        }

        private bool IsMine(int holderShipId)
        {
            var events = Context.Events;
            if (events == null || m_OwnShipObject == null || holderShipId < 0)
                return false;
            int ownId = ShipOwner.IdOf(m_OwnShipObject);
            if (ownId == holderShipId)
                return true;
            return events.TryGetScorer(ownId, out var mine) && events.TryGetScorer(holderShipId, out var holder) && Equals(mine, holder);
        }

        private void RefreshOwnShip()
        {
            GameObject spawned = Context.Viewer.SpawnedShip;
            if (spawned == m_OwnShipObject && (m_OwnShip != null || spawned == null))
                return;
            m_OwnShipObject = spawned;
            m_OwnShip = spawned != null ? spawned.GetComponentInChildren<ShipMovement>(true) : null;
        }
    }
}
