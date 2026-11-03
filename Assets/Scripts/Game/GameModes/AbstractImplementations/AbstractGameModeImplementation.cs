using System;
using System.Collections;
using System.Collections.Generic;
using CQC.Game.GameModes.Game.GameModes.Implementations;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.MatchSpawning;
using UnityEngine;

namespace CQC.Game.GameModes
{
    public abstract class AbstractGameModeImplementation : ScriptableObject, IGameModeImplementation, IMustCreateRuntimeInstance
    {
        [SerializeField] private RuleStore ruleStore = new();

        [SerializeField, Tooltip("How the default respawn weighs threats when picking where a dead ship comes back.")]
        private SafestSpawnerSettings respawnPoints = new();

        [SerializeField, Tooltip("Adds the AI pilot to this mode's bots. Empty leaves bots spawned but idle.")]
        private BotPilotInstallerAsset botPilotInstaller;

        protected const string EditorMenuLocation = "CQC/Game Mode/Implementations/";
        private bool m_IsRuntimeInstance;
        private bool m_IsMatchStarted;
        private MatchIntroRule m_DefaultIntroRule;
        private IScoreboard m_Scoreboard;

        private IMatchSpawnBehaviour m_SpawnBehaviour;

        /// <summary>How this mode puts players and bots into the arena.</summary>
        public IMatchSpawnBehaviour SpawnBehaviour => m_SpawnBehaviour ??= CreateSpawnBehaviour();

        /// <summary>
        /// Override to spawn differently: teams on their own spawners, waves, spectators. The default puts players on
        /// their numbered spawners and bots on the empty ones.
        /// </summary>
        protected virtual IMatchSpawnBehaviour CreateSpawnBehaviour()
            => new DefaultMatchSpawnBehaviour(CreateBotPilotInstaller());

        /// <summary>
        /// Override to make this mode's bots fly differently. The default uses the Bot Pilot Installer asset; null leaves
        /// bots spawned but idle.
        /// </summary>
        protected virtual IBotPilotInstaller CreateBotPilotInstaller() => botPilotInstaller != null ? botPilotInstaller : null;

        /// <summary>Respawn wait when the mode has no <see cref="IRespawnTimeRule"/>.</summary>
        public const float DefaultRespawnSeconds = 3f;

        private IMatchRespawnBehaviour m_RespawnBehaviour;

        /// <summary>Whether, when and where this mode's dead ships come back.</summary>
        public IMatchRespawnBehaviour RespawnBehaviour => m_RespawnBehaviour ??= CreateRespawnBehaviour();

        /// <summary>
        /// Override to respawn differently: limited lives (return <see cref="RespawnPlan.Never"/> once they run out,
        /// see <see cref="NoRespawnBehaviour"/>), waves, team spawns. The default brings every ship back after the
        /// <see cref="IRespawnTimeRule"/>'s wait (or <see cref="DefaultRespawnSeconds"/>) at the spawner where it is least
        /// likely to be killed.
        /// </summary>
        protected virtual IMatchRespawnBehaviour CreateRespawnBehaviour()
            => new SafestSpawnerRespawnBehaviour(
                () => TryGetRule(out IRespawnTimeRule rule) ? rule.RespawnSeconds : DefaultRespawnSeconds,
                respawnPoints);

        /// <summary>The bound match's rule context; null outside a match. Use it to read scoreboards.</summary>
        protected MatchRuleContext RuleContext => ruleStore.BoundContext;

        public T CreateRuntimeInstance<T>(T asset)
            where T : AbstractGameModeImplementation
        {
            if (asset == null)
                throw new ArgumentNullException(nameof(asset));

            if (!Application.isPlaying)
                throw new InvalidOperationException(
                    "Runtime game-mode instances can only be created in Play Mode.");

            T instance = Instantiate(asset);
            instance.m_IsRuntimeInstance = true;
            return instance;
        }

        T IMustCreateRuntimeInstance.CreateRuntimeInstance<T>(T asset)
        {
            if (asset is not AbstractGameModeImplementation gameModeImplementation)
                throw new ArgumentException(
                    $"{typeof(T).Name} must derive from {nameof(AbstractGameModeImplementation)}.",
                    nameof(asset));

            return (T)(object)CreateRuntimeInstance(gameModeImplementation);
        }

        private void EnsureRuntimeInstance()
        {
            if (Application.isPlaying && !m_IsRuntimeInstance)
            {
                throw new InvalidOperationException(
                    $"{name} is an asset/template. Create a runtime instance first.");
            }
        }
        
