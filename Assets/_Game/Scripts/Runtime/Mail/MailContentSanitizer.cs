using System.Text;
using System.Text.RegularExpressions;

namespace AlienDefense.Mail
{
    /// <summary>Makes mail text safe for TextMeshPro: only an allow-list of formatting tags survives (bold, italic, underline,
    /// colour as #hex, size in %, line-height, br, indented lists). Everything else - &lt;link&gt;, &lt;sprite&gt;, &lt;font&gt;,
    /// &lt;material&gt;, &lt;noparse&gt;, unknown tags - is escaped so it shows as plain text and can never trigger anything.
    /// Length is capped. Used for every mail, including server mail.</summary>
    public static class MailContentSanitizer
    {
        public const int MaxBodyLength = 8000;
        public const int MaxSubjectLength = 80;
        public const int MaxPreviewLength = 140;

        private static readonly Regex Tag = new Regex(@"<(/?)([a-zA-Z\-]+)(=[^<>]{0,24})?>", RegexOptions.Compiled);
        private static readonly Regex HexColour = new Regex(@"^=#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$", RegexOptions.Compiled);
        private static readonly Regex Percent = new Regex(@"^=(?:[5-9][0-9]|1[0-9]{2}|200)%$", RegexOptions.Compiled);

        public static string Body(string text) => Clean(text, MaxBodyLength, true);

        /// <summary>Single-line fields (subject, preview, sender): no tags at all.</summary>
        public static string Plain(string text, int max)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string s = text.Replace('\n', ' ').Replace('\r', ' ').Replace("<", "‹").Replace(">", "›").Trim();
            return s.Length > max ? s.Substring(0, max - 1) + "…" : s;
        }

        public static string Clean(string text, int max, bool allowTags)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            if (text.Length > max)
            {
                text = text.Substring(0, max);
            }

            var sb = new StringBuilder(text.Length + 16);
            int last = 0;
            foreach (Match m in Tag.Matches(text))
            {
                sb.Append(Escape(text.Substring(last, m.Index - last)));
                sb.Append(allowTags && Allowed(m) ? m.Value : Escape(m.Value));
                last = m.Index + m.Length;
            }

            sb.Append(Escape(text.Substring(last)));
            return sb.ToString();
        }

        private static bool Allowed(Match m)
        {
            string name = m.Groups[2].Value.ToLowerInvariant();
            string arg = m.Groups[3].Value;
            bool closing = m.Groups[1].Value == "/";
            switch (name)
            {
                case "b":
                case "i":
                case "u":
                case "s":
                    return arg.Length == 0;
                case "br":
                    return !closing && arg.Length == 0;
                case "color":
                    return closing ? arg.Length == 0 : HexColour.IsMatch(arg);
                case "size":
                case "line-height":
                case "indent":
                    return closing ? arg.Length == 0 : Percent.IsMatch(arg);
                default:
                    return false;
            }
        }

        // Stray angle brackets become look-alike guillemets: TMP never parses them as a tag.
        private static string Escape(string s) => s.Replace("<", "‹").Replace(">", "›");
    }
}
