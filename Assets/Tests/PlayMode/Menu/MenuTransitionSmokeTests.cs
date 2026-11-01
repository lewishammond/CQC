#if UNITY_EDITOR
using System.Collections;
using CQC.Game.Loading;
using CQC.Game.Menu.Transitions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CQC.Game.Menu.PlaylistMenu.Tests
{
    /// <summary>
    /// Smoke tests for moving quickly between Game Mode Select, Map Select and the Playlist screen with a virtual
    /// gamepad. Any error or exception logged along the way fails the test.
    /// </summary>
    public sealed class MenuTransitionSmokeTests : InputTestFixture
    {
        private const string GameModeSelect = "GameModeSelect";
        private const string MapSelect = "MapSelect";
        private const string Playlist = "PlaylistMenu";
        private const string Join = "JoinMenu";
        private const float SceneTimeout = 10f;

        private Gamepad m_Gamepad;

        // Not [UnitySetUp]: that can run before InputTestFixture.Setup, which would then remove the gamepad.
        private IEnumerator OpenGameModeSelect()
        {
            m_Gamepad = InputSystem.AddDevice<Gamepad>();
            SharedInputActionsReset.Run();
            GameStartupInfo.Clear();
            SceneManager.LoadScene(GameModeSelect);
            yield return WaitForScene(GameModeSelect);
            // Mode buttons are spawned asynchronously; wait until one is selected.
            yield return WaitUntil(() => EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            while (SceneTransitioner.IsTransitioning)
                yield return null;
            GameStartupInfo.Clear();
        }

        [UnityTest]
        public IEnumerator AddingSeveralEntries_BackToBack_BuildsThePlaylist()
        {
            yield return OpenGameModeSelect();

            const int entries = 4;
            for (int i = 0; i < entries; i++) {
                yield return TapAndWait(m_Gamepad.buttonSouth, MapSelect);
                yield return TapAndWait(m_Gamepad.buttonSouth, Playlist);
                Assert.That(GameStartupInfo.Playlist.Count, Is.EqualTo(i + 1));
                if (i < entries - 1)
                    yield return TapAndWait(m_Gamepad.buttonWest, GameModeSelect);
            }

            // Add More, then back out of Game Mode Select: returns to the playlist unchanged.
            yield return TapAndWait(m_Gamepad.buttonWest, GameModeSelect);
            yield return TapAndWait(m_Gamepad.buttonEast, Playlist);
            Assert.That(GameStartupInfo.Playlist.Count, Is.EqualTo(entries));
        }

        [UnityTest]
        public IEnumerator BouncingBetweenModeAndMapSelect_StaysConsistent()
        {
            yield return OpenGameModeSelect();

            for (int i = 0; i < 6; i++) {
                yield return TapAndWait(m_Gamepad.buttonSouth, MapSelect);
                yield return TapAndWait(m_Gamepad.buttonEast, GameModeSelect);
            }

            Assert.That(GameStartupInfo.HasPlaylist, Is.False);
            Assert.That(GameStartupInfo.Map, Is.Null);
        }

        [UnityTest]
        public IEnumerator MashingButtons_DuringTransitions_SettlesOnAWorkingScreen()
        {
            yield return OpenGameModeSelect();

            // A press every other frame, cycling Submit, Cancel and Add More, regardless of transitions in flight.
            var buttons = new[] { m_Gamepad.buttonSouth, m_Gamepad.buttonEast, m_Gamepad.buttonWest, m_Gamepad.buttonSouth };
            for (int frame = 0; frame < 240; frame++) {
                var button = buttons[(frame / 2) % buttons.Length];
                if (frame % 2 == 0)
                    Press(button);
                else
                    Release(button);
                yield return null;
            }

            yield return WaitUntil(() => !SceneTransitioner.IsTransitioning);
            yield return null;

            string scene = SceneManager.GetActiveScene().name;
            Assert.That(new[] { GameModeSelect, MapSelect, Playlist, Join }, Does.Contain(scene));
            Assert.That(EventSystem.current, Is.Not.Null, $"No EventSystem in {scene}");
            Assert.That(EventSystem.current.enabled, Is.True, $"EventSystem left disabled in {scene}");

            // Join Menu's player listeners must shut down before InputTestFixture resets the Input System, or their
            // OnDisable runs against the reset state when a later test unloads the scene.
            if (scene == Join) {
                SceneManager.LoadScene(GameModeSelect);
                yield return WaitForScene(GameModeSelect);
            }
        }

        private IEnumerator TapAndWait(ButtonControl button, string scene)
        {
            Press(button);
            yield return null;
            yield return null;
            Release(button);
            yield return WaitForScene(scene);
            // Gives the new screen its first frames (async population, initial selection) before the next press.
            yield return WaitUntil(() => EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null);
        }

        private static IEnumerator WaitForScene(string scene)
        {
            float timeout = Time.realtimeSinceStartup + SceneTimeout;
            while ((SceneManager.GetActiveScene().name != scene || SceneTransitioner.IsTransitioning)
                   && Time.realtimeSinceStartup < timeout)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(scene));
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition)
        {
            float timeout = Time.realtimeSinceStartup + SceneTimeout;
            while (!condition() && Time.realtimeSinceStartup < timeout)
                yield return null;
            Assert.That(condition(), Is.True, "Timed out waiting.");
        }
    }
}
#endif
