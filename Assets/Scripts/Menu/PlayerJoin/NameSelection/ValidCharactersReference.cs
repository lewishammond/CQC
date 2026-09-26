using CQC.Game.Player.Names;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin.NameSelection
{
    public class ValidCharactersReference : MonoBehaviour
    {
        [SerializeField] private FontValidCharactersSet validCharacters;

        public FontValidCharactersSet Set => validCharacters;

        /// <summary>All valid (uppercase) characters, sorted by code point. Empty if no set is assigned.</summary>
        public string Characters => validCharacters != null ? validCharacters.Characters : string.Empty;

        public int Count => Characters.Length;

        public char this[int index] => Characters[index];

        public bool IsValid(char c)
        {
            return validCharacters != null && validCharacters.IsValid(c);
        }

        public bool IsValidName(string name)
        {
            return validCharacters != null && validCharacters.IsValidName(name);
        }

        public string Sanitize(string value, int maxLength = int.MaxValue)
        {
            return validCharacters != null ? validCharacters.Sanitize(value, maxLength) : string.Empty;
        }

        /// <summary>Next valid character after <paramref name="current"/>, wrapping from last to first. Unknown characters yield the first.</summary>
        public char GetNext(char current)
        {
            string characters = Characters;
            if (characters.Length == 0) return '\0';

            int index = characters.IndexOf(char.ToUpperInvariant(current));
            return characters[(index + 1) % characters.Length];
        }

        /// <summary>Previous valid character before <paramref name="current"/>, wrapping from first to last. Unknown characters yield the last.</summary>
        public char GetPrevious(char current)
        {
            string characters = Characters;
            if (characters.Length == 0) return '\0';

            int index = characters.IndexOf(char.ToUpperInvariant(current));
            return characters[index <= 0 ? characters.Length - 1 : index - 1];
        }

        public char GetRandomCharacter()
        {
            return validCharacters != null ? validCharacters.GetRandomCharacter() : '\0';
        }
    }
}
