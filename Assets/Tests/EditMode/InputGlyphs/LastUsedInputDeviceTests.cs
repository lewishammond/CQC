using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.UI.InputGlyphs.Tests
{
    public sealed class LastUsedInputDeviceTests : InputTestFixture
    {
        private InputActionAsset m_Actions;
        private Keyboard m_Keyboard;
        private Mouse m_Mouse;
        private Gamepad m_Gamepad;

        public override void Setup()
        {
            base.Setup();
            LastUsedInputDevice.ResetForTests(listen: true);

            m_Keyboard = InputSystem.AddDevice<Keyboard>();
            m_Mouse = InputSystem.AddDevice<Mouse>();
            m_Gamepad = InputSystem.AddDevice<Gamepad>();

            m_Actions = ScriptableObject.CreateInstance<InputActionAsset>();
            var map = m_Actions.AddActionMap("UI");
            var submit = map.AddAction("Submit", InputActionType.Button, "<Keyboard>/enter");
            submit.AddBinding("<Gamepad>/buttonSouth");
            map.AddAction("Point", InputActionType.PassThrough, "<Mouse>/position");
            map.AddAction("Click", InputActionType.Button, "<Mouse>/leftButton");
            m_Actions.Enable();
        }

        public override void TearDown()
        {
            LastUsedInputDevice.ResetForTests(listen: false);
            Object.DestroyImmediate(m_Actions);
            base.TearDown();
        }

        [Test]
        public void GamepadPress_SwitchesToTheGamepadsGlyphs()
        {
            Press(m_Keyboard.enterKey);
            Release(m_Keyboard.enterKey);
            Assert.That(LastUsedInputDevice.Current, Is.EqualTo(InputGlyphSet.KeyboardMouse));

            int changes = 0;
            LastUsedInputDevice.Changed += () => changes++;
            Press(m_Gamepad.buttonSouth);
            Release(m_Gamepad.buttonSouth);

            Assert.That(LastUsedInputDevice.Current, Is.EqualTo(PlayerInputGlyphResolver.GetGlyphSet(m_Gamepad)));
            Assert.That(LastUsedInputDevice.Current, Is.Not.EqualTo(InputGlyphSet.KeyboardMouse));
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void KeyPress_SwitchesBackToKeyboard()
        {
            Press(m_Gamepad.buttonSouth);
            Release(m_Gamepad.buttonSouth);

            Press(m_Keyboard.enterKey);
            Release(m_Keyboard.enterKey);

            Assert.That(LastUsedInputDevice.Current, Is.EqualTo(InputGlyphSet.KeyboardMouse));
        }

        [Test]
        public void MouseMovement_DoesNotSwitchAwayFromTheGamepad()
        {
            Press(m_Gamepad.buttonSouth);
            Release(m_Gamepad.buttonSouth);

            Move(m_Mouse.position, new Vector2(100f, 100f));
            Move(m_Mouse.position, new Vector2(300f, 200f));

            Assert.That(LastUsedInputDevice.Current, Is.Not.EqualTo(InputGlyphSet.KeyboardMouse));
        }

        [Test]
        public void MouseClick_SwitchesToKeyboardAndMouse()
        {
            Press(m_Gamepad.buttonSouth);
            Release(m_Gamepad.buttonSouth);

            Press(m_Mouse.leftButton);
            Release(m_Mouse.leftButton);

            Assert.That(LastUsedInputDevice.Current, Is.EqualTo(InputGlyphSet.KeyboardMouse));
        }
    }
}
