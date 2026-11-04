using CQC.Game.GameModes;
using Game.Player;
using UnityEngine;

namespace CQC.Game.UI.GameModeHud
{
    /// <summary>What a death screen needs to know about the viewer's death.</summary>
    public readonly struct DeathScreenInfo
    {
        /// <summary>False when the viewer is out for the rest of the match: show no countdown.</summary>
        public readonly bool WillRespawn;
        /// <summary>Seconds from death to respawn.</summary>
        public readonly float DelaySeconds;
        /// <summary>True for walls, crashes and own goals.</summary>
        public readonly bool IsSuicide;
        /// <summary>Who made the kill (name and colour); null when <see cref="IsSuicide"/> or unknown.</summary>
        public readonly IScoreable Killer;

        public DeathScreenInfo(bool willRespawn, float delaySeconds, bool isSuicide, IScoreable killer)
        {
            WillRespawn = willRespawn;
            DelaySeconds = delaySeconds;
            IsSuicide = isSuicide;
            Killer = killer;
        }
    }

    /// <summary>
    /// Drives a death screen in one player's HUD. Listens for the viewer's ship dying and coming back and calls
    /// <see cref="OnShowDeathScreen"/>, <see cref="OnCountdownSecond"/> each whole second, then <see cref="OnHideDeathScreen"/>.
    /// An instant respawn shows nothing; a ship that won't respawn shows with no countdown and stays up.
    /// Subclass it and put the visuals in the overrides. Every mode gets DeathScreenPlayerHud.prefab automatically (the
    /// loading coordinator spawns it per player), so don't add it to a mode's player HUD prefabs.
    /// </summary>
    public abstract class PlayerDeathScreenBase : GameModeHudElement
    {
        private bool m_Showing;
        private bool m_CountingDown;
        private float m_RespawnTime;
        private int m_LastSecond;

        /// <summary>The player this HUD belongs to; null outside a per-player HUD.</summary>
        protected IPlayer Viewer => Context != null ? Context.Viewer : null;

        /// <summary>The viewing player's colour, for anything on the screen they own.</summary>
        protected Color PlayerColour => Viewer != null ? Viewer.PlayerColor : Color.white;

        /// <summary>True between show and hide.</summary>
        protected bool IsShowing => m_Showing;

        /// <summary>Seconds until the viewer respawns, for smooth bars and rings; 0 when not counting down.</summary>
        protected float RemainingSeconds => m_CountingDown ? Mathf.Max(0f, m_RespawnTime - Time.time) : 0f;

        /// <summary>The viewer died. Show the screen.</summary>
        protected abstract void OnShowDeathScreen(in DeathScreenInfo info);

        /// <summary>The countdown reached a new whole second: 3, 2, 1. Not called when the viewer won't respawn.</summary>
        protected abstract void OnCountdownSecond(int secondsLeft);

        /// <summary>The viewer is back in play, or the HUD is going away. Hide the screen.</summary>
        protected abstract void OnHideDeathScreen();

        protected override void OnObserve(GameModeHudContext context)
        {
            if (!context.IsPerPlayer)
                return;
            context.Events.ShipDeathResolved += OnShipDeathResolved;
            context.Events.ShipRespawned += OnShipRespawned;
        }

        protected override void OnStopObserving(GameModeHudContext context)
        {
            if (context.IsPerPlayer)
            {
                context.Events.ShipDeathResolved -= OnShipDeathResolved;
                context.Events.ShipRespawned -= OnShipRespawned;
            }
            Hide();
        }

        private void OnShipDeathResolved(ShipDeathResolvedEvent death)
        {
            if (!IsViewer(death.VictimId) || death.IsInstant)
                return;

            IScoreable killer = null;
            bool isSuicide = death.KillerId == PlayerKilledEvent.NoKiller || death.KillerId == death.VictimId;
            if (!isSuicide)
                Context.Events.TryGetScoreable(death.KillerId, out killer);

            m_Showing = true;
            m_CountingDown = death.WillRespawn;
            m_RespawnTime = death.RespawnTime;
            m_LastSecond = -1;
            OnShowDeathScreen(new DeathScreenInfo(death.WillRespawn, death.DelaySeconds, isSuicide, killer));
            TickCountdown();
        }

        private void OnShipRespawned(int shipId)
        {
            if (IsViewer(shipId))
                Hide();
        }

        protected virtual void Update()
        {
            if (m_Showing)
                TickCountdown();
        }

        private void TickCountdown()
        {
            if (!m_CountingDown)
                return;

            int second = Mathf.CeilToInt(RemainingSeconds);
            if (second == m_LastSecond || second <= 0)
                return;
            m_LastSecond = second;
            OnCountdownSecond(second);
        }

        private void Hide()
        {
            if (!m_Showing)
                return;
            m_Showing = false;
            m_CountingDown = false;
            OnHideDeathScreen();
        }

        private bool IsViewer(int shipId) => Context != null && Context.Viewer != null && Context.Viewer.PlayerID == shipId;
    }
}
