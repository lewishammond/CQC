using System;
using UnityEngine;
using CQC.Game.Localization;
using UnityEngine.Localization;

namespace CQC.Game.Loading
{
    [CreateAssetMenu(fileName = "Loading States", menuName = "CQC/Loading/Loading States", order = -860)]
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
        [SerializeField, Tooltip("Status shown on the loading screen; {0} is the loader's detail. Edit the text in the UI string table.")]
        private LocalizedString descriptionText;

        public LoadingState State => state;
        public string Description => descriptionText.Resolve();

        public string GetDescription(string detail) => Format(Description, detail);

        /// <summary><paramref name="description"/> with {0} replaced by <paramref name="detail"/>, when there is one.</summary>
        public static string Format(string description, string detail)
        {
            if (string.IsNullOrWhiteSpace(detail))
                return description;

            return string.IsNullOrWhiteSpace(description)
                ? detail
                : description.Replace("{0}", detail);
        }
    }
}
