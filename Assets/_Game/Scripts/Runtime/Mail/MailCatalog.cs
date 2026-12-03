using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.Mail
{
    /// <summary>Galactic Mail Center data: bundled mail definitions, the art of every category / banner, and the approval
    /// gates. Data only; MailService applies it.</summary>
    [CreateAssetMenu(menuName = "AlienDefense/Mail/Mail Catalog", fileName = "MailCatalog")]
    public sealed class MailCatalog : ScriptableObject
    {
        [Serializable]
        public struct CategoryArt
        {
            public MailCategory Category;
            public Sprite Icon;
            public Sprite Banner;
            public Color Frame;

            [Tooltip("Owner category artwork (T_MailCat_*). Preferred over Icon when set; Icon stays the fallback.")]
            public Sprite CustomIcon;
        }

        [Serializable]
        public struct BannerArt
        {
            public string BannerId;
            public Sprite Banner;
        }

        /// <summary>Visual-only stand-in while a category has no banner artwork of its own (the mail keeps its real category).</summary>
        [Serializable]
        public struct BannerFallback
        {
            public MailCategory Category;
            public MailCategory UseBannerOf;
        }

        /// <summary>Optional subtype mapping: a mail whose SourceType equals SourceType shows the banner of BannerCategory.</summary>
        [Serializable]
        public struct SourceBanner
        {
            public string SourceType;
            public MailCategory BannerCategory;
        }

        /// <summary>Which rule chose a banner (Artwork Manager / QA diagnostics).</summary>
        public enum BannerSource
        {
            None,
            ExplicitBannerId,
            ExplicitCategoryId,
            SourceType,
            Category,
            Fallback,
            Default,
        }

        [SerializeField]
        private List<MailDefinition> _mails = new List<MailDefinition>();

        [Header("Art")]
        [SerializeField]
        private List<CategoryArt> _categories = new List<CategoryArt>();

        [SerializeField]
        private List<BannerArt> _banners = new List<BannerArt>();

        [SerializeField]
        private Sprite _defaultIcon;

        [SerializeField]
        private Sprite _defaultBanner;

        [SerializeField, Tooltip("Category -> category whose banner is shown while the first has no banner artwork. Visual only. " +
            "Filled from MailArtworkManifest.json by Artwork Manager > Rebind; a category's own banner always wins once it exists.")]
        private List<BannerFallback> _bannerFallbacks = new List<BannerFallback>();

        [SerializeField, Tooltip("Optional: mail SourceType -> banner category (more specific than the category). Empty = category rules only.")]
        private List<SourceBanner> _sourceBanners = new List<SourceBanner>();

        [SerializeField, Tooltip("Optional status / state artwork. Every slot may stay empty: the UI then keeps its built-in fallback " +
            "(text capsule, kit icon, mirrored arrow). Filled by AlienDefense > Art > Galactic Mail Artwork Manager > Rebind.")]
        private MailStatusArt _statusArt = new MailStatusArt();

        [Header("Approval gates (owner decisions)")]
        [SerializeField, Tooltip("Bundled (offline) catalog mail may pay REAL rewards. OFF until the owner approves each reward mail; " +
            "while OFF, such a mail shows its rewards but Claim answers 'not available yet'.")]
        private bool _localRewardsApproved;

        [SerializeField, Tooltip("UGS environments where the client talks to galactic_mail.js. Empty = online mail off " +
            "(the module is not deployed yet).")]
        private List<string> _onlineEnvironments = new List<string>();

        [SerializeField, Min(1), Tooltip("Read & Claim All: mails claimed per batch (server requests are sent one batch at a time).")]
        private int _claimAllBatchSize = 10;

        [SerializeField, Min(1), Tooltip("Per-attachment safety clamps (a corrupted definition can never pay more).")]
        private int _maxCurrencyPerAttachment = 1_000_000;

        public IReadOnlyList<MailDefinition> Mails => _mails;
        public bool LocalRewardsApproved => _localRewardsApproved;
        public int ClaimAllBatchSize => Mathf.Max(1, _claimAllBatchSize);
        public int MaxCurrencyPerAttachment => Mathf.Max(1, _maxCurrencyPerAttachment);
        public Sprite DefaultIcon => _defaultIcon;
        public Sprite DefaultBanner => _defaultBanner;
        public MailStatusArt StatusArt => _statusArt ?? (_statusArt = new MailStatusArt());

        public bool IsOnlineEnabledFor(string environment) =>
            !string.IsNullOrEmpty(environment) && _onlineEnvironments != null && _onlineEnvironments.Contains(environment);

        /// <summary>Category icon: owner artwork (CustomIcon) first, then the built-in icon, then the default icon.</summary>
        public Sprite GetIcon(MailCategory category)
        {
            Sprite fallback = null;
            foreach (CategoryArt art in _categories)
            {
                if (art.Category != category) continue;
                if (art.CustomIcon != null) return art.CustomIcon;
                if (art.Icon != null && fallback == null) fallback = art.Icon;
            }

            return fallback != null ? fallback : _defaultIcon;
        }

        /// <summary>Icon of one mail: LiveOps announcements use the Announcement artwork when it exists, every other mail
        /// (and announcements without that artwork) its category icon.</summary>
        public Sprite GetIcon(MailMessage message)
        {
            if (message == null) return _defaultIcon;
            if (message.Origin == MailOrigin.LiveOpsAnnouncement && StatusArt.Announcement != null) return StatusArt.Announcement;
            return GetIcon(message.Category);
        }

        public Color GetFrameColor(MailCategory category)
        {
            foreach (CategoryArt art in _categories)
            {
                if (art.Category == category && art.Frame.a > 0f)
                {
                    return art.Frame;
                }
            }

            return new Color(0.25f, 0.55f, 1f, 1f);
        }

        public IReadOnlyList<BannerFallback> BannerFallbacks => _bannerFallbacks;

        /// <summary>Banner of one mail. Order: (1) explicit BannerId - a configured banner id, or a category name (the Mail
        /// Admin "Banner" field); (2) SourceType mapping; (3) the mail's category; then each through the category's own
        /// banner -> its visual fallback -> the default (System) banner. Never a path: ids only select serialized sprites.
        /// Read / claim / expiry state never changes the banner.</summary>
        public Sprite GetBanner(MailMessage message) => ResolveBanner(message, out _);

        public Sprite ResolveBanner(MailMessage message, out BannerSource source)
        {
            source = BannerSource.Default;
            if (message == null) return _defaultBanner;

            string id = message.BannerId;
            if (!string.IsNullOrEmpty(id))
            {
                if (_banners != null)
                {
                    foreach (BannerArt b in _banners)
                    {
                        if (b.Banner != null && string.Equals(b.BannerId, id, StringComparison.Ordinal))
                        {
                            source = BannerSource.ExplicitBannerId;
                            return b.Banner;
                        }
                    }
                }

                if (TryParseCategoryId(id, out MailCategory named))
                {
                    Sprite s = GetCategoryBanner(named, out BannerSource via);
                    source = via == BannerSource.Category ? BannerSource.ExplicitCategoryId : via;
                    return s;
                }
            }

            if (!string.IsNullOrEmpty(message.SourceType) && _sourceBanners != null)
            {
                foreach (SourceBanner sb in _sourceBanners)
                {
                    if (!string.Equals(sb.SourceType, message.SourceType, StringComparison.Ordinal)) continue;
                    Sprite s = GetCategoryBanner(sb.BannerCategory, out BannerSource via);
                    source = via == BannerSource.Category ? BannerSource.SourceType : via;
                    return s;
                }
            }

            return GetCategoryBanner(message.Category, out source);
        }

        /// <summary>Banner of a category: its own artwork, else its visual fallback category's artwork (followed at most a few
        /// steps, never in a loop), else the default banner.</summary>
        public Sprite GetCategoryBanner(MailCategory category, out BannerSource source)
        {
            MailCategory current = category;
            for (int hop = 0; hop < 4; hop++)
            {
                Sprite own = OwnBanner(current);
                if (own != null)
                {
                    source = hop == 0 ? BannerSource.Category : BannerSource.Fallback;
                    return own;
                }

                if (!TryGetFallback(current, out MailCategory next) || next == category || next == current) break;
                current = next;
            }

            source = BannerSource.Default;
            return _defaultBanner;
        }

        /// <summary>The category's own banner artwork (null = none bound; the fallback rules apply).</summary>
        public Sprite OwnBanner(MailCategory category)
        {
            foreach (CategoryArt art in _categories)
            {
                if (art.Category == category && art.Banner != null) return art.Banner;
            }

            return null;
        }

        public bool TryGetFallback(MailCategory category, out MailCategory useBannerOf)
        {
            if (_bannerFallbacks != null)
            {
                foreach (BannerFallback f in _bannerFallbacks)
                {
                    if (f.Category != category) continue;
                    useBannerOf = f.UseBannerOf;
                    return true;
                }
            }

            useBannerOf = category;
            return false;
        }

        /// <summary>Exact enum name only ("Compensation"); numbers, unknown names and anything path-like are rejected.</summary>
        public static bool TryParseCategoryId(string id, out MailCategory category)
        {
            category = MailCategory.System;
            if (string.IsNullOrEmpty(id) || id.Length > 40 || !char.IsLetter(id[0])) return false;
            for (int i = 0; i < id.Length; i++)
            {
                if (!char.IsLetterOrDigit(id[i])) return false;
            }

            return Enum.TryParse(id, false, out category) && Enum.IsDefined(typeof(MailCategory), category);
        }
    }
}
