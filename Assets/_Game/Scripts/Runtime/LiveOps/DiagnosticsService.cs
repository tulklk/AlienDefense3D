using System;
using System.Text.RegularExpressions;
using UnityEngine;

namespace AlienDefense.LiveOps
{
    /// <summary>Crash / exception monitoring through Unity's built-in crash reporting (UnityEngine.CrashReportHandler - Cloud
    /// Diagnostics, enabled per project in Services settings; no extra package). Exception capture follows the analytics consent,
    /// metadata carries only app version, environment and scene (never a Player ID, name, email or token). Exceptions are also
    /// counted locally and the last few kept in sanitized form for QA (development builds).</summary>
    public sealed class DiagnosticsService : IDisposable
    {
        private static readonly Regex Secrets = new Regex(
            @"([A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+)|(eyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]+(\.[A-Za-z0-9_-]+)?)|(Bearer\s+\S+)|([A-Za-z0-9_-]{24,})",
            RegexOptions.Compiled);

        private readonly string[] _recent = new string[8];
        private int _next;
        private bool _attached;

        public DiagnosticsService(string environment)
        {
            Environment = environment ?? "unknown";
        }

        public string Environment { get; }
        public int ExceptionCount { get; private set; }

        public void Attach(bool captureConsent)
        {
            if (!_attached)
            {
                Application.logMessageReceivedThreaded += HandleLog;
                _attached = true;
            }

            SetCapture(captureConsent);
            SetMetadata("app_version", Application.version);
            SetMetadata("ugs_env", Environment);
        }

        public void SetCapture(bool captureConsent)
        {
            UnityEngine.CrashReportHandler.CrashReportHandler.enableCaptureExceptions = captureConsent;
        }

        public void SetScene(string sceneName) => SetMetadata("scene", sceneName);

        private static void SetMetadata(string key, string value)
        {
            UnityEngine.CrashReportHandler.CrashReportHandler.SetUserMetadata(key, Sanitize(value ?? string.Empty));
        }

        /// <summary>Removes emails, JWT / bearer tokens and long opaque ids (Player IDs) from a message.</summary>
        public static string Sanitize(string message)
        {
            if (string.IsNullOrEmpty(message)) return string.Empty;
            string clean = Secrets.Replace(message, "<redacted>");
            return clean.Length > 400 ? clean.Substring(0, 400) : clean;
        }

        private void HandleLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception) return;
            lock (_recent)
            {
                ExceptionCount++;
                _recent[_next] = Sanitize(condition);
                _next = (_next + 1) % _recent.Length;
            }
        }

        public string[] RecentExceptions()
        {
            lock (_recent)
            {
                var copy = new string[_recent.Length];
                for (int i = 0; i < _recent.Length; i++) copy[i] = _recent[(_next + i) % _recent.Length];
                return Array.FindAll(copy, s => !string.IsNullOrEmpty(s));
            }
        }

        public void Dispose()
        {
            if (_attached) Application.logMessageReceivedThreaded -= HandleLog;
            _attached = false;
        }
    }
}
