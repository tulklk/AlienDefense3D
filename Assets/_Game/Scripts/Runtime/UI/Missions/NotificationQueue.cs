using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.UI.Missions
{
    public enum NotificationKind
    {
        MissionCompleted = 0,
        RewardAvailable = 1,
        RewardClaimed = 2,
        AchievementUnlocked = 3,
        NewPersonalBest = 4,
        ChapterMastered = 5,
        RankUp = 6,
        SeasonEnded = 7,

        /// <summary>Friends: requests, new friends, results of friend actions.</summary>
        Social = 8
    }

    /// <summary>One banner waiting to be shown.</summary>
    public readonly struct GalacticNotification
    {
        public readonly NotificationKind Kind;
        public readonly string Key;
        public readonly string Headline;
        public readonly string Text;
        public readonly Sprite Icon;
        public readonly int Priority;

        public GalacticNotification(NotificationKind kind, string key, string headline, string text, Sprite icon, int priority)
        {
            Kind = kind;
            Key = key;
            Headline = headline;
            Text = text;
            Icon = icon;
            Priority = priority;
        }
    }

    /// <summary>Plain queue behind the Galactic banner: higher priority first (stable for equal priority), a key is shown
    /// at most once per session (no duplicate spam), and the queue is capped - when full, a new item only gets in by
    /// pushing out a lower-priority one. Kept free of Unity UI so it can be unit-tested.</summary>
    public sealed class NotificationQueue
    {
        private readonly List<GalacticNotification> _items = new List<GalacticNotification>(8);
        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly int _capacity;

        public NotificationQueue(int capacity = 4)
        {
            _capacity = Mathf.Max(1, capacity);
        }

        public int Count => _items.Count;

        public static int DefaultPriority(NotificationKind kind)
        {
            switch (kind)
            {
                case NotificationKind.SeasonEnded:
                case NotificationKind.RankUp:
                    return 50;
                case NotificationKind.AchievementUnlocked:
                case NotificationKind.ChapterMastered:
                    return 40;
                case NotificationKind.NewPersonalBest:
                    return 30;
                case NotificationKind.Social:
                    return 25;
                case NotificationKind.MissionCompleted:
                    return 20;
                default:
                    return 10;
            }
        }

        /// <summary>False when the key was already queued / shown this session, or the queue is full of more important items.</summary>
        public bool Enqueue(GalacticNotification n)
        {
            if (!string.IsNullOrEmpty(n.Key) && _seen.Contains(n.Key))
            {
                return false;
            }

            if (_items.Count >= _capacity)
            {
                int lowest = 0;
                for (int i = 1; i < _items.Count; i++)
                {
                    if (_items[i].Priority <= _items[lowest].Priority) lowest = i;
                }

                if (_items[lowest].Priority >= n.Priority)
                {
                    return false;
                }

                _items.RemoveAt(lowest);
            }

            if (!string.IsNullOrEmpty(n.Key)) _seen.Add(n.Key);
            int at = _items.Count;
            for (int i = 0; i < _items.Count; i++)
            {
                if (n.Priority > _items[i].Priority) { at = i; break; }
            }

            _items.Insert(at, n);
            return true;
        }

        public bool TryDequeue(out GalacticNotification n)
        {
            if (_items.Count == 0)
            {
                n = default;
                return false;
            }

            n = _items[0];
            _items.RemoveAt(0);
            return true;
        }

        public void Clear() => _items.Clear();
    }
}
