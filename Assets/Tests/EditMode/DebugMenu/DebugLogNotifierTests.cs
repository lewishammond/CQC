#if EXT_DEBUG_ENABLE

using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.DebugMenu.Tests
{
    /// <summary>Warnings show yellow, errors, asserts and exceptions show red, and plain logs stay uncoloured.</summary>
    public sealed class DebugLogNotifierTests
    {
        private const string Yellow = "#FFD200";
        private const string Red = "#FF3B30";

        [Test]
        public void LogIsNotColoured()
        {
            Assert.AreEqual("hello", DebugLogNotifier.Colour(LogType.Log, "hello"));
        }

        [Test]
        public void WarningIsYellow()
        {
            Assert.AreEqual($"<color={Yellow}>hello</color>", DebugLogNotifier.Colour(LogType.Warning, "hello"));
        }

        [Test]
        public void ErrorIsRed()
        {
            Assert.AreEqual($"<color={Red}>hello</color>", DebugLogNotifier.Colour(LogType.Error, "hello"));
        }

        [Test]
        public void AssertIsRed()
        {
            Assert.AreEqual($"<color={Red}>hello</color>", DebugLogNotifier.Colour(LogType.Assert, "hello"));
        }

        [Test]
        public void ExceptionIsRed()
        {
            Assert.AreEqual($"<color={Red}>hello</color>", DebugLogNotifier.Colour(LogType.Exception, "hello"));
        }

        [Test]
        public void DurationIsBriefForLogDetailForWarningAndWarningForErrors()
        {
            Assert.AreEqual(DebugNotify.Brief, DebugLogNotifier.DurationFor(LogType.Log));
            Assert.AreEqual(DebugNotify.Detail, DebugLogNotifier.DurationFor(LogType.Warning));
            Assert.AreEqual(DebugNotify.Warning, DebugLogNotifier.DurationFor(LogType.Error));
        }
    }
}

#endif
