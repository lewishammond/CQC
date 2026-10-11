using System;
using System.Collections;
using System.Collections.Generic;
using CQC.Game.GameModes.Game.GameModes.Implementations;
using CQC.Game.GameModes.Modes.Rules;
using UnityEngine;

namespace CQC.Game.GameModes
{
    public abstract class AbstractGameModeImplementation : ScriptableObject, IGameModeImplementation, IMustCreateRuntimeInstance
    {
        [SerializeReference, MatchRulePicker] protected List<IMatchRule> rules = new();
        
        protected const string EditorMenuLocation = "CQC/Game Mode/Impl/";
        private bool m_IsRuntimeInstance;
        private MatchRuleContext m_BoundContext;

        /// <summary>The bound match's rule context; null outside a match. Use it to read scoreboards.</summary>
        protected MatchRuleContext RuleContext => m_BoundContext;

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

            BindRules(new MatchRuleContext(match, CreateScoreboard()));

            await PrepareGameMode_Internal();
        }

        public void EndGameMode()
        {
            EnsureRuntimeInstance();
            UnbindRules();
        }

        // Safety net: a runtime instance destroyed mid-match must not leave handlers on MatchContext.
        private void OnDestroy() => UnbindRules();

        private void BindRules(MatchRuleContext ctx)
        {
            if (m_BoundContext != null)
                throw new InvalidOperationException($"{name}: rules are already bound.");

            m_BoundContext = ctx;
            foreach (IMatchRule rule in rules)
                rule?.Bind(ctx);
        }

        private void UnbindRules()
        {
            if (m_BoundContext == null)
                return;

            // Unbind in reverse so rules that depend on earlier ones tear down first.
            for (int i = rules.Count - 1; i >= 0; i--)
                rules[i]?.Unbind(m_BoundContext);

            m_BoundContext = null;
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
