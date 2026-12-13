using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DominoSmash.Core;
using UnityEngine;

namespace DominoSmash.Meta
{
    public struct AnalyticsParam
    {
        public string Key;
        public string Text;
        public double Number;
        public bool IsNumber;
    }

    public sealed class AnalyticsEvent
    {
        public string Name;
        public double TimeSinceStart;
        public readonly List<AnalyticsParam> Params = new List<AnalyticsParam>(8);

        public AnalyticsEvent(string name)
        {
            Name = name;
        }

        public AnalyticsEvent Add(string key, string value)
        {
            Params.Add(new AnalyticsParam { Key = key, Text = value ?? "" });
            return this;
        }

        public AnalyticsEvent Add(string key, double value)
        {
            Params.Add(new AnalyticsParam { Key = key, Number = value, IsNumber = true });
            return this;
        }

        public string ToJson()
        {
            var b = new StringBuilder(128);
            b.Append("{\"e\":\"").Append(Escape(Name)).Append("\",\"t\":").Append(TimeSinceStart.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            for (int i = 0; i < Params.Count; i++)
            {
                AnalyticsParam p = Params[i];
                b.Append(",\"").Append(Escape(p.Key)).Append("\":");
                if (p.IsNumber) b.Append(p.Number.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
                else b.Append('"').Append(Escape(p.Text)).Append('"');
            }

            return b.Append('}').ToString();
        }

        private static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var b = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 32) b.Append(' ');
                else b.Append(c);
            }

            return b.ToString();
        }
    }

    /// <summary>Destination for events (a Firebase/GameAnalytics adapter would implement this).</summary>
    public interface IAnalyticsSink
    {
        void Send(AnalyticsEvent e);
        void Flush();
        /// <summary>Delete anything stored or queued (consent withdrawn).</summary>
        void Purge();
    }

    /// <summary>
    /// Privacy-first analytics front end: nothing is recorded until the player opts in, events carry no personal
    /// data (no device identifiers, names, emails or location), names and parameters are validated, and
    /// withdrawing consent purges anything still stored locally.
    /// </summary>
    public sealed class AnalyticsService
    {
        public const int MaxParams = 12;
        private readonly List<IAnalyticsSink> _sinks = new List<IAnalyticsSink>();
        private bool _enabled;

        public bool Enabled => _enabled;
        public int SentCount { get; private set; }
        public int RejectedCount { get; private set; }

        public void AddSink(IAnalyticsSink sink)
        {
            if (sink != null) _sinks.Add(sink);
        }

        public void SetConsent(bool granted)
        {
            if (_enabled && !granted)
            {
                for (int i = 0; i < _sinks.Count; i++) _sinks[i].Purge();
            }

            _enabled = granted;
        }

        public static bool IsValidName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 40) return false;
            if (name[0] < 'a' || name[0] > 'z') return false;
            foreach (char c in name)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
                if (!ok) return false;
            }

            return true;
        }

        public void Track(AnalyticsEvent e)
        {
            if (!_enabled || e == null) return;
            if (!IsValidName(e.Name) || e.Params.Count > MaxParams)
            {
                RejectedCount++;
                return;
            }

            for (int i = 0; i < e.Params.Count; i++)
            {
                if (!IsValidName(e.Params[i].Key))
                {
                    RejectedCount++;
                    return;
                }
            }

            e.TimeSinceStart = Time.realtimeSinceStartupAsDouble;
            SentCount++;
            for (int i = 0; i < _sinks.Count; i++)
            {
                try
                {
                    _sinks[i].Send(e);
                }
                catch (Exception ex)
                {
                    Log.Warn("Analytics", "Sink failed: " + ex.Message);
                }
            }
        }

        public void Track(string name)
        {
            Track(new AnalyticsEvent(name));
        }

        public void Flush()
        {
            for (int i = 0; i < _sinks.Count; i++) _sinks[i].Flush();
        }

        // Standard events -------------------------------------------------------------------------------------

        public void LevelStart(string levelId, string mode, int attempt)
        {
            Track(new AnalyticsEvent("level_start").Add("level_id", levelId).Add("mode", mode).Add("attempt", attempt));
        }

        public void LevelEnd(string levelId, string mode, bool win, int stars, float destruction, float seconds, string reason, int attempt)
        {
            Track(new AnalyticsEvent(win ? "level_complete" : "level_fail")
                .Add("level_id", levelId).Add("mode", mode).Add("stars", stars)
                .Add("destruction", Math.Round(destruction, 2)).Add("seconds", Math.Round(seconds, 1))
                .Add("reason", reason).Add("attempt", attempt));
        }

        public void BoosterUsed(string boosterId, string levelId)
        {
            Track(new AnalyticsEvent("booster_used").Add("booster_id", boosterId).Add("level_id", levelId));
        }

        public void Economy(string type, string item, int amount, string source)
        {
            Track(new AnalyticsEvent("economy").Add("type", type).Add("item", item).Add("amount", amount).Add("source", source));
        }

        public void AdShown(string format, string placement, bool completed)
        {
            Track(new AnalyticsEvent("ad_shown").Add("format", format).Add("placement", placement).Add("completed", completed ? 1 : 0));
        }
    }

    /// <summary>Writes events as JSON lines under persistentDataPath (rotated, size-capped). Used for local QA.</summary>
    public sealed class LocalFileAnalyticsSink : IAnalyticsSink
    {
        private const long MaxBytes = 512 * 1024;
        private readonly string _path;
        private readonly StringBuilder _buffer = new StringBuilder(2048);
        private int _pending;

        public LocalFileAnalyticsSink(string directory)
        {
            Directory.CreateDirectory(directory);
            _path = Path.Combine(directory, "analytics.jsonl");
        }

        public string FilePath => _path;

        public void Send(AnalyticsEvent e)
        {
            _buffer.Append(e.ToJson()).Append('\n');
            if (++_pending >= 20) Flush();
        }

        public void Flush()
        {
            if (_pending == 0) return;
            try
            {
                if (File.Exists(_path) && new FileInfo(_path).Length > MaxBytes)
                {
                    string old = _path + ".1";
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(_path, old);
                }

                File.AppendAllText(_path, _buffer.ToString());
            }
            catch (Exception e)
            {
                Log.Warn("Analytics", "Write failed: " + e.Message);
            }

            _buffer.Clear();
            _pending = 0;
        }

        public void Purge()
        {
            _buffer.Clear();
            _pending = 0;
            try
            {
                if (File.Exists(_path)) File.Delete(_path);
                if (File.Exists(_path + ".1")) File.Delete(_path + ".1");
            }
            catch (Exception e)
            {
                Log.Warn("Analytics", "Purge failed: " + e.Message);
            }
        }
    }

    public sealed class DebugAnalyticsSink : IAnalyticsSink
    {
        public readonly List<string> Recent = new List<string>();

        public void Send(AnalyticsEvent e)
        {
            string json = e.ToJson();
            Recent.Add(json);
            if (Recent.Count > 50) Recent.RemoveAt(0);
            Log.Verbose("Analytics", json);
        }

        public void Flush()
        {
        }

        public void Purge()
        {
            Recent.Clear();
        }
    }
}
