using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace AlienDefense.Online.Social
{
    /// <summary>The one path from the client social services to the backend: feature gate, authorization, offline refusal,
    /// in-flight de-duplication of reads, bounded retry (reads only) with exponential backoff + jitter, a cooldown
    /// after a rate limit, error mapping, and dropping of every answer that belongs to a previous account.</summary>
    public sealed class SocialGateway
    {
        private const int MaxReadRetries = 2;
        private const float MaxCooldown = 60f;

        private readonly ISocialBackend _backend;
        private readonly SocialSessionCoordinator _sessions;
        private readonly bool _enabled;
        private readonly Func<bool> _hasNetwork;
        private readonly Func<DateTime> _utcNow;
        private readonly Func<int, CancellationToken, Task> _delay;
        private readonly System.Random _random;
        private readonly Action<string> _log;
        private readonly Dictionary<string, Task<SocialResult<string>>> _inFlight = new Dictionary<string, Task<SocialResult<string>>>();
        private readonly Dictionary<string, DateTime> _cooldowns = new Dictionary<string, DateTime>(); // "" = every action
        private int _rateLimitStreak;

        public SocialGateway(ISocialBackend backend, SocialSessionCoordinator sessions, bool enabled, Func<bool> hasNetwork = null,
            Func<DateTime> utcNow = null, Func<int, CancellationToken, Task> delay = null, System.Random random = null, Action<string> log = null)
        {
            _backend = backend;
            _sessions = sessions;
            _enabled = enabled && backend != null;
            _hasNetwork = hasNetwork ?? (() => Application.internetReachability != NetworkReachability.NotReachable);
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _delay = delay ?? ((ms, ct) => Task.Delay(ms, ct));
            _random = random ?? new System.Random();
            _log = log;
            if (_sessions != null) _sessions.SessionChanged += HandleSessionChanged;
        }

        public bool IsEnabled => _enabled;
        public DateTime UtcNow => _utcNow();
        public Task Delay(int milliseconds, CancellationToken ct) => _delay(milliseconds, ct);

        /// <summary>0..1, for jitter.</summary>
        public float NextRandom() => (float)_random.NextDouble();

        /// <summary>Reads: joined with an identical running read and retried. The answer is shared; a cancelled caller
        /// simply stops waiting for it.</summary>
        internal async Task<SocialResult<T>> ReadAsync<T>(string action, object payload, CancellationToken ct = default) where T : class, new()
        {
            string json = JsonUtility.ToJson(payload);
            SocialSession session = _sessions.Current;
            string key = session.Generation + "|" + action + "|" + json;
            if (!_inFlight.TryGetValue(key, out Task<SocialResult<string>> task))
            {
                task = CallAsync(action, json, session, MaxReadRetries);
                if (!task.IsCompleted)
                {
                    _inFlight[key] = task;
                    _ = RemoveWhenDone(key, task);
                }
            }

            return Parse<T>(await task, session, ct);
        }

        /// <summary>Mutations: exactly one attempt, never retried automatically.</summary>
        internal async Task<SocialResult<T>> MutateAsync<T>(string action, object payload) where T : class, new()
        {
            SocialSession session = _sessions.Current;
            return Parse<T>(await CallAsync(action, JsonUtility.ToJson(payload), session, 0), session, default);
        }

        /// <summary>Why a call would be refused without asking the server; None = go.</summary>
        public SocialErrorCode Preflight(string action = null)
        {
            if (!_enabled) return SocialErrorCode.FeatureDisabled;
            if (!_hasNetwork()) return SocialErrorCode.NetworkUnavailable;
            if (!_sessions.HasIdentity) return SocialErrorCode.AuthenticationRequired;
            if (!_sessions.IsAuthorized) return SocialErrorCode.SessionExpired;
            return IsCoolingDown(string.Empty) || (action != null && IsCoolingDown(action)) ? SocialErrorCode.RateLimited : SocialErrorCode.None;
        }

        private async Task<SocialResult<string>> CallAsync(string action, string json, SocialSession session, int retries)
        {
            for (int attempt = 0; ; attempt++)
            {
                SocialErrorCode refused = Preflight(action);
                if (refused != SocialErrorCode.None) return new SocialResult<string>(refused, "client");
                SocialErrorCode error;
                string reason = null;
                try
                {
                    SocialAnswer answer = await _backend.CallAsync(action, json);
                    if (!session.IsCurrent) return new SocialResult<string>(SocialErrorCode.OperationCancelled, "account_changed");
                    if (answer == null) return new SocialResult<string>(SocialErrorCode.ServiceUnavailable, "empty_answer");
                    reason = answer.reason;
                    error = SocialWire.Error(answer.status, reason);
                    if (error == SocialErrorCode.None)
                    {
                        _rateLimitStreak = 0;
                        return new SocialResult<string>(answer.dataJson ?? "{}", reason);
                    }

                    // a per-action limit of the server ("10 requests per hour") is an answer, not a transport problem
                    if (error == SocialErrorCode.RateLimited && reason == "rate_limited") StartCooldown(action, 0f);
                }
                catch (SocialBackendException e)
                {
                    if (!session.IsCurrent) return new SocialResult<string>(SocialErrorCode.OperationCancelled, "account_changed");
                    error = e.Code;
                    reason = "transport";
                    if (error == SocialErrorCode.RateLimited) StartCooldown(string.Empty, e.RetryAfterSeconds);
                }

                bool transient = error == SocialErrorCode.NetworkUnavailable || error == SocialErrorCode.ServiceUnavailable;
                if (!transient || attempt >= retries)
                {
                    if (transient || error == SocialErrorCode.UnknownError) _log?.Invoke("[Social] " + action + " failed: " + error + " (" + reason + ")");
                    return new SocialResult<string>(error, reason);
                }

                try
                {
                    await _delay(BackoffMilliseconds(attempt, 500, 4000, NextRandom()), session.Token);
                }
                catch (OperationCanceledException)
                {
                    return new SocialResult<string>(SocialErrorCode.OperationCancelled, "account_changed");
                }
            }
        }

        /// <summary>Exponential backoff with +-25 % jitter. <paramref name="random"/> is 0..1.</summary>
        public static int BackoffMilliseconds(int attempt, int first, int max, float random)
        {
            double value = Math.Min(max, first * Math.Pow(2, Math.Min(attempt, 20)));
            return (int)(value * (0.75 + 0.5 * random));
        }

        private bool IsCoolingDown(string action) => _cooldowns.TryGetValue(action, out DateTime until) && _utcNow() < until;

        /// <summary>Server limits are per action group (a search limit must not stop an accept); a transport 429 pauses all.</summary>
        private void StartCooldown(string action, float retryAfterSeconds)
        {
            float seconds = retryAfterSeconds > 0f ? Mathf.Min(retryAfterSeconds, MaxCooldown)
                : BackoffMilliseconds(_rateLimitStreak, 5000, (int)(MaxCooldown * 1000f), NextRandom()) / 1000f;
            _rateLimitStreak++;
            _cooldowns[action] = _utcNow().AddSeconds(seconds);
            _log?.Invoke("[Social] rate limited - pausing for " + seconds.ToString("F0") + " s");
        }

        private static SocialResult<T> Parse<T>(SocialResult<string> raw, SocialSession session, CancellationToken ct) where T : class, new()
        {
            if (!session.IsCurrent || ct.IsCancellationRequested) return new SocialResult<T>(SocialErrorCode.OperationCancelled, "superseded");
            if (!raw.Succeeded) return new SocialResult<T>(raw.Error, raw.Reason);
            try
            {
                return new SocialResult<T>(JsonUtility.FromJson<T>(raw.Value) ?? new T(), raw.Reason);
            }
            catch (ArgumentException)
            {
                return new SocialResult<T>(SocialErrorCode.ServiceUnavailable, "bad_answer");
            }
        }

        private async Task RemoveWhenDone(string key, Task task)
        {
            await task; // CallAsync never faults
            _inFlight.Remove(key);
        }

        private void HandleSessionChanged(SocialSession session)
        {
            _inFlight.Clear();
            _cooldowns.Clear(); // limits are per player on the server
            _rateLimitStreak = 0;
        }
    }
}
