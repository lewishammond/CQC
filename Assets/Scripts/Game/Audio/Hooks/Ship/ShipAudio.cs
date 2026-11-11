using CQC.Game.GameModes;
using CQC.Game.Physics;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Everything that happens *to* a ship: getting hit, shields, bumping into things,
    /// running low, leaving the arena, dying and coming back. Put it on the ship root. Engines have
    /// their own <see cref="EngineAudio"/>; guns have <see cref="WeaponAudio"/>; power-ups have
    /// <see cref="PowerUpAudio"/>. Each ship prefab has its own cues, so ships can sound different.
    /// </summary>
    public sealed class ShipAudio : MonoBehaviour
    {
        [Header("Damage")]
        [Tooltip("The hull takes damage (bullets, rams, explosions).")]
        [SerializeField] private SoundCue hullHit;
        [Tooltip("A big hull hit (marked critical by the damage model).")]
        [SerializeField] private SoundCue hullHitCritical;

        [Header("Shield")]
        [SerializeField] private SoundCue shieldHit;
        [SerializeField] private SoundCue shieldBroken;
        [SerializeField] private SoundCue shieldBackOnline;

        [Header("Bumps")]
        [Tooltip("Light hit on a wall, rock or another ship. Louder the faster the hit.")]
        [SerializeField] private SoundCue collision;
        [Tooltip("Hard hit (strength at or above Hard Bump Threshold). Leave empty to use the light cue for every hit.")]
        [SerializeField] private SoundCue collisionHard;
        [Tooltip("Where light hits become hard hits: 0 = slowest audible bump, 1 = Loudest Bump Speed.")]
        [SerializeField, Range(0f, 1f)] private float hardBumpThreshold = 0.5f;
        [Tooltip("Hits slower than this are silent.")]
        [SerializeField, Min(0f)] private float quietestBumpSpeed = 1.5f;
        [Tooltip("Hits this fast or faster play at full loudness.")]
        [SerializeField, Min(0.1f)] private float loudestBumpSpeed = 12f;

        [Header("Dash")]
        [Tooltip("The ship dashes sideways.")]
        [SerializeField] private SoundCue dash;

        [Header("Low health")]
        [Tooltip("Loop that plays while health is low; its input rises as health falls.")]
        [SerializeField] private SoundCue lowHealthLoop;
        [Tooltip("Health (0-1) below which the warning starts.")]
        [SerializeField, Range(0f, 1f)] private float lowHealthBelow = 0.3f;

        [Header("Leaving the arena")]
        [Tooltip("The ship crosses the arena edge and the self-destruct countdown starts.")]
        [SerializeField] private SoundCue outOfBoundsLeft;
        [Tooltip("Once a second while the ship is outside.")]
        [SerializeField] private SoundCue outOfBoundsTick;
        [Tooltip("Played instead of the tick for the last few seconds.")]
        [SerializeField] private SoundCue outOfBoundsFinalTick;
        [Tooltip("How many of the last seconds use the final tick.")]
        [SerializeField, Min(0)] private int finalTickSeconds = 3;
        [Tooltip("The ship flew back inside in time.")]
        [SerializeField] private SoundCue outOfBoundsReturned;

        [Header("Death and respawn")]
        [Tooltip("The moment the ship dies.")]
        [SerializeField] private SoundCue death;
        [Tooltip("The final burst, a moment after the death.")]
        [SerializeField] private SoundCue deathBurst;
        [Tooltip("Warning just before a ship warps back in, at the respawn point.")]
        [SerializeField] private SoundCue respawnWarning;
        [SerializeField] private SoundCue respawnArrive;

        private ShipHealth m_Health;
        private ShipLifecycle m_Lifecycle;
        private ImpactReceiver m_Impacts;
        private ShipDeathFx m_DeathFx;
        private ShipMovement m_Movement;
        private SoundLoop m_LowHealth;
        private MatchContext m_Match;
        private int m_ShipId;
        private bool m_Outside;
        private float m_Deadline;
        private int m_LastTickSecond;

        private void OnEnable()
        {
            // Found here, not in Awake: spawned ships are instantiated active (Awake runs), then
            // ShipLifecycleRig adds ShipLifecycle/ShipDeathFx while inactive, before this OnEnable.
            m_Health = GetComponentInChildren<ShipHealth>(true);
            m_Lifecycle = GetComponentInChildren<ShipLifecycle>(true);
            m_Impacts = GetComponentInChildren<ImpactReceiver>(true);
            m_DeathFx = GetComponentInChildren<ShipDeathFx>(true);
            m_Movement = GetComponentInChildren<ShipMovement>(true);

            if (m_Movement != null)
                m_Movement.Dashed += OnDashed;

            if (m_Health != null)
            {
                m_Health.Damaged += OnDamaged;
                m_Health.ShieldDamaged += OnShieldDamaged;
                m_Health.ShieldBroken += OnShieldBroken;
                m_Health.ShieldRestored += OnShieldRestored;
            }

            if (m_Lifecycle != null)
            {
                m_Lifecycle.Died += OnDied;
                m_Lifecycle.RespawnTelegraphed += OnRespawnTelegraphed;
                m_Lifecycle.Respawned += OnRespawned;
            }

            if (m_Impacts != null)
                m_Impacts.Impacted += OnImpacted;

            if (m_DeathFx != null)
                m_DeathFx.Bursting += OnBurst;
        }

        private void OnDisable()
        {
            if (m_Movement != null)
                m_Movement.Dashed -= OnDashed;

            if (m_Health != null)
            {
                m_Health.Damaged -= OnDamaged;
                m_Health.ShieldDamaged -= OnShieldDamaged;
                m_Health.ShieldBroken -= OnShieldBroken;
                m_Health.ShieldRestored -= OnShieldRestored;
            }

            if (m_Lifecycle != null)
            {
                m_Lifecycle.Died -= OnDied;
                m_Lifecycle.RespawnTelegraphed -= OnRespawnTelegraphed;
                m_Lifecycle.Respawned -= OnRespawned;
            }

            if (m_Impacts != null)
                m_Impacts.Impacted -= OnImpacted;

            if (m_DeathFx != null)
                m_DeathFx.Bursting -= OnBurst;

            if (m_Match != null)
                m_Match.ShipOutOfBoundsChanged -= OnOutOfBounds;
            m_Match = null;
            m_Outside = false;

            m_LowHealth.Stop();
        }

        private void OnDashed(int side) => Sound.Player.Play(dash, transform, this);

        private void Update()
        {
            UpdateOutOfBounds();

            if (lowHealthLoop == null || m_Health == null)
                return;

            var alive = m_Lifecycle == null || m_Lifecycle.IsAlive;
            var health = m_Health.Normalized;
            if (alive && health > 0f && health < lowHealthBelow)
            {
                if (!m_LowHealth.IsPlaying)
                    m_LowHealth = Sound.Player.StartLoop(lowHealthLoop, transform, this);
                m_LowHealth.SetInput(1f - health / lowHealthBelow);
            }
            else if (m_LowHealth.IsPlaying)
            {
                m_LowHealth.Stop(0.3f);
            }
        }

        // The match context is created at runtime, so subscribe when it shows up.
        private void UpdateOutOfBounds()
        {
            if (m_Match == null && MatchContext.TryGetInstance(out var match))
            {
                m_Match = match;
                m_ShipId = ShipOwner.IdOf(gameObject);
                m_Match.ShipOutOfBoundsChanged += OnOutOfBounds;
            }

            if (!m_Outside)
                return;
            var seconds = Mathf.CeilToInt(m_Deadline - Time.time);
            if (seconds <= 0 || seconds == m_LastTickSecond)
                return;
            m_LastTickSecond = seconds;
            var tick = seconds <= finalTickSeconds && outOfBoundsFinalTick != null ? outOfBoundsFinalTick : outOfBoundsTick;
            Sound.Player.Play(tick, transform, this);
        }

        private void OnOutOfBounds(ShipOutOfBoundsEvent change)
        {
            if (change.ShipId != m_ShipId)
                return;
            m_Outside = change.IsOutside;
            m_Deadline = change.Deadline;
            m_LastTickSecond = 0;
            if (change.IsOutside)
                Sound.Player.Play(outOfBoundsLeft, transform, this);
            else if (m_Lifecycle == null || m_Lifecycle.IsAlive)
                Sound.Player.Play(outOfBoundsReturned, transform, this);
        }

        private void OnDamaged(ShipDamage damage)
        {
            if (damage.Fatal)
                return; // the death sound covers it
            Sound.Player.Play(damage.Critical && hullHitCritical != null ? hullHitCritical : hullHit, damage.Point, this);
        }

        private void OnShieldDamaged(ShipDamage damage) => Sound.Player.Play(shieldHit, damage.Point, this);
        private void OnShieldBroken() => Sound.Player.Play(shieldBroken, transform, this);
        private void OnShieldRestored() => Sound.Player.Play(shieldBackOnline, transform, this);

        private void OnImpacted(ImpactInfo impact)
        {
            if (impact.Source != ImpactSource.Wall && impact.Source != ImpactSource.Ship)
                return;
            if (impact.Speed < quietestBumpSpeed)
                return;
            var strength = Mathf.InverseLerp(quietestBumpSpeed, loudestBumpSpeed, impact.Speed);
            if (collisionHard != null && strength >= hardBumpThreshold)
            {
                var hardStrength = Mathf.InverseLerp(hardBumpThreshold, 1f, strength);
                Sound.Player.Play(collisionHard, impact.Point, this, Mathf.Lerp(0.6f, 1f, hardStrength), Mathf.Lerp(1.05f, 0.9f, hardStrength));
                return;
            }
            var lightStrength = hardBumpThreshold > 0f ? Mathf.Clamp01(strength / hardBumpThreshold) : 1f;
            Sound.Player.Play(collision, impact.Point, this, Mathf.Lerp(0.3f, 1f, lightStrength), Mathf.Lerp(1.05f, 0.95f, lightStrength));
        }

        private void OnDied(ShipLifecycle _, ShipDamage __)
        {
            m_LowHealth.Stop(0.05f);
            m_Outside = false;
            Sound.Player.Play(death, (Vector2)transform.position, this);
        }

        private void OnBurst(Vector2 centre) => Sound.Player.Play(deathBurst, centre, this);

        private void OnRespawnTelegraphed(ShipLifecycle _, RespawnTelegraph telegraph) =>
            Sound.Player.Play(respawnWarning, telegraph.Position, this);

        private void OnRespawned(ShipLifecycle _) => Sound.Player.Play(respawnArrive, transform, this);
    }
}
