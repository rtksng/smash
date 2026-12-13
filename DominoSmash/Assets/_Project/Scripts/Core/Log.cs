using System;
using System.Diagnostics;
using Debug = UnityEngine.Debug;

namespace DominoSmash.Core
{
    public enum LogLevel
    {
        Verbose = 0,
        Info = 1,
        Warning = 2,
        Error = 3,
        None = 4
    }

    /// <summary>
    /// Structured, category-based logging. Verbose logs compile away unless DS_VERBOSE_LOGS is defined,
    /// so hot paths can log freely without costing anything in release builds.
    /// </summary>
    public static class Log
    {
        public static LogLevel MinimumLevel = LogLevel.Info;

        /// <summary>Raised for every message that passes the level filter (crash reporter, in-game console).</summary>
        public static event Action<LogLevel, string, string> MessageLogged;

        [Conditional("DS_VERBOSE_LOGS")]
        public static void Verbose(string category, string message)
        {
            Write(LogLevel.Verbose, category, message);
        }

        public static void Info(string category, string message)
        {
            Write(LogLevel.Info, category, message);
        }

        public static void Warn(string category, string message)
        {
            Write(LogLevel.Warning, category, message);
        }

        public static void Error(string category, string message)
        {
            Write(LogLevel.Error, category, message);
        }

        public static void Exception(string category, Exception exception)
        {
            if (exception == null) return;
            Write(LogLevel.Error, category, exception.GetType().Name + ": " + exception.Message);
            Debug.LogException(exception);
        }

        private static void Write(LogLevel level, string category, string message)
        {
            if (level < MinimumLevel) return;
            string line = "[" + category + "] " + message;
            switch (level)
            {
                case LogLevel.Warning:
                    Debug.LogWarning(line);
                    break;
                case LogLevel.Error:
                    Debug.LogError(line);
                    break;
                default:
                    Debug.Log(line);
                    break;
            }

            MessageLogged?.Invoke(level, category, message);
        }
    }
}
