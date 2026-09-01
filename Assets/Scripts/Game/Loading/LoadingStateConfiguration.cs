using System;
using UnityEngine;

namespace CQC.Game.Loading
{
    [CreateAssetMenu(fileName = "Loading States", menuName = "CQC/Loading/Loading States", order = 100)]
    public sealed class LoadingStateConfiguration : ScriptableObject
    {
        [SerializeField] private LoadingStateDefinition[] states = Array.Empty<LoadingStateDefinition>();

        public bool TryGetState(LoadingState state, out LoadingStateDefinition definition, out int index)
        {
            for (var i = 0; i < states.Length; i++)
            {
                if (states[i].State != state)
                    continue;

                definition = states[i];
                index = i;
                return true;
            }

            definition = default;
            index = -1;
            return false;
        }

        public float GetProgress(int index, float progressWithinState = 0f)
        {
            if (states.Length <= 1)
                return index <= 0 ? 0f : 1f;

            return Mathf.Clamp01((index + Mathf.Clamp01(progressWithinState)) / (states.Length - 1f));
        }
    }

    [Serializable]
    public struct LoadingStateDefinition
    {
        [SerializeField] private LoadingState state;
        [SerializeField, TextArea] private string description;

        public LoadingState State => state;
        public string Description => description;

        public string GetDescription(string detail)
        {
            if (string.IsNullOrWhiteSpace(detail))
                return Description;

            return string.IsNullOrWhiteSpace(Description)
                ? detail
                : Description.Replace("{0}", detail);
        }
    }
}
