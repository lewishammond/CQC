using CQC.Game.Ship;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.Localization;

namespace CQC.Game.PowerUps
{
    /// <summary>What happens when a power-up is collected again while its effect is still running.</summary>
    public enum RepickupPolicy
    {
        /// <summary>The timer starts over at the full duration; nothing stacks.</summary>
        Refresh,
        /// <summary>The full duration is added to the time left.</summary>
        Extend,
    }

    /// <summary>What an effect is good for, so bots know when it is worth a detour.</summary>
    public enum PowerUpRole
    {
        /// <summary>Worth taking when travelling far (flag runs, rotating to a hill).</summary>
        Speed,
        /// <summary>Worth taking when shields are low or a fight is coming.</summary>
        Defence,
        /// <summary>Worth taking when hull health is low.</summary>
        Heal,
        /// <summary>Worth taking when weapon energy is low or fighting.</summary>
        Offence,
    }

    /// <summary>The ship a running effect works on: its components, looked up once.</summary>
    public readonly struct PowerUpTarget
    {
        public readonly ShipPowerUps PowerUps;
        public readonly ShipStatModifiers Stats;
        public readonly ShipHealth Health;

        public PowerUpTarget(ShipPowerUps powerUps, ShipStatModifiers stats, ShipHealth health)
        {
            PowerUps = powerUps;
            Stats = stats;
            Health = health;
        }

        public GameObject Ship => PowerUps != null ? PowerUps.gameObject : null;
    }

    /// <summary>
    /// A timed power-up effect: its name, icon, colour and duration, plus hooks that run while it is active on a ship.
    /// <para>
    /// <b>New effects go here.</b> For stat changes, make a <see cref="StatBuffEffect"/> asset (no code). For anything
    /// else, subclass this in <c>Assets/Scripts/Game/PowerUps/</c>, override <see cref="OnStart"/> / <see cref="OnTick"/> /
    /// <see cref="OnEnd"/>, and add a <c>CreateAssetMenu</c>. One asset is shared by every ship, so keep per-ship state on
    /// the ship (e.g. key <see cref="ShipStatModifiers"/> entries by the effect asset), not in fields here.
    /// </para>
    /// </summary>
    public abstract class PowerUpEffect : ScriptableObject
    {
        [Tooltip("Name shown in the callout over the ship. An entry in the UI string table.")]
        [SerializeField] private LocalizedString displayName = new();
        [Tooltip("Icon for the spawner hologram and the HUD row.")]
        [SerializeField] private Sprite icon;
        [Tooltip("Colour of the callout, HUD bar and hologram.")]
        [SerializeField] private Superficial35Swatch colour = Superficial35Swatch.Cyan;
        [Tooltip("Seconds the effect lasts.")]
        [SerializeField, Min(0.1f)] private float duration = 10f;
        [Tooltip("Collecting it again while it runs: Refresh restarts the timer, Extend adds another full duration.")]
        [SerializeField] private RepickupPolicy repickup = RepickupPolicy.Refresh;
        [Tooltip("What bots consider this good for when deciding whether to detour for it.")]
        [SerializeField] private PowerUpRole aiRole = PowerUpRole.Speed;

        public LocalizedString DisplayName => displayName;
        public Sprite Icon => icon;
        public Superficial35Swatch Swatch => colour;
        public Color Color => Superficial35PaletteUtility.Get(colour);
        public float Duration => Mathf.Max(0.1f, duration);
        public RepickupPolicy Repickup => repickup;
        public PowerUpRole AiRole => aiRole;

        /// <summary>True if this effect changes <paramref name="stat"/>. The HUD uses it to react on the matching row.</summary>
        public virtual bool Affects(ShipStat stat) => false;

        /// <summary>The effect just started on <paramref name="target"/>. Not called again on refresh or extend.</summary>
        public virtual void OnStart(in PowerUpTarget target) { }

        /// <summary>Every frame while the effect runs on <paramref name="target"/>.</summary>
        public virtual void OnTick(in PowerUpTarget target, float deltaTime) { }

        /// <summary>The effect ran out, or the ship died. Undo everything <see cref="OnStart"/> did.</summary>
        public virtual void OnEnd(in PowerUpTarget target) { }

        /// <summary>Test setup only.</summary>
        internal void SetForTests(float seconds, RepickupPolicy policy)
        {
            duration = seconds;
            repickup = policy;
        }
    }
}
