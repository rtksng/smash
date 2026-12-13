using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DominoSmash.Core;
using UnityEngine;

namespace DominoSmash.Meta
{
    public struct CrashRecord
    {
        public string Fingerprint;
        public string Message;
        public string Stack;
        public string Utc;
        public string Scene;
        public int Count;
    }

    /// <summary>Destination for crash reports (a Crashlytics/Sentry adapter would implement this).</summary>
    public interface ICrashSink
    {
        void Report(CrashRecord record, IReadOnlyList<string> breadcrumbs);
    }

    /// <summary>
    /// Captures unhandled exceptions with a short breadcrumb trail. Reports are deduplicated by fingerprint and
    /// written to a capped local log; they leave the device only through a sink, and only with crash-report
    /// consent. Also notices sessions that ended without a clean shutdown (an OS kill looks the same as a native
    /// crash from inside the app, so those are reported as "unclean exits", not crashes).
    /// </summary>
    public sealed class CrashReporter : IDisposable
    {
        private const int MaxBreadcrumbs = 24;
        private const int MaxReportsPerSession = 20;
        private readonly string _directory;
        private readonly string _markerPath;
        private readonly Queue<string> _breadcrumbs = new Queue<string>();
        private readonly Dictionary<string, int> _seen = new Dictionary<string, int>();
        private readonly List<ICrashSink> _sinks = new List<ICrashSink>();
        private readonly object _lock = new object();
        private int _reported;
        private bool _consent;

        public bool PreviousSessionEndedUncleanly { get; private set; }
        public int CapturedThisSession { get; private set; }

        public CrashReporter(string directory)
        {
            _directory = directory;
            Directory.CreateDirectory(directory);
            _markerPath = Path.Combine(directory, "session.lock");
            PreviousSessionEndedUncleanly = File.Exists(_markerPath);
            try
            {
                File.WriteAllText(_markerPath, DayIndex.Iso(DateTime.UtcNow));
            }
            catch (Exception)
            {
                // Non-fatal: diagnostics must never break the game.
            }

            Application.logMessageReceivedThreaded += OnLog;
            Log.MessageLogged += OnCoreLog;
        }

        public void SetConsent(bool granted)
        {
            _consent = granted;
        }

        public void AddSink(ICrashSink sink)
        {
            if (sink != null) _sinks.Add(sink);
        }

        public void Breadcrumb(string text)
        {
            lock (_lock)
            {
                _breadcrumbs.Enqueue(DateTime.UtcNow.ToString("HH:mm:ss") + " " + text);
                while (_breadcrumbs.Count > MaxBreadcrumbs) _breadcrumbs.Dequeue();
            }
        }

        private void OnCoreLog(LogLevel level, string category, string message)
        {
            if (level >= LogLevel.Info) Breadcrumb("[" + category + "] " + message);
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Assert) return;
            string fingerprint = Fingerprint(condition, stackTrace);
            CrashRecord record;
            string[] crumbs;
            lock (_lock)
            {
                _seen.TryGetValue(fingerprint, out int count);
                _seen[fingerprint] = count + 1;
                if (count > 0 || _reported >= MaxReportsPerSession) return;
                _reported++;
                CapturedThisSession++;
                record = new CrashRecord
                {
                    Fingerprint = fingerprint,
                    Message = Truncate(condition, 400),
                    Stack = Truncate(stackTrace, 2000),
                    Utc = DayIndex.Iso(DateTime.UtcNow),
                    Count = 1
                };
                crumbs = _breadcrumbs.ToArray();
            }

            WriteLocal(record, crumbs);
            if (!_consent) return;
            for (int i = 0; i < _sinks.Count; i++)
            {
                try
                {
                    _sinks[i].Report(record, crumbs);
                }
                catch (Exception)
                {
                    // Never throw from the log callback.
                }
            }
        }

        private void WriteLocal(CrashRecord record, string[] crumbs)
        {
            try
            {
                string path = Path.Combine(_directory, "crashes.log");
                if (File.Exists(path) && new FileInfo(path).Length > 256 * 1024) File.Delete(path);
                var b = new StringBuilder();
                b.Append("=== ").Append(record.Utc).Append(" ").Append(record.Fingerprint).Append('\n');
                b.Append(record.Message).Append('\n').Append(record.Stack).Append('\n');
                b.Append("breadcrumbs:\n");
                for (int i = 0; i < crumbs.Length; i++) b.Append("  ").Append(crumbs[i]).Append('\n');
                File.AppendAllText(path, b.ToString());
            }
            catch (Exception)
            {
                // Ignore: disk full or read-only storage.
            }
        }

        public static string Fingerprint(string condition, string stack)
        {
            // Hash the exception type and the top frames (not the message, which often has variable data).
            string type = condition ?? "";
            int colon = type.IndexOf(':');
            if (colon > 0) type = type.Substring(0, colon);
            string top = stack ?? "";
            int lines = 0;
            int cut = 0;
            for (int i = 0; i < top.Length && lines < 3; i++)
            {
                if (top[i] == '\n')
                {
                    lines++;
                    cut = i;
                }
            }

            if (lines >= 3) top = top.Substring(0, cut);
            ulong hash = DeterministicRandom.HashString(type + "|" + top);
            return hash.ToString("x16");
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= max ? s : s.Substring(0, max) + "…";
        }

        /// <summary>Call on clean shutdown so the next launch does not flag an unclean exit.</summary>
        /// <summary>Re-creates the session marker (call when the app returns to the foreground).</summary>
        public void MarkSessionActive()
        {
            try
            {
                File.WriteAllText(_markerPath, DayIndex.Iso(DateTime.UtcNow));
            }
            catch (Exception)
            {
                // Non-fatal.
            }
        }

        public void MarkCleanExit()
        {
            try
            {
                if (File.Exists(_markerPath)) File.Delete(_markerPath);
            }
            catch (Exception)
            {
                // Ignore.
            }
        }

        public void Dispose()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            Log.MessageLogged -= OnCoreLog;
        }
    }
}
