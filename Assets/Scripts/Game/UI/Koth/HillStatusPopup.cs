using CQC.Game.GameModes;
using CQC.Game.Localization;
using CQC.Game.UI.GameModeHud;
using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.UI.Koth
{
    /// <summary>
    /// Hill news once at the top of the whole screen: "BLUE TEAM TOOK THE HILL" (accent tier) and routine beats for a new
    /// hill, the hill going live, a contest and the hill moving (normal tier). Routine beats never cut off a capture
    /// that is still showing, and CONTESTED is rate-limited because fights drift in and out of the hill.
    /// Match-wide: goes in King of the Hill's match HUD prefab; built in code from <see cref="KothHudJuice"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class HillStatusPopup : GameModeHudElement
    {
        [SerializeField] private KothHudJuice juice;

        private readonly HillHudTracker m_Hill = new();
        private KothPlate m_Plate;
        private bool m_ShowingCapture;
        private float m_CaptureEnds;
        private float m_LastContested = float.NegativeInfinity;
        private float m_LastTaken = float.NegativeInfinity;
        private int m_LastTakenShip = -1;

        protected override void OnObserve(GameModeHudContext context)
        {
            // Match-wide only: one popup for everyone, never one per split view.
            gameObject.SetActive(!context.IsPerPlayer);
            if (context.IsPerPlayer)
                return;
            Build();
            m_Plate.Hide();
            m_Hill.Bind(context.Events);
            m_Hill.Changed += Show;
        }

        protected override void OnStopObserving(GameModeHudContext context)
        {
            m_Hill.Changed -= Show;
            m_Hill.Unbind();
            m_Plate?.Kill();
        }

        protected override void OnDestroy()
        {
            m_Plate?.Kill();
            base.OnDestroy();
        }

        /// <summary>Shows the beat for <paramref name="status"/>, if it has one. Called by the match; also handy for previews.</summary>
        public void Show(HillStatusEvent status)
        {
            Build();
            float now = Time.unscaledTime;
            if (m_ShowingCapture && now >= m_CaptureEnds)
                m_ShowingCapture = false;

            switch (status.Status)
            {
                case HillStatus.Captured:
                    // The same holder stepping out and back in isn't news.
                    if (SameScorer(status.HolderShipId, m_LastTakenShip) && now - m_LastTaken < juice.retakeCooldown)
                        return;
                    m_LastTaken = now;
                    m_LastTakenShip = status.HolderShipId;
                    ShowTaken(status.HolderShipId);
                    return;
                case HillStatus.Contested:
                    if (now - m_LastContested < juice.contestedCooldown)
                        return;
                    m_LastContested = now;
                    ShowRoutine(TextTables.Ui("KOTH.Contested"), Superficial35PaletteUtility.Get(juice.contestedColour));
                    return;
                case HillStatus.Activated:
                    ShowRoutine(TextTables.Ui("KOTH.HillActive"), Superficial35PaletteUtility.Get(juice.modeColour));
                    return;
                case HillStatus.Live:
                    ShowRoutine(TextTables.Ui("KOTH.HillLive"), Superficial35PaletteUtility.Get(juice.modeColour));
                    return;
                case HillStatus.Moving:
                    ShowRoutine(TextTables.Ui("KOTH.HillMoving"), Superficial35PaletteUtility.Get(juice.modeColour));
                    return;
            }
        }

        private void ShowTaken(int holderShipId)
        {
            Color colour = Superficial35PaletteUtility.Get(juice.modeColour);
            string holder = TextTables.Ui("CTF.UnknownPilot");
            if (holderShipId >= 0 && Context?.Events != null && Context.Events.TryGetScorer(holderShipId, out var scorer))
            {
                colour = scorer.DisplayColor;
                holder = scorer.DisplayName;
            }
            string tag = $"<color=#{ColorUtility.ToHtmlStringRGB(colour)}>{holder}</color>";
            m_Plate.Set(TextTables.Ui("KOTH.HillTaken", tag).ToUpperForLocale(), juice.headlineSize, colour, juice.padding);
            m_Plate.Play(Rest, juice.settleFrom, juice.enterTime, juice.holdTime, juice.exitTime);
            m_ShowingCapture = true;
            m_CaptureEnds = Time.unscaledTime + juice.enterTime + juice.holdTime;
        }

        private void ShowRoutine(string text, Color accent)
        {
            if (m_ShowingCapture)
                return;
            m_Plate.Set(text.ToUpperForLocale(), juice.statusHeadlineSize, accent, juice.padding);
            m_Plate.Play(Rest, juice.statusSettleFrom, juice.enterTime, juice.statusHoldTime, juice.exitTime);
        }

        private bool SameScorer(int shipA, int shipB)
        {
            if (shipA < 0 || shipB < 0)
                return false;
            if (shipA == shipB)
                return true;
            var events = Context?.Events;
            return events != null && events.TryGetScorer(shipA, out var a) && events.TryGetScorer(shipB, out var b) && Equals(a, b);
        }

        private Vector2 Rest => new(0f, -juice.topOffset);

        private void Build()
        {
            if (m_Plate == null)
                m_Plate = new KothPlate("Popup", transform, juice, new Vector2(0.5f, 1f), gameObject);
        }
    }
}
