using System.Text;

namespace AlienDefense.Online.Leaderboards
{
    /// <summary>Temporary public alias "Commander-XXXX" for online boards: stable per Unity player id, shows only its
    /// last 4 letters/digits (never the full id, never an email or a device id). It is a label, not a profile name -
    /// a moderated nickname service can replace it later.</summary>
    public static class CommanderAlias
    {
        public const string Prefix = "Commander-";

        public static string For(string playerId)
        {
            string tag = Tag(playerId);
            return string.IsNullOrEmpty(tag) ? "Commander" : Prefix + tag;
        }

        public static string Tag(string playerId)
        {
            if (string.IsNullOrEmpty(playerId)) return string.Empty;
            var sb = new StringBuilder(4);
            for (int i = playerId.Length - 1; i >= 0 && sb.Length < 4; i--)
            {
                char c = playerId[i];
                if (char.IsLetterOrDigit(c)) sb.Insert(0, char.ToUpperInvariant(c));
            }

            return sb.ToString();
        }
    }
}
