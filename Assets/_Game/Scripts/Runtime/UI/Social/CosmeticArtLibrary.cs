using System;
using AlienDefense.Online.Social;
using UnityEngine;

namespace AlienDefense.UI.Social
{
    /// <summary>Sprites of the Social Phase 3 cosmetics: avatar frames by cosmetic id, achievement emblems by group, the title
    /// plate, the gift chest and the energy bolt. Painted and filled by SocialRewardsUiBuilder (menu Social/UI 4 + UI 2);
    /// no external art. Ids that have no sprite fall back to the standard frame / the trophy emblem.</summary>
    [CreateAssetMenu(menuName = "AlienDefense/Social/Cosmetic Art Library")]
    public sealed class CosmeticArtLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string Id;
            public Sprite Sprite;
        }

        [SerializeField] private Entry[] _frames = Array.Empty<Entry>();
        [Tooltip("Galactic Commanders Collection portraits a_001..a_020 (index = legacy integer avatar id).")]
        [SerializeField] private Entry[] _avatars = Array.Empty<Entry>();
        [Tooltip("2 = frames painted on the collection geometry (portrait opening 74% of the frame). Set by AlienDefense/Cosmetics/4.")]
        [SerializeField] private int _frameGeometry = 1;
        [SerializeField] private Entry[] _emblems = Array.Empty<Entry>();
        [SerializeField] private Sprite _titlePlate;
        [SerializeField] private Sprite _giftChest;
        [SerializeField] private Sprite _bolt;
        [SerializeField] private Sprite _lock;
        [SerializeField] private Sprite _pin;
        [SerializeField] private Sprite _fallbackEmblem;

        public Sprite TitlePlate => _titlePlate;
        public Sprite GiftChest => _giftChest;
        public Sprite Bolt => _bolt;
        public Sprite Lock => _lock;
        public Sprite Pin => _pin;

        public bool HasAvatars => _avatars != null && _avatars.Length > 0;
        public int FrameGeometry => _frameGeometry;

        /// <summary>Portrait of an avatar cosmetic id; unknown ids fall back to the default avatar.</summary>
        public Sprite Avatar(string id)
        {
            Sprite s = Find(_avatars, id);
            return s != null ? s : Find(_avatars, CosmeticCatalog.DefaultAvatar);
        }

        /// <summary>Portrait of a legacy integer avatar id (what profiles, friends, rankings, clans and arena cards carry).</summary>
        public Sprite Avatar(int index) => Avatar(CosmeticCatalog.AvatarIdOf(index));

        public Sprite Frame(string id)
        {
            Sprite s = Find(_frames, id);
            return s != null ? s : Find(_frames, CosmeticCatalog.DefaultFrame);
        }

        /// <summary>Emblem of an achievement group (or a single achievement id such as a_first_victory).</summary>
        public Sprite Emblem(string groupOrId)
        {
            Sprite s = Find(_emblems, groupOrId);
            return s != null ? s : _fallbackEmblem;
        }

        private static Sprite Find(Entry[] list, string id)
        {
            if (list == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i].Id == id) return list[i].Sprite;
            }

            return null;
        }

#if UNITY_EDITOR
        public void EditorSetCollection(Entry[] frames, Entry[] avatars, int frameGeometry)
        {
            _frames = frames;
            _avatars = avatars;
            _frameGeometry = frameGeometry;
        }

        public void EditorSet(Entry[] frames, Entry[] emblems, Sprite titlePlate, Sprite giftChest, Sprite bolt, Sprite lockIcon, Sprite pin, Sprite fallbackEmblem)
        {
            _frames = frames;
            _emblems = emblems;
            _titlePlate = titlePlate;
            _giftChest = giftChest;
            _bolt = bolt;
            _lock = lockIcon;
            _pin = pin;
            _fallbackEmblem = fallbackEmblem;
        }
#endif
    }
}
