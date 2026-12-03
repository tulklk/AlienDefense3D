using System;

namespace AlienDefense.Save
{
    /// <summary>One-time display name / avatar defaults derived from ProfileId. Never regenerates a filled name.</summary>
    public static class ProfileIdentityUtility
    {
        public const int MinDisplayNameLength = 3;
        public const int MaxDisplayNameLength = 18;

        public static void EnsureDisplayIdentity(PlayerProfileSaveData data)
        {
            if (data == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(data.ProfileId))
            {
                data.ProfileId = Guid.NewGuid().ToString("N");
            }

            if (string.IsNullOrWhiteSpace(data.DisplayName))
            {
                data.DisplayName = BuildDefaultDisplayName(data.ProfileId);
            }

            if (data.AvatarId < 0)
            {
                data.AvatarId = 0;
            }
        }

        public static string BuildDefaultDisplayName(string profileId)
        {
            string suffix = string.IsNullOrEmpty(profileId)
                ? Guid.NewGuid().ToString("N").Substring(0, 6)
                : profileId.Substring(0, Math.Min(6, profileId.Length));
            return "UFO_Pilot_" + suffix.ToUpperInvariant();
        }

        public static bool TryNormalizeDisplayName(string raw, out string normalized, out string error)
        {
            normalized = null;
            error = null;

            if (raw == null)
            {
                error = "Name cannot be empty.";
                return false;
            }

            string trimmed = raw.Trim();
            if (trimmed.Length == 0)
            {
                error = "Name cannot be empty.";
                return false;
            }

            if (trimmed.Length < MinDisplayNameLength)
            {
                error = "Name must be at least " + MinDisplayNameLength + " characters.";
                return false;
            }

            if (trimmed.Length > MaxDisplayNameLength)
            {
                error = "Name must be at most " + MaxDisplayNameLength + " characters.";
                return false;
            }

            // Letters (Unicode - Vietnamese accents included; Fredoka adds those glyphs dynamically), digits, '_' and single
            // spaces only: no symbols, so no TMP rich text ('<' '>'), e-mail or link can ever be typed as a name.
            trimmed = trimmed.Normalize(System.Text.NormalizationForm.FormC);
            bool lastWasSpace = false;
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                bool ok = char.IsLetterOrDigit(c) || c == '_' || c == ' ';
                if (!ok)
                {
                    error = "Use letters, numbers, _ and spaces only.";
                    return false;
                }

                if (c == ' ' && lastWasSpace)
                {
                    error = "Use only one space between words.";
                    return false;
                }

                lastWasSpace = c == ' ';
            }

            normalized = trimmed;
            return true;
        }
    }
}
