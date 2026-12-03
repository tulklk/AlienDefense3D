using System;
using System.Globalization;
using System.Text;

namespace AlienDefense.Online.Identity
{
    /// <summary>Names that come from OUTSIDE the game's own rules (Google account display name) or are only shown to the
    /// player themself (private name). Two outputs:
    /// - NormalizePrivate: what the player's own screens show. Unicode letters (Vietnamese accents kept), digits, single
    ///   spaces, '_' '-' '.' '\''; no control / format characters, no TMP rich text ('&lt;' '&gt;' '{' '}' are refused), no
    ///   e-mail / URL, blocked terms refused, 3..24 visible characters (longer names are cut at a word boundary).
    /// - PublicCandidate: a suggestion that satisfies CommanderNamePolicy (Unity Player Names: ASCII letters/digits/_,
    ///   3..16, no spaces) - "Phan Thanh Tú" -> "PhanThanhTu". Only used after the player agrees to publish it.
    /// Neither ever returns an e-mail address; a Google name is presentation data only, never an identity key.</summary>
    public static class CommanderNameText
    {
        public const int PrivateMinLength = 3;
        public const int PrivateMaxLength = 24;

        public static bool TryNormalizePrivate(string raw, out string normalized, out string error)
        {
            normalized = null;
            error = null;
            if (string.IsNullOrWhiteSpace(raw))
            {
                error = "Enter a commander name.";
                return false;
            }

            string s = raw.Normalize(NormalizationForm.FormC);
            if (s.IndexOf('@') >= 0 || ContainsUrl(s))
            {
                error = "Names cannot contain e-mail addresses or links.";
                return false;
            }

            var sb = new StringBuilder(s.Length);
            bool lastSpace = true;
            foreach (char c in s)
            {
                UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(c);
                if (c == '<' || c == '>' || c == '{' || c == '}' || c == '\\')
                {
                    error = "Names cannot contain < > { } or \\.";
                    return false;
                }

                if (char.IsWhiteSpace(c))
                {
                    if (!lastSpace) sb.Append(' ');
                    lastSpace = true;
                    continue;
                }

                bool ok = char.IsLetterOrDigit(c) || cat == UnicodeCategory.NonSpacingMark || cat == UnicodeCategory.SpacingCombiningMark
                          || c == '_' || c == '-' || c == '.' || c == '\'';
                if (!ok) continue; // emoji, symbols, control and format characters are dropped silently
                sb.Append(c);
                lastSpace = false;
            }

            string cleaned = sb.ToString().Trim();
            if (cleaned.Length > PrivateMaxLength) cleaned = CutAtWord(cleaned, PrivateMaxLength);
            if (CountLetters(cleaned) == 0)
            {
                error = "Include at least one letter.";
                return false;
            }

            if (cleaned.Length < PrivateMinLength)
            {
                error = "Use at least " + PrivateMinLength + " characters.";
                return false;
            }

            if (CommanderNamePolicy.ContainsBlockedOrReserved(PublicCandidateCore(cleaned, int.MaxValue)))
            {
                error = "That name is not allowed.";
                return false;
            }

            normalized = cleaned;
            return true;
        }

        /// <summary>A Unity-Player-Name-safe suggestion for a private / Google name, or null when nothing usable remains.</summary>
        public static string PublicCandidate(string name)
        {
            string candidate = PublicCandidateCore(name, CommanderNamePolicy.MaxLength);
            return candidate != null && CommanderNamePolicy.Validate(candidate, out string ok) == CommanderNameIssue.None ? ok : null;
        }

        private static string PublicCandidateCore(string name, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string decomposed = name.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            bool upperNext = true;
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                {
                    sb.Append(upperNext && c >= 'a' && c <= 'z' ? char.ToUpperInvariant(c) : c);
                    upperNext = false;
                }
                else if (c == '_')
                {
                    sb.Append('_');
                    upperNext = false;
                }
                else
                {
                    upperNext = true; // spaces / punctuation become word boundaries (CamelCase)
                }

                if (sb.Length >= maxLength) break;
            }

            return sb.Length == 0 ? null : sb.ToString();
        }

        private static bool ContainsUrl(string s)
        {
            string lower = s.ToLowerInvariant();
            return lower.Contains("http:") || lower.Contains("https:") || lower.Contains("www.") || lower.Contains(".com") || lower.Contains(".net");
        }

        private static int CountLetters(string s)
        {
            int n = 0;
            foreach (char c in s) if (char.IsLetter(c)) n++;
            return n;
        }

        private static string CutAtWord(string s, int max)
        {
            int cut = s.LastIndexOf(' ', Math.Min(max, s.Length - 1));
            string result = cut >= PrivateMinLength ? s.Substring(0, cut) : s.Substring(0, max);
            return result.Trim();
        }
    }

    /// <summary>Random sci-fi commander names for guests ("NebulaPilot", "VoidSentinel"...): curated, family-friendly
    /// word pools, always within the public-name rules (ASCII, no spaces, 3..16), no personal data, no network. Picked
    /// ONCE per guest account and stored in its save (never re-rolled on restart / scene change).</summary>
    public static class GuestNameGenerator
    {
        private static readonly string[] Prefixes =
        {
            "Cosmic", "Nebula", "Alien", "Galactic", "Nova", "Void", "Lunar", "Orbital", "Plasma", "Star", "Eclipse", "Quantum",
            "Astro", "Solar", "Comet", "Meteor", "Stellar", "Photon", "Zenith", "Ion", "Pulsar", "Aurora",
        };

        private static readonly string[] Suffixes =
        {
            "Hunter", "Pilot", "Striker", "Guardian", "Sentinel", "Protector", "Defender", "Ranger", "Knight", "Commander",
            "Voyager", "Warden", "Scout", "Falcon", "Raider", "Captain", "Rider", "Glider",
        };

        public static int CombinationCount => Prefixes.Length * Suffixes.Length;

        /// <summary>A name different from every entry of <paramref name="avoid"/> (e.g. the Google name being signed out).</summary>
        public static string Generate(Random random, params string[] avoid)
        {
            random ??= new Random();
            for (int attempt = 0; attempt < 64; attempt++)
            {
                string name = Prefixes[random.Next(Prefixes.Length)] + Suffixes[random.Next(Suffixes.Length)];
                if (name.Length > CommanderNamePolicy.MaxLength) continue;
                if (avoid != null && Array.Exists(avoid, a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase))) continue;
                return name;
            }

            return "StarPilot";
        }
    }
}
