using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.UI.InputGlyphs.Tests
{
    public sealed class MultiBindingGlyphResolverTests
    {
        private readonly List<string> paths = new();

        private static InputAction CreateAction(params string[] bindings)
        {
            var action = new InputAction("Test", InputActionType.Button);
            foreach (var binding in bindings)
                action.AddBinding(binding);
            return action;
        }

        [Test]
        public void MultipleGamepadBindings_AreAllReturnedInOrder_ForGamepadSets()
        {
            var action = CreateAction("<Gamepad>/dpad/up", "<Gamepad>/leftStick/up", "<Keyboard>/w");

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, InputGlyphSet.Xbox, paths);

            Assert.That(paths, Is.EqualTo(new[] { "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up" }));
        }

        [Test]
        public void KeyboardSet_OnlyReturnsKeyboardBindings()
        {
            var action = CreateAction("<Gamepad>/dpad/up", "<Gamepad>/leftStick/up", "<Keyboard>/w");

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, InputGlyphSet.KeyboardMouse, paths);

            Assert.That(paths, Is.EqualTo(new[] { "<Keyboard>/w" }));
        }

        [Test]
        public void SwitchSpecificBinding_OnlyAppliesToSwitch()
        {
            var action = CreateAction("<Gamepad>/buttonSouth", "<SwitchProControllerHID>/buttonNorth");

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, InputGlyphSet.Switch, paths);
            Assert.That(paths, Is.EqualTo(new[] { "<Gamepad>/buttonSouth", "<Gamepad>/buttonNorth" }));

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, InputGlyphSet.PlayStation, paths);
            Assert.That(paths, Is.EqualTo(new[] { "<Gamepad>/buttonSouth" }));
        }

        [Test]
        public void DuplicatePaths_AreReturnedOnce()
        {
            var action = CreateAction("<Gamepad>/buttonSouth", "<Gamepad>/buttonSouth");

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, InputGlyphSet.Xbox, paths);

            Assert.That(paths, Has.Count.EqualTo(1));
        }

        [Test]
        public void SubmitWildcard_FallsBackToDefaultButtons()
        {
            var action = CreateAction("*/{Submit}");

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, InputGlyphSet.Xbox, paths);
            Assert.That(paths, Is.EqualTo(new[] { "<Gamepad>/buttonSouth" }));

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, InputGlyphSet.KeyboardMouse, paths);
            Assert.That(paths, Is.EqualTo(new[] { "<Keyboard>/enter" }));
        }

        [Test]
        public void SingleBindingWrapper_ReturnsFirstPath()
        {
            var action = CreateAction("<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");

            Assert.That(PlayerInputGlyphResolver.GetControlPathForGlyphSet(action, InputGlyphSet.Xbox),
                Is.EqualTo("<Gamepad>/dpad/up"));
        }

        [Test]
        public void OneDAxisComposite_IsOneEntryPositiveFirst_ForKeyboardOnly()
        {
            var action = new InputAction("Direction", InputActionType.Value);
            action.AddBinding("<Gamepad>/dpad/y");
            action.AddBinding("<Gamepad>/leftStick/y");
            action.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/s")
                .With("Positive", "<Keyboard>/w");

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, InputGlyphSet.KeyboardMouse, paths);
            Assert.That(paths, Is.EqualTo(new[] { "<Keyboard>/w|<Keyboard>/s" }));

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, InputGlyphSet.Xbox, paths);
            Assert.That(paths, Is.EqualTo(new[] { "<Gamepad>/dpad/y", "<Gamepad>/leftStick/y" }));
            Assert.That(PlayerInputGlyphResolver.GetControlPathForGlyphSet(action, InputGlyphSet.KeyboardMouse),
                Is.EqualTo("<Keyboard>/w"));
        }

        [TestCase(InputGlyphSet.PlayStation, "playstation")]
        [TestCase(InputGlyphSet.Xbox, "xbox")]
        [TestCase(InputGlyphSet.Switch, "switch")]
        public void AxisBindings_UseVerticalGlyphs(InputGlyphSet set, string prefix)
        {
            var catalog = ScriptableObject.CreateInstance<InputGlyphCatalog>();
            try
            {
                catalog.ReplaceEntries(new[]
                {
                    GlyphEntry.Create(set, $"glyph:{prefix}_dpad_vertical", null, null, $"{prefix}_dpad_vertical"),
                    GlyphEntry.Create(set, $"glyph:{prefix}_stick_l_vertical", null, null, $"{prefix}_stick_l_vertical")
                });
                var action = CreateAction("<Gamepad>/dpad/y", "<Gamepad>/leftStick/y");

                PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, set, paths);
                Assert.That(InputGlyphTextFormatter.TryBuildList(catalog, set, paths, out var result), Is.True);

                Assert.That(result, Is.EqualTo(
                    $"<sprite name=\"{prefix}_dpad_vertical\"> or <sprite name=\"{prefix}_stick_l_vertical\">"));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        [TestCase(new string[0], "")]
        [TestCase(new[] { "A" }, "A")]
        [TestCase(new[] { "A", "B" }, "A or B")]
        [TestCase(new[] { "A", "B", "C" }, "A, B or C")]
        [TestCase(new[] { "A", "B", "C", "D" }, "A, B, C or D")]
        public void JoinList_FormatsAsNaturalList(string[] items, string expected)
        {
            Assert.That(InputGlyphTextFormatter.JoinList(items), Is.EqualTo(expected));
        }
    }
}
