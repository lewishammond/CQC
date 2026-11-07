using System;
using System.Collections.Generic;
using CQC.Game.Localization;
using UnityEngine;
using UnityEngine.Localization;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>
    /// The credits roll, in order: sections with a heading and their lines. People's names are typed straight in (they
    /// aren't translated); anything else, like headings or "Everyone who joined the playtests", is a String Table entry.
    /// </summary>
    [CreateAssetMenu(fileName = "Credits", menuName = "CQC/UI/Credits")]
    public sealed class CreditsData : ScriptableObject
    {
        [Serializable]
        public sealed class Line
        {
            [Tooltip("A person's or studio's name, shown as typed. Leave empty to use Note instead.")]
            public string name;
            [Tooltip("Translated text, used when Name is empty.")]
            public LocalizedString note = new();

            /// <summary>The text to show: the name, or the translated note.</summary>
            public string Text => !string.IsNullOrEmpty(name) ? name : note != null && !note.IsEmpty ? note.Resolve() : string.Empty;
        }

        [Serializable]
        public sealed class Section
        {
            [Tooltip("Section heading, e.g. \"A game by\". Shown in caps.")]
            public LocalizedString heading = new();
            public List<Line> lines = new();
        }

        [SerializeField] private List<Section> sections = new();

        public IReadOnlyList<Section> Sections => sections;
    }
}
