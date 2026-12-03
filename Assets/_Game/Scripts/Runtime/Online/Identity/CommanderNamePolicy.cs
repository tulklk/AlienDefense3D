using System;
using System.Text;

namespace AlienDefense.Online.Identity
{
    public enum CommanderNameIssue
    {
        None,
        Empty,
        TooShort,
        TooLong,
        InvalidCharacters,
        NeedsLetter,
        Reserved,
        Inappropriate
    }

    /// <summary>Rules for the public commander name (Unity Authentication "Player Names").
    ///
    /// The service itself only refuses spaces and very long names, and appends a "#1234" tag so two players may pick
    /// the same base name - the tag, not the name, keeps them apart. A name is never an identity key: accounts are the
    /// Unity Player ID. Everything below is a CLIENT check (fast feedback); the same rules run again on every name the
    /// game DISPLAYS (<see cref="SafeDisplayName"/>), so a name set by calling the API directly still cannot impersonate
    /// staff or show a blocked word in the rankings. Server-side moderation would need a Cloud Code rename endpoint +
    /// an Access Control statement on player-names writes (not deployed - see Backend/UGS/ONLINE_2_0.md).</summary>
    public static class CommanderNamePolicy
    {
        public const int MinLength = 3;
        public const int MaxLength = 16;

        // Impersonation of the team / platform. Checked as substrings of the normalized name.
        private static readonly string[] ReservedTerms =
        {
            "admin", "moderator", "official", "support", "staff", "developer", "devteam", "gamemaster",
            "unityteam", "googleplay", "aliendefense", "customerservice", "helpdesk",
        };

        // Kept short on purpose: obvious slurs / sexual / scam terms. Normalized (leetspeak folded) substring match.
        private static readonly string[] BlockedTerms =
        {
            "fuck", "shit", "bitch", "cunt", "dick", "pussy", "nigg", "fag", "nazi", "hitler", "porn", "sex",
            "whore", "slut", "penis", "vagina", "killyourself", "freegems", "freecoins", "giftcard",
            "paypal", "telegram", "whatsapp", "discordgg", "http", "www",
        };

        /// <summary>Validates a name the player typed. <paramref name="normalized"/> is the trimmed name to send.</summary>
        public static CommanderNameIssue Validate(string raw, out string normalized)
        {
            normalized = raw == null ? string.Empty : raw.Trim();
            if (normalized.Length == 0) return CommanderNameIssue.Empty;
            if (normalized.Length < MinLength) return CommanderNameIssue.TooShort;
            if (normalized.Length > MaxLength) return CommanderNameIssue.TooLong;

            bool hasLetter = false;
            for (int i = 0; i < normalized.Length; i++)
            {
                char c = normalized[i];
                bool letter = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
                bool ok = letter || (c >= '0' && c <= '9') || c == '_';
                if (!ok) return CommanderNameIssue.InvalidCharacters; // the service refuses spaces
                hasLetter |= letter;
            }

            if (!hasLetter) return CommanderNameIssue.NeedsLetter;
            string folded = Fold(normalized);
            if (ContainsAny(folded, ReservedTerms)) return CommanderNameIssue.Reserved;
            if (ContainsAny(folded, BlockedTerms)) return CommanderNameIssue.Inappropriate;
            return CommanderNameIssue.None;
        }

        /// <summary>Blocked / reserved term check for names that are not public-policy shaped (private / Google names).</summary>
        public static bool ContainsBlockedOrReserved(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string folded = Fold(name.Replace(" ", string.Empty));
            return ContainsAny(folded, BlockedTerms) || ContainsAny(folded, ReservedTerms);
        }

        public static string Describe(CommanderNameIssue issue)
        {
            switch (issue)
            {
                case CommanderNameIssue.None: return string.Empty;
                case CommanderNameIssue.Empty: return "Enter a commander name.";
                case CommanderNameIssue.TooShort: return "Use at least " + MinLength + " characters.";
                case CommanderNameIssue.TooLong: return "Use at most " + MaxLength + " characters.";
                case CommanderNameIssue.InvalidCharacters: return "Use letters, numbers and _ only (no spaces).";
                case CommanderNameIssue.NeedsLetter: return "Include at least one letter.";
                case CommanderNameIssue.Reserved: return "That name is reserved for the Alien Defense team.";
                default: return "That name is not allowed.";
            }
        }

        /// <summary>"SoftWavingBongo#53239" -> "SoftWavingBongo".</summary>
        public static string BaseName(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return string.Empty;
            int hash = fullName.LastIndexOf('#');
            return hash > 0 ? fullName.Substring(0, hash) : fullName;
        }

        /// <summary>"SoftWavingBongo#53239" -> "53239" (empty when there is no tag).</summary>
        public static string NameTag(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return string.Empty;
            int hash = fullName.LastIndexOf('#');
            return hash > 0 && hash < fullName.Length - 1 ? fullName.Substring(hash + 1) : string.Empty;
        }

        /// <summary>The name to SHOW for any player: their base name when it passes the rules, otherwise the neutral
        /// "Commander-XXXX" alias. Never throws, never returns the raw id.</summary>
        public static string SafeDisplayName(string fullName, string playerId)
        {
            string baseName = BaseName(fullName);
            return IsDisplayable(baseName) ? baseName : AlienDefense.Online.Leaderboards.CommanderAlias.For(playerId);
        }

        /// <summary>"Name#12345" when that name may be shown, otherwise null (nothing to address a profile with).</summary>
        public static string PublicHandle(string fullName) =>
            NameTag(fullName).Length > 0 && IsDisplayable(BaseName(fullName)) ? fullName : null;

        public static bool IsDisplayable(string baseName)
        {
            if (string.IsNullOrEmpty(baseName) || baseName.Length > 50) return false;
            for (int i = 0; i < baseName.Length; i++)
            {
                char c = baseName[i];
                // Every TMP font in the game draws Latin letters, digits and a few separators.
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '.';
                if (!ok) return false;
            }

            string folded = Fold(baseName);
            return !ContainsAny(folded, ReservedTerms) && !ContainsAny(folded, BlockedTerms);
        }

        /// <summary>Lower-case, leetspeak folded, separators removed: "Adm1n_Team" -> "adminteam".</summary>
        private static string Fold(string value)
        {
            var sb = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = char.ToLowerInvariant(value[i]);
                switch (c)
                {
                    case '0': c = 'o'; break;
                    case '1': c = 'i'; break;
                    case '3': c = 'e'; break;
                    case '4': c = 'a'; break;
                    case '5': c = 's'; break;
                    case '7': c = 't'; break;
                    case '@': c = 'a'; break;
                    case '$': c = 's'; break;
                    case '_':
                    case '-':
                    case '.':
                    case ' ':
                        continue;
                }

                sb.Append(c);
            }

            return sb.ToString();
        }

        private static bool ContainsAny(string folded, string[] terms)
        {
            for (int i = 0; i < terms.Length; i++)
            {
                string term = terms[i].Replace(" ", string.Empty);
                if (folded.IndexOf(term, StringComparison.Ordinal) >= 0) return true;
            }

            return false;
        }
    }
}
