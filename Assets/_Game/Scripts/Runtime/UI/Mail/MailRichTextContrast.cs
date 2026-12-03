using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace AlienDefense.UI.Mail
{
    /// <summary>Display-only readability pass for mail bodies, applied AFTER MailContentSanitizer: every allowed
    /// &lt;color=#hex&gt; whose WCAG contrast against the panel is below the target is darkened (hue kept) until it reads.
    /// Mail text, sanitising and the server data are untouched; only the string shown on screen changes.</summary>
    public static class MailRichTextContrast
    {
        public const float TargetRatio = 4.5f; // WCAG AA for body text

        private static readonly Regex ColourTag = new Regex(@"<color=#([0-9a-fA-F]{8}|[0-9a-fA-F]{6}|[0-9a-fA-F]{3})>", RegexOptions.Compiled);

        public static string Adjust(string sanitized, Color background, float target = TargetRatio)
        {
            if (string.IsNullOrEmpty(sanitized) || sanitized.IndexOf("<color=#", System.StringComparison.OrdinalIgnoreCase) < 0) return sanitized;
            return ColourTag.Replace(sanitized, m =>
            {
                string hex = m.Groups[1].Value;
                if (hex.Length == 3) hex = new string(new[] { hex[0], hex[0], hex[1], hex[1], hex[2], hex[2] });
                string alpha = hex.Length == 8 ? hex.Substring(6, 2) : string.Empty;
                Color c = Parse(hex);
                Color fixedColour = Readable(c, background, target);
                return "<color=#" + ColorUtility.ToHtmlStringRGB(fixedColour) + alpha + ">";
            });
        }

        /// <summary>The colour itself when it already reads, else the lightest darker shade (same hue) that reaches the target
        /// against the background; falls back to the darkest shade when the background is dark.</summary>
        public static Color Readable(Color c, Color background, float target = TargetRatio)
        {
            if (Contrast(c, background) >= target) return c;
            float bgLum = Luminance(background);
            if (bgLum < 0.18f) return c; // dark panel: light colours already read; never invert the author's choice
            for (float k = 0.95f; k >= 0.05f; k -= 0.05f)
            {
                var d = new Color(c.r * k, c.g * k, c.b * k, c.a);
                if (Contrast(d, background) >= target) return d;
            }

            return new Color(c.r * 0.05f, c.g * 0.05f, c.b * 0.05f, c.a);
        }

        public static float Contrast(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        public static float Luminance(Color c) => 0.2126f * Lin(c.r) + 0.7152f * Lin(c.g) + 0.0722f * Lin(c.b);

        private static float Lin(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);

        private static Color Parse(string hex)
        {
            int r = int.Parse(hex.Substring(0, 2), NumberStyles.HexNumber), g = int.Parse(hex.Substring(2, 2), NumberStyles.HexNumber),
                b = int.Parse(hex.Substring(4, 2), NumberStyles.HexNumber);
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }
    }
}
