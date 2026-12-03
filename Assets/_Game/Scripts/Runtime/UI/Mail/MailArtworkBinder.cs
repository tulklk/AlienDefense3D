using AlienDefense.Mail;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Mail
{
    /// <summary>Objects the binder adds to an existing Mail screen once (the scene is never rebuilt for artwork).</summary>
    public sealed class MailArtSlots
    {
        public Image StatusGlyph;
        public Image ExpiryGlyph;
        public Image ClaimedStamp;
        public AspectRatioFitter BannerFit;
    }

    /// <summary>Applies the optional Galactic Mail artwork (MailCatalog.StatusArt) to a built Mail screen. Pure view code, called
    /// by MailCenterPresenter and by the Editor preview. Rule: a sprite is only ever REPLACED by a non-null sprite, so a
    /// missing file keeps the built-in fallback (text capsule, kit icon, mirrored arrow) - never a blank or a null reference.</summary>
    public static class MailArtworkBinder
    {
        public const string StatusGlyphName = "Glyph";
        public const string ExpiryGlyphName = "ExpiryGlyph";
        public const string ClaimedStampName = "ClaimedStamp";

        /// <summary>One-time setup of the screen. Returns the slots the presenter updates per state.</summary>
        public static MailArtSlots ApplyView(MailCenterView view, MailStatusArt art)
        {
            var slots = new MailArtSlots();
            if (view == null) return slots;
            art ??= new MailStatusArt();

            // empty inbox illustration (fallback: the hologram mail icon placed by the builder)
            if (view.EmptyState != null) SetSprite(Child<Image>(view.EmptyState.transform, "Icon"), art.EmptyInbox);

            // Read & Claim All glyph (fallback: open envelope)
            if (view.ClaimAllButton != null) SetSprite(Child<Image>(view.ClaimAllButton.transform, "Icon"), art.ClaimAll);

            // previous arrow: a real left arrow is shown unmirrored; without it the right arrow stays mirrored.
            // UI V2 nav buttons carry the arrow in an "Icon" child; older screens use the button image itself.
            Image prev = view.PrevButton != null ? Child<Image>(view.PrevButton.transform, "Icon") : null;
            if (prev == null && view.PrevButton != null) prev = view.PrevButton.targetGraphic as Image;
            if (prev != null && art.ArrowLeft != null)
            {
                prev.sprite = art.ArrowLeft;
                Vector3 s = prev.rectTransform.localScale;
                prev.rectTransform.localScale = new Vector3(Mathf.Abs(s.x), s.y, s.z);
            }

            // 4:1 banner: crop to the frame instead of stretching (any device aspect, any source size)
            if (view.Banner != null)
            {
                slots.BannerFit = view.Banner.GetComponent<AspectRatioFitter>();
                if (slots.BannerFit == null) slots.BannerFit = view.Banner.gameObject.AddComponent<AspectRatioFitter>();
                slots.BannerFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                FitBanner(slots, view.Banner.sprite);
            }

            if (view.StatusBar != null) slots.StatusGlyph = EnsureGlyph(view.StatusBar.transform, StatusGlyphName, 44f, 34f);
            if (view.ExpiryRow != null) slots.ExpiryGlyph = EnsureFree(view.ExpiryRow.transform, ExpiryGlyphName, 56f);
            if (view.RewardsSection != null)
            {
                slots.ClaimedStamp = EnsureFree(view.RewardsSection.transform, ClaimedStampName, 190f);
                RectTransform r = slots.ClaimedStamp.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(1f, 1f);
                r.anchoredPosition = new Vector2(-120f, -90f);
                r.localRotation = Quaternion.Euler(0f, 0f, -12f);
            }

            FitRows(view);
            return slots;
        }

        /// <summary>Footer rows (inbox + detail) stay inside the screen on narrow 20:9 / 21:9 phones (MailRowFit).</summary>
        public static void FitRows(MailCenterView view)
        {
            if (view == null) return;
            FitRow(view.ClaimAllButton != null ? view.ClaimAllButton.transform.parent : null);
            FitRow(view.DeleteButton != null ? view.DeleteButton.transform.parent : null);
        }

        private static void FitRow(Transform row)
        {
            if (row == null) return;
            MailRowFit fit = row.GetComponent<MailRowFit>();
            if (fit == null) fit = row.gameObject.AddComponent<MailRowFit>();
            fit.Fit();
        }

        /// <summary>Banner aspect follows the sprite (2048x512 and 1024x256 are both 4:1).</summary>
        public static void FitBanner(MailArtSlots slots, Sprite banner)
        {
            if (slots?.BannerFit == null) return;
            float ratio = 4f;
            if (banner != null && banner.rect.height > 0f) ratio = banner.rect.width / banner.rect.height;
            slots.BannerFit.aspectRatio = Mathf.Clamp(ratio, 1f, 8f);
        }

        /// <summary>Status bar glyph: offline / pending artwork next to the text; the text is always kept.</summary>
        public static void SetStatusGlyph(MailArtSlots slots, TMP_Text text, Sprite glyph)
        {
            if (slots?.StatusGlyph == null) return;
            bool on = glyph != null;
            slots.StatusGlyph.sprite = glyph;
            slots.StatusGlyph.gameObject.SetActive(on);
            if (text != null)
            {
                RectTransform t = text.rectTransform;
                t.offsetMin = new Vector2(on ? 86f : 30f, t.offsetMin.y);
            }
        }

        /// <summary>Expiry row glyph (clock, or the expired glyph once expired), placed just left of the right-aligned text.</summary>
        public static void SetExpiryGlyph(MailArtSlots slots, TMP_Text text, Sprite glyph)
        {
            if (slots?.ExpiryGlyph == null) return;
            bool on = glyph != null;
            slots.ExpiryGlyph.sprite = glyph;
            slots.ExpiryGlyph.gameObject.SetActive(on);
            if (!on || text == null) return;
            RectTransform t = text.rectTransform;
            float right = t.anchoredPosition.x + t.sizeDelta.x * (1f - t.pivot.x);
            float width = Mathf.Min(text.preferredWidth, t.sizeDelta.x);
            slots.ExpiryGlyph.rectTransform.anchorMin = slots.ExpiryGlyph.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            slots.ExpiryGlyph.rectTransform.anchoredPosition = new Vector2(right - width - 40f, t.anchoredPosition.y);
        }

        public static void SetClaimedStamp(MailArtSlots slots, Sprite stamp, bool claimed)
        {
            if (slots?.ClaimedStamp == null) return;
            bool on = claimed && stamp != null;
            slots.ClaimedStamp.sprite = stamp;
            slots.ClaimedStamp.gameObject.SetActive(on);
            if (on) slots.ClaimedStamp.transform.SetAsLastSibling();
        }

        // ------------------------------------------------------------------ card

        /// <summary>One-time artwork of an inbox card: claimed seal + glyphs inside the Expired / Processing capsules (text kept).</summary>
        public static void ApplyCard(MailCardView card, MailStatusArt art)
        {
            if (card == null || art == null) return;
            // V3.1 cards: each state is a group with an "Icon" (over a text chip) - only the icon changes, the text stays
            if (StateIcon(card.ClaimedCheck, art.ClaimedStamp) | StateIcon(card.ExpiredTag, art.Expired) | StateIcon(card.PendingTag, art.Pending)) return;
            if (card.ClaimedCheck != null) SetSprite(card.ClaimedCheck.GetComponent<Image>(), art.ClaimedStamp);
            AddCapsuleGlyph(card.ExpiredTag, art.Expired);
            AddCapsuleGlyph(card.PendingTag, art.Pending);
        }

        /// <summary>True when the state uses the V3.1 group layout (an "Icon" child); applies the artwork when it exists.</summary>
        private static bool StateIcon(GameObject state, Sprite sprite)
        {
            Image icon = state != null ? Child<Image>(state.transform, "Icon") : null;
            if (icon == null && state != null) icon = Child<Image>(state.transform, "Chip/Icon"); // V3.2 merged badge
            if (icon == null) return false;
            if (sprite != null)
            {
                icon.sprite = sprite;
                icon.color = Color.white; // owner art carries its own colours (the fallback icon may be tinted)
                icon.preserveAspect = true;
            }

            return true;
        }

        private static void AddCapsuleGlyph(GameObject capsule, Sprite glyph)
        {
            if (capsule == null || glyph == null) return;
            var rt = (RectTransform)capsule.transform;
            Image g = Child<Image>(rt, StatusGlyphName);
            if (g == null)
            {
                const float extra = 44f;
                rt.sizeDelta += new Vector2(extra, 0f);
                rt.anchoredPosition -= new Vector2(extra * 0.5f, 0f); // the right edge stays where it was
                g = EnsureGlyph(rt, StatusGlyphName, 40f, 30f);
                TMP_Text label = Child<TMP_Text>(rt, "Text");
                if (label != null) label.rectTransform.offsetMin = new Vector2(8f + extra, label.rectTransform.offsetMin.y);
            }

            g.sprite = glyph;
            g.gameObject.SetActive(true);
        }

        // ------------------------------------------------------------------ helpers

        private static void SetSprite(Image img, Sprite sprite)
        {
            if (img == null || sprite == null) return; // missing artwork: the built fallback stays
            img.sprite = sprite;
            img.preserveAspect = true;
            img.enabled = true;
        }

        private static T Child<T>(Transform parent, string name) where T : Component
        {
            Transform t = parent != null ? parent.Find(name) : null;
            return t != null ? t.GetComponent<T>() : null;
        }

        /// <summary>Glyph anchored on the left edge of a capsule / bar (hidden until a sprite is set).</summary>
        private static Image EnsureGlyph(Transform parent, string name, float size, float x)
        {
            Image g = Child<Image>(parent, name);
            if (g != null) return g;
            g = NewImage(parent, name, size);
            RectTransform r = g.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
            r.anchoredPosition = new Vector2(x, 0f);
            return g;
        }

        /// <summary>Glyph outside any layout (LayoutElement.ignoreLayout), hidden until a sprite is set.</summary>
        private static Image EnsureFree(Transform parent, string name, float size)
        {
            Image g = Child<Image>(parent, name);
            if (g != null) return g;
            g = NewImage(parent, name, size);
            g.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return g;
        }

        private static Image NewImage(Transform parent, string name, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            go.SetActive(false);
            return img;
        }
    }
}
