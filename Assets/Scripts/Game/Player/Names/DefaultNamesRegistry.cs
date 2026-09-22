using System;
using UnityEngine;

namespace CQC.Game.Player.Names
{
    [CreateAssetMenu(
        fileName = "NamesRegistry",
        menuName = "CQC/Player/Names/Default Names",
        order = 0)]
    public class DefaultNamesRegistry : ScriptableObject
    {
        [SerializeField, HideInInspector]
        private byte[] names = Array.Empty<byte>();

        public int Count => names.Length / 3;

        public string GetName(int index)
        {
            if ((uint)index >= (uint)Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            int offset = index * 3;

            return string.Create(3, (names, offset), static (chars, state) =>
            {
                chars[0] = (char)state.names[state.offset];
                chars[1] = (char)state.names[state.offset + 1];
                chars[2] = (char)state.names[state.offset + 2];
            });
        }

        public string GetRandomName()
        {
            if (Count == 0)
                return string.Empty;

            return GetName(UnityEngine.Random.Range(0, Count));
        }

#if UNITY_EDITOR
        public void EditorSetNames(string[] values)
        {
            names = new byte[values.Length * 3];

            for (int i = 0; i < values.Length; i++)
            {
                string value = values[i].ToUpperInvariant();
                int offset = i * 3;

                names[offset]     = (byte)value[0];
                names[offset + 1] = (byte)value[1];
                names[offset + 2] = (byte)value[2];
            }
        }
#endif
    }
}