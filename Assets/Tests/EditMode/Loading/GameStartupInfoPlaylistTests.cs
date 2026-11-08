using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Maps;
using CQC.Game.Menu.PlaylistMenu;
using Game.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CQC.Game.Loading.Tests
{
    public sealed class GameStartupInfoPlaylistTests
    {
        private readonly List<Object> m_Created = new();
        private GameObject m_DatabaseObject;
        private LivePlayerDatabase m_Database;
        private Map m_Map;
        private MapVariant m_Variant;
        private GameModeDescription m_ModeA;
        private GameModeDescription m_ModeB;

        [SetUp]
        public void SetUp()
        {
            GameStartupInfo.Clear();
            m_DatabaseObject = new GameObject("Player Database Test");
            m_Database = m_DatabaseObject.AddComponent<LivePlayerDatabase>();

            m_Map = Create<Map>();
            m_Variant = Create<MapVariant>();
            var variantSo = new SerializedObject(m_Variant);
            variantSo.FindProperty("map").objectReferenceValue = m_Map;
            variantSo.ApplyModifiedPropertiesWithoutUndo();
            var mapSo = new SerializedObject(m_Map);
            mapSo.FindProperty("minPlayers").intValue = 1;
            mapSo.FindProperty("maxPlayers").intValue = 4;
            mapSo.FindProperty("inRelease").intValue = ~0;
            var variants = mapSo.FindProperty("variants");
            variants.arraySize = 1;
            variants.GetArrayElementAtIndex(0).objectReferenceValue = m_Variant;
            mapSo.ApplyModifiedPropertiesWithoutUndo();

            m_ModeA = CreateMode();
            m_ModeB = CreateMode();
        }

        [TearDown]
        public void TearDown()
        {
            GameStartupInfo.Clear();
            Object.DestroyImmediate(m_DatabaseObject);
            foreach (var created in m_Created)
                Object.DestroyImmediate(created);
            m_Created.Clear();
        }

        [Test]
        public void TryCreateLoadingParams_LoadsPlaylistEntryAtIndex()
        {
            GameStartupInfo.Playlist.Add(m_ModeA, m_Map, m_Variant);
            GameStartupInfo.Playlist.Add(m_ModeB, m_Map, m_Variant);
            GameStartupInfo.PlaylistIndex = 1;

            Assert.That(GameStartupInfo.HasPendingGame, Is.True);
            Assert.That(GameStartupInfo.TryCreateLoadingParams(m_Database, out var loadingParams), Is.True);
            Assert.That(loadingParams.GameModeDescription, Is.SameAs(m_ModeB));
            Assert.That(loadingParams.Map, Is.SameAs(m_Variant));
            Assert.That(loadingParams.Playlist, Is.SameAs(GameStartupInfo.Playlist));
            Assert.That(loadingParams.PlaylistIndex, Is.EqualTo(1));
        }

        [Test]
        public void PlaylistBack_UndoesTheLastAddAndRestoresItsChoice()
        {
            GameStartupInfo.Playlist.Add(m_ModeA, m_Map, m_Variant);
            GameStartupInfo.Playlist.Add(m_ModeB, m_Map, m_Variant);

            var removed = PlaylistMenuController.UndoLastAdd(GameStartupInfo.Playlist);

            Assert.That(removed.Mode, Is.SameAs(m_ModeB));
            Assert.That(GameStartupInfo.Playlist.Count, Is.EqualTo(1));
            Assert.That(GameStartupInfo.Playlist[0].Mode, Is.SameAs(m_ModeA));
            Assert.That(GameStartupInfo.GameMode, Is.SameAs(m_ModeB));
            Assert.That(GameStartupInfo.Map, Is.SameAs(m_Variant));
        }

        [Test]
        public void PlaylistBack_OnARandomEntry_ClearsTheMap()
        {
            GameStartupInfo.SetMap(m_Variant);
            GameStartupInfo.Playlist.Add(m_ModeA, null, null);

            PlaylistMenuController.UndoLastAdd(GameStartupInfo.Playlist);

            Assert.That(GameStartupInfo.Playlist.IsEmpty, Is.True);
            Assert.That(GameStartupInfo.GameMode, Is.SameAs(m_ModeA));
            Assert.That(GameStartupInfo.Map, Is.Null);
        }

        [Test]
        public void PlaylistBack_OnAnEmptyPlaylist_DoesNothing()
        {
            Assert.That(PlaylistMenuController.UndoLastAdd(GameStartupInfo.Playlist), Is.Null);
            Assert.That(GameStartupInfo.GameMode, Is.Null);
        }

        [Test]
        public void TryCreateLoadingParams_RollsRandomMapEntries()
        {
            GameStartupInfo.Playlist.Add(m_ModeA, null, null);

            GameStartupInfo.TryCreateLoadingParams(m_Database, out var loadingParams);

            Assert.That(loadingParams.Map, Is.SameAs(m_Variant));
        }

        [Test]
        public void TryCreateLoadingParams_WithoutPlaylist_LeavesPlaylistFieldsUnset()
        {
            GameStartupInfo.SetGameMode(m_ModeA);

            GameStartupInfo.TryCreateLoadingParams(m_Database, out var loadingParams);

            Assert.That(loadingParams.Playlist, Is.Null);
            Assert.That(loadingParams.PlaylistIndex, Is.EqualTo(-1));
        }

        [Test]
        public void ClearMatchChoices_KeepsPlaylist()
        {
            GameStartupInfo.Playlist.Add(m_ModeA, m_Map, m_Variant);
            GameStartupInfo.SetGameMode(m_ModeB);
            GameStartupInfo.SetMap(m_Variant);

            GameStartupInfo.ClearMatchChoices();

            Assert.That(GameStartupInfo.GameMode, Is.Null);
            Assert.That(GameStartupInfo.Map, Is.Null);
            Assert.That(GameStartupInfo.HasPlaylist, Is.True);
            Assert.That(GameStartupInfo.HasPendingGame, Is.True);
        }

        [Test]
        public void ClearPlaylist_EndsPlaylistAndResetsIndex()
        {
            GameStartupInfo.Playlist.Add(m_ModeA, m_Map, m_Variant);
            GameStartupInfo.PlaylistIndex = 3;

            GameStartupInfo.ClearPlaylist();

            Assert.That(GameStartupInfo.HasPlaylist, Is.False);
            Assert.That(GameStartupInfo.HasPendingGame, Is.False);
            Assert.That(GameStartupInfo.PlaylistIndex, Is.EqualTo(0));
        }

        [Test]
        public void LoadPlaylist_CopiesEntriesAndNameAndMarksItLoaded()
        {
            GameStartupInfo.Playlist.Add(m_ModeA, m_Map, m_Variant);
            GameStartupInfo.PlaylistIndex = 1;
            var saved = new CQC.Game.Playlists.Playlist { Name = "Friday" };
            saved.Add(m_ModeB, null, null);
            saved.Add(m_ModeA, m_Map, m_Variant);

            GameStartupInfo.LoadPlaylist(saved);

            var active = GameStartupInfo.Playlist;
            Assert.AreNotSame(saved, active);
            Assert.AreEqual("Friday", active.Name);
            Assert.AreEqual(2, active.Count);
            Assert.AreSame(m_ModeB, active[0].Mode);
            Assert.AreEqual(0, GameStartupInfo.PlaylistIndex);
            Assert.IsTrue(GameStartupInfo.IsPlaylistLoaded);
        }

        [Test]
        public void ClearPlaylist_ForgetsThatThePlaylistWasLoaded()
        {
            var saved = new CQC.Game.Playlists.Playlist { Name = "Friday" };
            saved.Add(m_ModeA, m_Map, m_Variant);
            GameStartupInfo.LoadPlaylist(saved);

            GameStartupInfo.ClearPlaylist();
            GameStartupInfo.Playlist.Add(m_ModeB, m_Map, m_Variant);

            Assert.IsFalse(GameStartupInfo.IsPlaylistLoaded);
        }

        private GameModeDescription CreateMode()
        {
            var mode = Create<GameModeDescription>();
            var so = new SerializedObject(mode);
            var allowed = so.FindProperty("allowedMaps");
            allowed.arraySize = 1;
            var element = allowed.GetArrayElementAtIndex(0);
            element.FindPropertyRelative("map").objectReferenceValue = m_Map;
            var indices = element.FindPropertyRelative("selectedVariantIndices");
            indices.arraySize = 1;
            indices.GetArrayElementAtIndex(0).intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
            return mode;
        }

        private T Create<T>() where T : ScriptableObject
        {
            var instance = ScriptableObject.CreateInstance<T>();
            m_Created.Add(instance);
            return instance;
        }
    }
}
