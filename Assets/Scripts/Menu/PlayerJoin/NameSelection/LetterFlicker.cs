using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.Menu.PlayerJoin.NameSelection
{
    public class LetterFlicker : MonoBehaviour
    {
        private enum Direction
        {
            Up,
            Down
        }

        [SerializeField] private TMP_Text letterText;
        [SerializeField] private ValidCharactersReference charactersReference;
        [SerializeField] private PlayerInput input;
        private bool isSelected = true;

        private void OnEnable()
        {
            input.actions["ChangeLetter"].started += Started;
        }

        private void Started(InputAction.CallbackContext obj)
        {
            var readValue = obj.ReadValue<float>();
            switch (readValue)
            {
                case > 0f:
                    MoveLetter(Direction.Up);
                    break;
                case < 0f:
                    MoveLetter(Direction.Down);
                    break;
            }
        }

        private void MoveLetter(Direction dir)
        {
            var currentChar = GetCurrentCharacter();

            char nextChar;
            switch (dir)
            {
                case Direction.Up:
                    nextChar = charactersReference.GetPrevious(currentChar);
                    break;
                case Direction.Down:
                    nextChar = charactersReference.GetNext(currentChar);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(dir), dir, null);
            }

            letterText.text = nextChar.ToString();
        }

        private char GetCurrentCharacter()
        {
            return char.Parse(letterText.text);
        }
    }
}