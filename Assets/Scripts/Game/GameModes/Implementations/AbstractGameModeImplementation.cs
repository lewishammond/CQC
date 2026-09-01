using System;
using System.Collections;
using CQC.Game.GameModes.Game.GameModes.Implementations;
using UnityEngine;

namespace CQC.Game.GameModes
{
    public abstract class AbstractGameModeImplementation : ScriptableObject, IGameModeImplementation, IMustCreateRuntimeInstance
    {
        internal const string EditorMenuLocation = "CQC/Game Mode/Impl/";
        private bool m_IsRuntimeInstance;

        public T CreateRuntimeInstance<T>(T asset)
            where T : IMustCreateRuntimeInstance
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

        protected void EnsureRuntimeInstance()
        {
            if (Application.isPlaying && !m_IsRuntimeInstance)
            {
                throw new InvalidOperationException(
                    $"{name} is an asset/template. Create a runtime instance first.");
            }
        }
        
        public IEnumerator PrepareGameMode()
        {
            EnsureRuntimeInstance();
            yield return PrepareGameMode_Internal();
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
        
        protected abstract IEnumerator PrepareGameMode_Internal();
        protected abstract bool ShouldEndMatch_Internal();
        protected abstract void TickGameMode_Internal();
    }
}