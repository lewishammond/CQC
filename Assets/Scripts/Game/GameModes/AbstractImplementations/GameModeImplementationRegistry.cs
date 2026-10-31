using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.GameModes
{
    /// <summary>
    /// Links each player-facing <see cref="GameModeDescription"/> to the implementation that runs it, so menus and UI
    /// only depend on descriptions. Edit it in the Content Database window.
    /// </summary>
    [CreateAssetMenu(fileName = "GameModeImplementationRegistry", menuName = "CQC/Game Mode/Implementation Registry", order = -997)]
    public sealed class GameModeImplementationRegistry : ScriptableObject
    {
        [Serializable]
        private struct Entry
        {
            public GameModeDescription description;
            public AbstractGameModeImplementation implementation;
        }

        [SerializeField] private List<Entry> entries = new();

        /// <summary>The implementation for <paramref name="description"/>, or null if none is assigned.</summary>
        /// <summary>Whether <paramref name="description"/>'s implementation has the
        /// <see cref="Modes.Rules.TeamsRequired"/> rule, making it a team mode.</summary>
        public bool UsesTeams(IGameModeDescription description)
        {
            IGameModeImplementation implementation = description != null ? GetImplementation(description) : null;
            return implementation != null && implementation.UsesTeams;
        }

        public AbstractGameModeImplementation GetImplementation(IGameModeDescription description)
        {
            if (description == null)
                return null;

            foreach (var entry in entries)
            {
                if (ReferenceEquals(entry.description, description))
                    return entry.implementation;
            }

            return null;
        }

        /// <summary>Assigns <paramref name="implementation"/> to <paramref name="description"/>; null removes the link.</summary>
        public void SetImplementation(GameModeDescription description, AbstractGameModeImplementation implementation)
        {
            if (description == null)
                throw new ArgumentNullException(nameof(description));

            entries.RemoveAll(entry => entry.description == description);
            if (implementation != null)
                entries.Add(new Entry { description = description, implementation = implementation });
        }

        private void OnValidate()
        {
            var seen = new HashSet<GameModeDescription>();
            entries.RemoveAll(entry => entry.description != null && !seen.Add(entry.description));
        }
    }
}
