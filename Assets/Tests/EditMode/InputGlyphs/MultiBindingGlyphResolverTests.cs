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
        public void MultipleGamepadBindings_AreAllReturned_SticksFirst()
        {
            var action = CreateAction("<Gamepad>/dpad/up", "<Gamepad>/leftStick/up", "<Keyboard>/w");

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, InputGlyphSet.Xbox, paths);

            Assert.That(paths, Is.EqualTo(new[] { "<Gamepad>/leftStick/up", "<Gamepad>/dpad/up" }));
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
        public void SingleBindingWrapper_ReturnsPrimaryPath_StickOverDpad()
        {
            var action = CreateAction("<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");

            Assert.That(PlayerInputGlyphResolver.GetControlPathForGlyphSet(action, InputGlyphSet.Xbox),
                Is.EqualTo("<Gamepad>/leftStick/up"));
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
            Assert.That(paths, Is.EqualTo(new[] { "<Gamepad>/leftStick/y", "<Gamepad>/dpad/y" }));
            Assert.That(PlayerInputGlyphResolver.GetControlPathForGlyphSet(action, InputGlyphSet.KeyboardMouse),
                Is.EqualTo("<Keyboard>/w"));
        }

        [TestCase(InputGlyphSet.PlayStation, "playstation")]
        [TestCase(InputGlyphSet.Xbox, "xbox")]
        [TestCase(InputGlyphSet.Switch, "switch")]
        public void AxisBindings_ShowOnlyTheStickVerticalGlyph(InputGlyphSet set, string prefix)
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

                Assert.That(result, Is.EqualTo($"<sprite name=\"{prefix}_stick_l_vertical\">"));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void KeyboardLetters_WinOverArrowKeys()
        {
            var action = CreateAction("<Keyboard>/upArrow", "<Keyboard>/w");

            Assert.That(PlayerInputGlyphResolver.GetControlPathForGlyphSet(action, InputGlyphSet.KeyboardMouse),
                Is.EqualTo("<Keyboard>/w"));
        }

        private static InputAction CreateNavigate()
        {
            var action = new InputAction("Navigate", InputActionType.PassThrough);
            action.AddCompositeBinding("2DVector")
                .With("Up", "<Gamepad>/leftStick/up").With("Down", "<Gamepad>/leftStick/down")
                .With("Left", "<Gamepad>/leftStick/left").With("Right", "<Gamepad>/leftStick/right");
            action.AddBinding("<Gamepad>/dpad");
            action.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/s").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/a").With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/d").With("Right", "<Keyboard>/rightArrow");
            return action;
        }

        [Test]
        public void PartFilter_KeepsOnlyTheNamedDirections()
        {
            var action = CreateNavigate();
            var parts = new[] { "up", "down" };

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, InputGlyphSet.KeyboardMouse, paths, null, parts);
            Assert.That(paths, Is.EqualTo(new[] { "<Keyboard>/w|<Keyboard>/s", "<Keyboard>/upArrow|<Keyboard>/downArrow" }));

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, InputGlyphSet.Xbox, paths, null, parts);
            Assert.That(paths, Is.EqualTo(new[] { "<Gamepad>/leftStick/up|<Gamepad>/leftStick/down", "<Gamepad>/dpad/up|<Gamepad>/dpad/down" }));
        }

        [Test]
        public void FilteredNavigateToken_ShowsTheCombinedStickGlyph()
        {
            var catalog = ScriptableObject.CreateInstance<InputGlyphCatalog>();
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            try
            {
                catalog.ReplaceEntries(new[]
                {
                    GlyphEntry.Create(InputGlyphSet.Xbox, "glyph:xbox_stick_l_vertical", null, null, "xbox_stick_l_vertical"),
                    GlyphEntry.Create(InputGlyphSet.Xbox, "glyph:xbox_dpad_vertical", null, null, "xbox_dpad_vertical")
                });
                var map = asset.AddActionMap("UI");
                var navigate = map.AddAction("Navigate", InputActionType.PassThrough);
                navigate.AddBinding("<Gamepad>/dpad");
                navigate.AddCompositeBinding("2DVector")
                    .With("Up", "<Gamepad>/leftStick/up").With("Down", "<Gamepad>/leftStick/down");

                var text = InputGlyphTextFormatter.Replace("[Input:UI/Navigate:up,down] Browse", asset, catalog, InputGlyphSet.Xbox);

                Assert.That(text, Does.StartWith("<sprite name=\"xbox_stick_l_vertical\">"));
                Assert.That(text, Does.EndWith(" Browse"));
            }
            finally
            {
                Object.DestroyImmediate(asset);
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
