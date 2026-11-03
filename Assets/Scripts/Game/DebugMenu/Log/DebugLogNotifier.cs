#if EXT_DEBUG_ENABLE

using System;
using extDebug.Notifications;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.DebugMenu
{
    /// <summary>
    /// Mirrors every Debug.Log, LogWarning, LogError and LogException to the extDebug notification feed.
    /// It wraps the handler on <c>Debug.unityLogger</c>, so the original handler still prints to the console
    /// and existing Debug calls need no changes.
    /// </summary>
    [AutoStaticsCleanup]
    internal sealed partial class DebugLogNotifier : ILogHandler
    {
        // Notify calls can log through Debug themselves; this stops them looping back into the feed.
        private static bool s_Notifying;

        private readonly ILogHandler m_Inner;

        private DebugLogNotifier(ILogHandler inner)
        {
            m_Inner = inner;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (Debug.unityLogger.logHandler is DebugLogNotifier)
                return;

            Debug.unityLogger.logHandler = new DebugLogNotifier(Debug.unityLogger.logHandler);
        }

        public void LogFormat(LogType logType, UnityEngine.Object context, string format, params object[] args)
        {
            m_Inner.LogFormat(logType, context, format, args);
            string message = args == null || args.Length == 0 ? format : string.Format(format, args);
            Notify(Colour(logType, message), DurationFor(logType));
        }

        public void LogException(Exception exception, UnityEngine.Object context)
        {
            m_Inner.LogException(exception, context);
            Notify(Coloured(RedHex, exception.Message), DebugNotify.Warning);
        }

        // Rich text tags; the default notification render draws through IMGUI labels, which support them.
        private const string YellowHex = "#FFD200";
        private const string RedHex = "#FF3B30";

        internal static string Colour(LogType logType, string message)
        {
            switch (logType)
            {
                case LogType.Log:
                    return message;
                case LogType.Warning:
                    return Coloured(YellowHex, message);
                default:
                    return Coloured(RedHex, message);
            }
        }

        private static string Coloured(string hex, string message) => $"<color={hex}>{message}</color>";

        internal static float DurationFor(LogType logType)
        {
            switch (logType)
            {
                case LogType.Log:
                    return DebugNotify.Brief;
                case LogType.Warning:
                    return DebugNotify.Detail;
                default:
                    return DebugNotify.Warning;
            }
        }

        private static void Notify(string message, float duration)
        {
            if (s_Notifying)
                return;

            s_Notifying = true;
            try
            {
                DN.Notify(message, duration);
            }
            finally
            {
                s_Notifying = false;
            }
        }
    }
}

#endif
