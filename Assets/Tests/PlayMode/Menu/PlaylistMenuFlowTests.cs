#if UNITY_EDITOR
using System.Collections;
using CQC.Game.GameModes;
using CQC.Game.Loading;
using CQC.Game.Menu.Transitions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CQC.Game.Menu.PlaylistMenu.Tests
{
    /// <summary>Drives the Playlist menu scene with a virtual gamepad.</summary>
    public sealed class PlaylistMenuFlowTests : InputTestFixture
    {
        private const string PlaylistScene = "PlaylistMenu";
        private const string GameModeSelectScene = "GameModeSelect";
        private const string MapSelectScene = "MapSelect";
        private const string ModePath = "Assets/Data/GameModes/Deathmatch.asset";

        private Gamepad m_Gamepad;

        // Not [UnitySetUp]: that can run before InputTestFixture.Setup, which would then remove the gamepad.
        private IEnumerator OpenPlaylistMenu()
        {
            m_Gamepad = InputSystem.AddDevice<Gamepad>();
            SharedInputActionsReset.Run();
            GameStartupInfo.Clear();
            var mode = AssetDatabase.LoadAssetAtPath<GameModeDescription>(ModePath);
            Assert.That(mode, Is.Not.Null, ModePath);
            for (int i = 0; i < 3; i++)
                GameStartupInfo.Playlist.Add(mode, null, null);

            SceneManager.LoadScene(PlaylistScene);
            yield return WaitFrames(3);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(PlaylistScene));
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            while (SceneTransitioner.IsTransitioning)
                yield return null;
            GameStartupInfo.Clear();
        }

        [UnityTest]
        public IEnumerator Cancel_UndoesLastAdd_AndReturnsToMapSelect()
        {
            yield return OpenPlaylistMenu();
            yield return Tap(m_Gamepad.buttonEast);

            Assert.That(GameStartupInfo.Playlist.Count, Is.EqualTo(2));
            Assert.That(GameStartupInfo.GameMode, Is.Not.Null);
            yield return WaitForScene(MapSelectScene);
        }

        [UnityTest]
        public IEnumerator Remove_DeletesSelectedEntry()
        {
            yield return OpenPlaylistMenu();
            yield return Tap(m_Gamepad.dpad.up);
            Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("Entry 2"));

            yield return Tap(m_Gamepad.selectButton);

            Assert.That(GameStartupInfo.Playlist.Count, Is.EqualTo(2));
            Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("Entry 2"));
        }

        [UnityTest]
        public IEnumerator Remove_OnOnlyEntry_EndsPlaylist_AndReturnsToGameModeSelect()
        {
            yield return OpenPlaylistMenu();
            yield return Tap(m_Gamepad.selectButton);
            yield return Tap(m_Gamepad.selectButton);
            Assert.That(GameStartupInfo.Playlist.Count, Is.EqualTo(1));

            yield return Tap(m_Gamepad.selectButton);

            Assert.That(GameStartupInfo.HasPlaylist, Is.False);
            yield return WaitForScene(GameModeSelectScene);
        }

        [UnityTest]
        public IEnumerator AddMore_GoesToGameModeSelect_KeepingPlaylist()
        {
            yield return OpenPlaylistMenu();
            yield return Tap(m_Gamepad.buttonWest);

            yield return WaitForScene(GameModeSelectScene);
            Assert.That(GameStartupInfo.Playlist.Count, Is.EqualTo(3));
        }

        private IEnumerator Tap(ButtonControl button)
        {
            Press(button);
            yield return WaitFrames(2);
            Release(button);
            yield return WaitFrames(2);
        }

        private static IEnumerator WaitFrames(int frames)
        {
            for (int i = 0; i < frames; i++)
                yield return null;
        }

        private static IEnumerator WaitForScene(string scene)
        {
            float timeout = Time.realtimeSinceStartup + 10f;
            while ((SceneManager.GetActiveScene().name != scene || SceneTransitioner.IsTransitioning) && Time.realtimeSinceStartup < timeout)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(scene));
        }
    }
}
#endif
