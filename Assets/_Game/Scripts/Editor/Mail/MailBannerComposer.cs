using System.Collections.Generic;
using AlienDefense.Mail;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Mail
{
    /// <summary>Category-specific PLACEHOLDER banners composed from the game's own approved 3D-cartoon sprites (MainMenu tab /
    /// rail icons, Shop campaign packs, towers, saucers) over the procedural sky + hills. Still placeholders: the owner's final
    /// 2048x512 illustrations replace them in place (content-hash marker in MailArtBuilder). No text, digits or logos: only
    /// sprites without baked text are listed. Focal subjects stay left-of-centre; the top-right corner (date) stays calm.</summary>
    public static class MailBannerComposer
    {
        private const string Tab = "Assets/_Game/Art/Sprite/MainMenu/Tab/";
        private const string Rail = "Assets/_Game/Art/Sprite/MainMenu/Event/";
        private const string Reward = "Assets/_Game/Art/Sprite/MainMenu/Reward/";
        private const string Pack = "Assets/_Game/Art/Shop/CampaignPackage/";
        private const string Gift = "Assets/_Game/Art/Shop/SpecialOffer/2.png";
        private const string Towers = "Assets/_Game/Art/Sprite/MainMenu/Defense/Towers/";
        private const string Saucers = "Assets/_Game/Art/UFO/Saucers/Illustrations/";
        private const string Galactic = "Assets/_Game/Art/UI/Galactic/";
        private const string Glow = "Assets/_Game/Art/UI/Kit/Kit_Glow.png";

        /// <summary>One sprite on the banner: centre x and bottom y as fractions of the banner, height as a fraction of it.</summary>
        public readonly struct Layer
        {
            public readonly string Path;
            public readonly float X, Bottom, Height;
            public readonly bool Glow;

            public Layer(string path, float x, float bottom, float height, bool glow = false)
            {
                Path = path;
                X = x;
                Bottom = bottom;
                Height = height;
                Glow = glow;
            }
        }

        public static IReadOnlyList<Layer> Recipe(MailCategory c)
        {
            switch (c)
            {
                case MailCategory.Welcome:
                    return new[] { L(Towers + "Thumb_Tower_ArcTesla.png", 0.11f, 0.04f, 0.62f), L(Pack + "13_pack_tech_gems.png", 0.31f, 0.0f, 0.98f, true), L(Saucers + "Ufo_Saucer_002_NovaDefender.png", 0.56f, 0.38f, 0.42f) };
                case MailCategory.DeveloperUpdate:
                    return new[] { L(Pack + "22_item_wrench.png", 0.11f, 0.08f, 0.42f), L(Pack + "16_pack_upgrade_tools.png", 0.31f, 0.0f, 0.98f, true), L(Pack + "34_bundle_gears.png", 0.55f, 0.06f, 0.5f) };
                case MailCategory.PatchNotes:
                    return new[] { L(Pack + "28_item_satellite_dish.png", 0.11f, 0.06f, 0.5f), L(Pack + "17_pack_blueprint_radar.png", 0.31f, 0.0f, 0.98f, true), L(Pack + "35_bundle_blueprints.png", 0.55f, 0.06f, 0.44f) };
                case MailCategory.Maintenance:
                    return new[] { L(Pack + "22_item_wrench.png", 0.11f, 0.08f, 0.44f), L(Tab + "storage.png", 0.31f, 0.03f, 0.88f, true), L(Pack + "28_item_satellite_dish.png", 0.55f, 0.05f, 0.56f) };
                case MailCategory.EventRewards:
                    return new[] { L(Rail + "rocket.png", 0.11f, 0.05f, 0.5f), L(Tab + "play.png", 0.31f, 0.0f, 1.0f, true), L(Reward + "openchest.png", 0.56f, 0.04f, 0.56f) };
                case MailCategory.DailyLogin:
                    return new[] { L(Gift, 0.11f, 0.06f, 0.48f), L(Rail + "daily.png", 0.31f, 0.06f, 0.8f, true), L(Reward + "chest.png", 0.55f, 0.04f, 0.5f) };
                case MailCategory.Compensation:
                    return new[] { L(Pack + "26_item_energy_platform.png", 0.11f, 0.06f, 0.4f), L(Pack + "14_pack_coins_gems.png", 0.31f, 0.0f, 0.98f, true), L(Gift, 0.56f, 0.05f, 0.56f) };
                case MailCategory.SystemGift:
                    return new[] { L(Pack + "29_bundle_gems.png", 0.11f, 0.06f, 0.4f), L(Gift, 0.31f, 0.06f, 0.84f, true), L(Rail + "uudai.png", 0.56f, 0.05f, 0.56f) };
                case MailCategory.CampaignRewards:
                    return new[] { L(Towers + "Thumb_Tower_QuantumMissile.png", 0.11f, 0.03f, 0.62f), L(Tab + "tower.png", 0.31f, 0.03f, 0.9f, true), L(Saucers + "Ufo_Saucer_001_GalacticScout.png", 0.56f, 0.36f, 0.42f) };
                case MailCategory.RankingRewards:
                    return new[] { L(Galactic + "Gal_Medal_Gold.png", 0.11f, 0.08f, 0.46f), L(Galactic + "Gal_Trophy.png", 0.31f, 0.06f, 0.84f, true), L("Assets/_Game/Art/Shop/NavigationBar/Icon/1.png", 0.56f, 0.04f, 0.6f) };
                case MailCategory.SeasonRewards:
                    return new[] { L(Galactic + "Gal_Medal_Gold.png", 0.11f, 0.08f, 0.44f), L("Assets/_Game/Art/Shop/NavigationBar/Icon/4.png", 0.31f, 0.02f, 0.92f, true), L(Reward + "openchest.png", 0.56f, 0.04f, 0.54f) };
                case MailCategory.ClanRewards:
                    return new[] { L("Assets/_Game/Art/Shop/NavigationBar/Icon/5.png", 0.11f, 0.05f, 0.52f), L(Pack + "15_pack_key_crate.png", 0.31f, 0.0f, 0.98f, true), L(Towers + "Thumb_UFOBase.png", 0.56f, 0.04f, 0.56f) };
                case MailCategory.SocialGift:
                    return new[] { L(Galactic + "Soc_GiftChest.png", 0.11f, 0.06f, 0.46f), L("Assets/_Game/Art/Shop/NavigationBar/Icon/6.png", 0.31f, 0.02f, 0.9f, true), L(Gift, 0.56f, 0.05f, 0.54f) };
                case MailCategory.Receipt:
                    return new[] { L(Pack + "29_bundle_gems.png", 0.11f, 0.06f, 0.42f), L(Rail + "uudai.png", 0.31f, 0.04f, 0.84f, true), L(Pack + "30_bundle_coins.png", 0.55f, 0.06f, 0.44f) };
                default: // System
                    return new[] { L(Pack + "28_item_satellite_dish.png", 0.11f, 0.06f, 0.54f), L(Tab + "base.png", 0.31f, 0.02f, 0.86f, true), L(Saucers + "Ufo_Saucer_003_QuantumEngineer.png", 0.56f, 0.4f, 0.46f) };
            }
        }

        private static Layer L(string path, float x, float bottom, float height, bool glow = false) => new Layer(path, x, bottom, height, glow);

        /// <summary>Draws the recipe over the background on the GPU (works with non-readable source textures) and returns an
        /// opaque texture of the background's size. Missing sprites are skipped (reported through missing).</summary>
        public static Texture2D Compose(Texture2D background, IReadOnlyList<Layer> layers, Color glowColor, List<string> missing = null)
        {
            int w = background.width, h = background.height;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(background, rt);
            RenderTexture.active = rt;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, w, h, 0);
            var glow = AssetDatabase.LoadAssetAtPath<Texture2D>(Glow);
            foreach (Layer l in layers)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(l.Path);
                if (tex == null)
                {
                    missing?.Add(l.Path);
                    continue;
                }

                float rh = h * l.Height, rw = rh * tex.width / tex.height;
                var r = new Rect(w * l.X - rw * 0.5f, h * (1f - l.Bottom) - rh, rw, rh);
                if (l.Glow && glow != null)
                {
                    var g = new Rect(r.center.x - rh * 0.9f, r.center.y - rh * 0.9f, rh * 1.8f, rh * 1.8f);
                    Graphics.DrawTexture(g, glow, new Rect(0, 0, 1, 1), 0, 0, 0, 0, new Color(glowColor.r * 0.5f, glowColor.g * 0.5f, glowColor.b * 0.5f, 0.22f));
                }

                // grounded subjects get an elliptical contact shadow on the hills, so they stand in the scene instead of floating
                if (l.Bottom < 0.12f && glow != null)
                {
                    float sw = rw * 0.9f, sh = rh * 0.16f;
                    var shadowRect = new Rect(r.center.x - sw * 0.5f, r.yMax - sh * 0.55f, sw, sh);
                    Graphics.DrawTexture(shadowRect, glow, new Rect(0, 0, 1, 1), 0, 0, 0, 0, new Color(0f, 0f, 0.02f, 0.34f));
                }

                // soft contact shadow, then the sprite
                Graphics.DrawTexture(new Rect(r.x + rh * 0.03f, r.y + rh * 0.035f, rw, rh), tex, new Rect(0, 0, 1, 1), 0, 0, 0, 0, new Color(0f, 0f, 0.05f, 0.16f));
                Graphics.DrawTexture(r, tex);
            }

            GL.PopMatrix();
            var outTex = new Texture2D(w, h, TextureFormat.RGB24, false);
            outTex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            outTex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return outTex;
        }
    }
}
