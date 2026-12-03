using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

namespace AlienDefense.Online.Identity
{
    /// <summary>IPlayerNameBackend over Unity Authentication 3.9.0 (GetPlayerNameAsync / UpdatePlayerNameAsync). Only
    /// an error kind and code leave this class - SDK messages are never forwarded to players or logs.</summary>
    public sealed class UnityPlayerNameBackend : IPlayerNameBackend
    {
        public async Task<string> GetNameAsync()
        {
            EnsureSignedIn();
            try
            {
                return await AuthenticationService.Instance.GetPlayerNameAsync(true);
            }
            catch (RequestFailedException e)
            {
                throw Map(e);
            }
        }

        public async Task<string> UpdateNameAsync(string baseName)
        {
            EnsureSignedIn();
            try
            {
                return await AuthenticationService.Instance.UpdatePlayerNameAsync(baseName);
            }
            catch (RequestFailedException e)
            {
                throw Map(e);
            }
        }

        private static void EnsureSignedIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized || !AuthenticationService.Instance.IsAuthorized)
            {
                throw new PlayerNameException(PlayerNameErrorKind.NotSignedIn, 0);
            }
        }

        private static PlayerNameException Map(RequestFailedException e)
        {
            int code = e.ErrorCode;
            PlayerNameErrorKind kind;
            if (code == CommonErrorCodes.TransportError || code == CommonErrorCodes.Timeout) kind = PlayerNameErrorKind.Network;
            else if (code == CommonErrorCodes.TooManyRequests) kind = PlayerNameErrorKind.RateLimited;
            else if (code == CommonErrorCodes.ServiceUnavailable) kind = PlayerNameErrorKind.ServiceUnavailable;
            else if (code == AuthenticationErrorCodes.InvalidParameters) kind = PlayerNameErrorKind.InvalidName;
            else if (code == AuthenticationErrorCodes.ClientInvalidUserState || code == AuthenticationErrorCodes.ClientNoActiveSession
                     || code == CommonErrorCodes.InvalidToken || code == CommonErrorCodes.TokenExpired) kind = PlayerNameErrorKind.NotSignedIn;
            else kind = PlayerNameErrorKind.Unknown;
            return new PlayerNameException(kind, code, e);
        }
    }

    /// <summary>Device-local cache in PlayerPrefs, keyed by UGS ENVIRONMENT + Unity Player ID (one Player ID has a
    /// different Player Name in development and production - found 2026-11-23). Holds only the public name and rename
    /// times - nothing secret.</summary>
    public sealed class PlayerPrefsNameCache : IPlayerNameCache
    {
        private readonly string NameKey;
        private readonly string RenameKey;

        public PlayerPrefsNameCache(string environment)
        {
            string env = string.IsNullOrEmpty(environment) ? "unknown" : environment;
            NameKey = "online.commander_name." + env + ".";
            RenameKey = "online.commander_renames." + env + ".";
        }

        public string Load(string playerId)
        {
            return string.IsNullOrEmpty(playerId) ? null : PlayerPrefs.GetString(NameKey + playerId, null);
        }

        public void Save(string playerId, string fullName)
        {
            if (string.IsNullOrEmpty(playerId) || string.IsNullOrEmpty(fullName)) return;
            PlayerPrefs.SetString(NameKey + playerId, fullName);
            PlayerPrefs.Save();
        }

        public long[] LoadRenameHistory(string playerId)
        {
            string raw = string.IsNullOrEmpty(playerId) ? null : PlayerPrefs.GetString(RenameKey + playerId, null);
            if (string.IsNullOrEmpty(raw)) return Array.Empty<long>();
            string[] parts = raw.Split(',');
            var ticks = new long[parts.Length];
            int count = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                if (long.TryParse(parts[i], out long t) && t > 0) ticks[count++] = t;
            }

            Array.Resize(ref ticks, count);
            return ticks;
        }

        private const string MirrorKey = "online.commander_mirrored_local_name";

        public string LoadMirroredLocalName() => PlayerPrefs.GetString(MirrorKey, null);

        public void SaveMirroredLocalName(string name)
        {
            PlayerPrefs.SetString(MirrorKey, name ?? string.Empty);
            PlayerPrefs.Save();
        }

        public void SaveRenameHistory(string playerId, long[] utcTicks)
        {
            if (string.IsNullOrEmpty(playerId)) return;
            PlayerPrefs.SetString(RenameKey + playerId, utcTicks == null ? string.Empty : string.Join(",", utcTicks));
            PlayerPrefs.Save();
        }
    }
}