        public async Awaitable PrepareGameMode()
        {
            EnsureRuntimeInstance();

            await Awaitable.MainThreadAsync();

            MatchContext match = MatchContext.Instance;
            if (match == null)
                throw new InvalidOperationException($"{name}: no {nameof(MatchContext)} in the loaded scene.");

            m_Scoreboard = CreateScoreboard();
            ruleStore.Bind(new MatchRuleContext(match, m_Scoreboard), GetType());

            await PrepareGameMode_Internal();
        }

        /// <summary>
        /// This match's scores, from <see cref="PrepareGameMode"/> on. Kept after <see cref="EndGameMode"/> so the
        /// results screen can read the final scores.
        /// </summary>
        public IScoreboard Scoreboard => m_Scoreboard;

        /// <summary>True between <see cref="StartMatch"/> and <see cref="EndGameMode"/>.</summary>
        public bool IsMatchStarted => m_IsMatchStarted;

        /// <summary>How this mode opens. Modes without a <see cref="MatchIntroRule"/> get the standard intro.</summary>
        public MatchIntroRule IntroRule => TryGetRule(out MatchIntroRule rule)
            ? rule
            : m_DefaultIntroRule ??= new MatchIntroRule();

        /// <summary>Begins play once the match intro is over. Call after <see cref="PrepareGameMode"/>.</summary>
        public void StartMatch()
        {
            EnsureRuntimeInstance();
            if (m_IsMatchStarted)
                throw new InvalidOperationException($"{name}: the match has already started.");

            m_IsMatchStarted = true;
            ruleStore.NotifyMatchStarted();
            OnMatchStarted();
        }

        public void EndGameMode()
        {
            EnsureRuntimeInstance();
            m_IsMatchStarted = false;
            ruleStore.Unbind();
        }

        /// <summary>Called once play begins, after the rules have been told.</summary>
        protected virtual void OnMatchStarted()
        {
        }

        // Safety net: a runtime instance destroyed mid-match must not leave handlers on MatchContext.
        private void OnDestroy() => ruleStore?.Unbind();

        /// <summary>
        /// Fills <paramref name="results"/> with every setting players may change, in rule order, for menus to list.
        /// The settings write straight into this object's rules, so menus must call it on a scratch copy
        /// (<see cref="CreateSettingsPreview"/>), never on the asset.
        /// </summary>
        public void GetRuleSettings(List<RuleSetting> results) => ruleStore.GetSettings(results);

        /// <summary>
        /// A throwaway copy for menus to read and step settings on without touching the asset. Destroy it when done.
        /// </summary>
        public AbstractGameModeImplementation CreateSettingsPreview()
        {
            var preview = Instantiate(this);
            preview.name = name;
            preview.hideFlags = HideFlags.DontSave;
            return preview;
        }

        /// <summary>Applies player-chosen rule values. Runtime instances only, and only before the match starts.</summary>
        public void ApplyRuleOverrides(MatchRuleOverrides overrides)
        {
            if (!m_IsRuntimeInstance)
                throw new InvalidOperationException($"{name}: rule overrides must be applied to a runtime instance, not the asset.");
            ruleStore.ApplyOverrides(overrides);
        }

        /// <summary>The first rule of type <typeparamref name="T"/>; throws if absent. Use for [RequireMatchRule] rules.</summary>
        protected T GetRule<T>() where T : class, IMatchRule => ruleStore.Get<T>();

        /// <summary>The first rule of type <typeparamref name="T"/>, e.g. for HUDs to observe; false if absent.</summary>
        public bool TryGetRule<T>(out T rule) where T : class, IMatchRule => ruleStore.TryGet(out rule);

        // Re-adds required rules removed or swapped in the inspector.
        protected virtual void OnValidate()
        {
            ruleStore ??= new RuleStore();
            ruleStore.AddMissingRequired(GetType());
        }

        public bool ShouldEndMatch()
        {
            EnsureRuntimeInstance();
            return ShouldEndMatch_Internal();
        }

        public void TickGameMode()
        {
            EnsureRuntimeInstance();
            TickGameMode_Internal();
        }
        
        /// <summary>Creates this mode's scoreboard, e.g. int for kill-based modes, float for timed modes.</summary>
        protected abstract IScoreboard CreateScoreboard();
        protected abstract Awaitable PrepareGameMode_Internal();
        protected abstract bool ShouldEndMatch_Internal();
        protected abstract void TickGameMode_Internal();
    }
}
