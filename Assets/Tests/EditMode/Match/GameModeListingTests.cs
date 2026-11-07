using System.Collections.Generic;
using CQC.Game.GameModes;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Match.Tests
{
    /// <summary><see cref="GameModeUtil.GetListedModes"/>: team variants are reached through their solo mode, not listed.</summary>
    public sealed class GameModeListingTests
    {
        private readonly List<Object> m_Created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in m_Created)
                Object.DestroyImmediate(created);
            m_Created.Clear();
        }

        private GameModeDescription Mode(string name, GameModeDescription teamVariant = null)
        {
            var mode = ScriptableObject.CreateInstance<GameModeDescription>();
            mode.name = name;
            m_Created.Add(mode);
            if (teamVariant != null)
            {
                var so = new SerializedObject(mode);
                so.FindProperty("teamVariant").objectReferenceValue = teamVariant;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return mode;
        }

        private GameModeDatabase Database(params GameModeDescription[] modes)
        {
            var db = ScriptableObject.CreateInstance<GameModeDatabase>();
            m_Created.Add(db);
            var so = new SerializedObject(db);
            SerializedProperty list = so.FindProperty("gameModes");
            list.arraySize = modes.Length;
            for (int i = 0; i < modes.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = modes[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return db;
        }

        [Test]
        public void GetListedModes_HidesTeamVariants_ButKeepsTheirSoloModes()
        {
            GameModeDescription teamKoth = Mode("TeamKingOfTheHill");
            GameModeDescription koth = Mode("KingOfTheHill", teamKoth);
            GameModeDescription teamDm = Mode("TeamDeathmatch");
            GameModeDescription dm = Mode("Deathmatch", teamDm);
            GameModeDescription ctf = Mode("CaptureTheFlag");
            var listed = new List<GameModeDescription>();

            GameModeUtil.GetListedModes(Database(dm, teamDm, ctf, koth, teamKoth), listed);

            CollectionAssert.AreEqual(new[] { dm, ctf, koth }, listed);
            Assert.That(koth.TeamVariant, Is.SameAs(teamKoth));
            Assert.That(teamKoth.IsTeamVariantOf(koth), Is.True);
        }

        [Test]
        public void GetListedModes_ListsATeamModeWhoseSoloModeIsMissing()
        {
            GameModeDescription teamKoth = Mode("TeamKingOfTheHill");
            Mode("KingOfTheHill", teamKoth);
            var listed = new List<GameModeDescription>();

            GameModeUtil.GetListedModes(Database(teamKoth), listed);

            CollectionAssert.AreEqual(new[] { teamKoth }, listed);
        }

        [Test]
        public void TeamVariant_PointingAtItself_IsIgnored()
        {
            GameModeDescription mode = Mode("Odd");
            var so = new SerializedObject(mode);
            so.FindProperty("teamVariant").objectReferenceValue = mode;
            so.ApplyModifiedPropertiesWithoutUndo();
            var listed = new List<GameModeDescription>();

            GameModeUtil.GetListedModes(Database(mode), listed);

            Assert.That(mode.TeamVariant, Is.Null);
            CollectionAssert.AreEqual(new[] { mode }, listed);
        }
    }
}
