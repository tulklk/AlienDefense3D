using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.Online.Social
{
    /// <summary>Bounded per-account cache of other players' public profiles. Memory only: nothing about other players is
    /// written to the device, and it is emptied on every account change.</summary>
    public sealed class SocialProfileCache
    {
        public const int Capacity = 200;
        private readonly Dictionary<string, PublicProfile> _byMember = new Dictionary<string, PublicProfile>();
        private readonly Dictionary<string, PublicProfile> _byCode = new Dictionary<string, PublicProfile>();

        public int Count => Math.Max(_byMember.Count, _byCode.Count);

        public PublicProfile Find(string memberIdOrCode)
        {
            if (string.IsNullOrEmpty(memberIdOrCode)) return null;
            return _byMember.TryGetValue(memberIdOrCode, out PublicProfile p) || _byCode.TryGetValue(memberIdOrCode, out p) ? p : null;
        }

        public void Put(PublicProfile profile)
        {
            if (profile == null) return;
            if (!string.IsNullOrEmpty(profile.MemberId)) Store(_byMember, profile.MemberId, profile);
            if (!string.IsNullOrEmpty(profile.FriendCode)) Store(_byCode, profile.FriendCode, profile);
        }

        public void Remove(string memberIdOrCode)
        {
            PublicProfile p = Find(memberIdOrCode);
            if (p == null) return;
            if (!string.IsNullOrEmpty(p.MemberId)) _byMember.Remove(p.MemberId);
            if (!string.IsNullOrEmpty(p.FriendCode)) _byCode.Remove(p.FriendCode);
        }

        public void Clear()
        {
            _byMember.Clear();
            _byCode.Clear();
        }

        private static void Store(Dictionary<string, PublicProfile> map, string key, PublicProfile profile)
        {
            map[key] = profile;
            if (map.Count <= Capacity) return;
            string oldest = null;
            DateTime time = DateTime.MaxValue;
            foreach (KeyValuePair<string, PublicProfile> e in map)
            {
                if (e.Value.FetchedUtc >= time) continue;
                time = e.Value.FetchedUtc;
                oldest = e.Key;
            }

            if (oldest != null) map.Remove(oldest);
        }
    }

    /// <summary>Last own public card per Player ID and environment (public data only), so MY FRIEND CODE can be shown
    /// offline - always flagged stale.</summary>
    public interface ISocialLocalStore
    {
        string Load(string playerId);
        void Save(string playerId, string json);
    }

    public sealed class PlayerPrefsSocialStore : ISocialLocalStore
    {
        private readonly string _prefix;

        public PlayerPrefsSocialStore(string environment) => _prefix = "online.social_me." + (string.IsNullOrEmpty(environment) ? "unknown" : environment) + ".";

        public string Load(string playerId) => string.IsNullOrEmpty(playerId) ? null : PlayerPrefs.GetString(_prefix + playerId, null);

        public void Save(string playerId, string json)
        {
            if (string.IsNullOrEmpty(playerId)) return;
            PlayerPrefs.SetString(_prefix + playerId, json);
            PlayerPrefs.Save();
        }
    }
}
