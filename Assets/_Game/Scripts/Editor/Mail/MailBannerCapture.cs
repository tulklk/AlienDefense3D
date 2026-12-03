using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AlienDefense.Mail;
using AlienDefense.Meta;
using AlienDefense.Save;
using AlienDefense.UI.Mail;
using DG.Tweening;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.Mail
{
    /// <summary>Final banner integration QA: renders the REAL Mail Detail (built MainMenu UI + real MailCenterPresenter + the
    /// real MailCatalog) once per mail category with QA FIXTURE mails, at 1080x2400, and the official ones at the other three
    /// test resolutions. Temporary profile under Application.temporaryCachePath (deleted), fixed clock, no Play mode, nothing
    /// claimed / granted / sent / saved, MainMenu never saved. Each image is labelled as an Editor render.</summary>
    public static class MailBannerCapture
    {
        public const string OutDir = "Docs/Mail/Review/FinalBannerIntegration";
        private static readonly DateTime Now = new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc);

        public sealed class Shot
        {
            public string Name, File, Category, Expected, Shown, Rule;
            public Vector2Int Resolution;
            public Vector2 BannerPixels;
            public Rect BannerRectPx; // in the saved image (origin bottom-left)
            public float MaskAspect;
            public readonly List<string> Issues = new List<string>();
            public readonly List<string> Notes = new List<string>();
        }

        /// <summary>(file prefix, category, subject, preview, attachment amount or 0). Subjects mirror real / QA mails; the
        /// banner is chosen by the category only (no subject keyword is ever used).</summary>
        public static readonly (string name, MailCategory category, string subject, string preview, int gems)[] Cases =
        {
            ("01_Welcome", MailCategory.Welcome, "Welcome, Commander!", "Your base is online.", 0),
            ("02_DeveloperUpdate", MailCategory.DeveloperUpdate, "Developer Update", "Discover the latest improvements.", 0),
            ("03_Maintenance", MailCategory.Maintenance, "Scheduled Maintenance", "Important server announcement.", 0),
            ("04_EventRewards", MailCategory.EventRewards, "Zombie Invasion Completed", "Your event rewards are ready.", 25),
            ("05_DailyLogin", MailCategory.DailyLogin, "Daily Login Rewards", "Here are your unclaimed rewards.", 10),
            ("06_Compensation", MailCategory.Compensation, "Sorry for the Trouble", "A gift from the support team.", 50),
            ("07_CampaignRewards", MailCategory.CampaignRewards, "Campaign Rewards", "Stage cleared: rewards inside.", 15),
            ("08_RankingRewards", MailCategory.RankingRewards, "Weekly Ranking Rewards", "Your ranking chest is ready.", 30),
            ("09_SeasonRewards", MailCategory.SeasonRewards, "Galactic Season Results", "Your season rewards await.", 40),
            ("10_System", MailCategory.System, "System Announcement", "A message from Galactic Command.", 0),
            ("11_Fallback_PatchNotes", MailCategory.PatchNotes, "Patch Notes", "What changed in this version.", 0),
            ("12_Fallback_SystemGift", MailCategory.SystemGift, "A Gift from Galactic Command", "A small gift for you.", 20),
            ("13_Fallback_ClanRewards", MailCategory.ClanRewards, "Clan War Rewards", "Your clan chest is ready.", 15),
            ("14_Fallback_SocialGift", MailCategory.SocialGift, "Gift from a Friend", "A friend sent you a gift.", 5),
            ("15_Fallback_Receipt", MailCategory.Receipt, "Purchase Receipt", "Receipt for your purchase.", 0),
        };

        [MenuItem("AlienDefense/Art/Galactic Mail Banner Preview (Mail Detail, QA fixtures)", false, 63)]
        private static void Menu()
        {
            List<Shot> shots = Run();
            Debug.Log($"[MailBannerCapture] {shots.Count} shots, {shots.Sum(s => s.Issues.Count)} issue(s) -> {OutDir}");
            foreach (Shot s in shots.Where(s => s.Issues.Count > 0)) Debug.LogWarning($"[MailBannerCapture] {Path.GetFileName(s.File)}: {string.Join(" | ", s.Issues)}");
        }

        private static MailMessage Fixture(int index)
        {
            var c = Cases[index];
            var m = new MailMessage
            {
                MailId = "qa_banner_" + c.category, Origin = MailOrigin.Catalog, Category = c.category, SenderDisplayName = "Galactic Command",
                Subject = c.subject, PreviewText = c.preview,
                Body = "QA fixture: banner check for category " + c.category + ". The banner is chosen from the mail category, never from this text.",
                CreatedAtUtcTicks = Now.AddHours(-(index + 1) * 3).Ticks, DeliverAtUtcTicks = Now.AddHours(-(index + 1) * 3).Ticks,
            };
            if (c.gems > 0) m.Attachments.Add(new MailAttachment(MailAttachmentType.Gems, c.gems));
            return m;
        }

        public static List<Shot> Run() => Run(OutDir, true);

        public static List<Shot> Run(string outDir, bool responsive, bool closeups = false)
        {
            var shots = new List<Shot>();
            if (EditorApplication.isPlayingOrWillChangePlaymode) return shots;
            Directory.CreateDirectory(outDir);
            if (responsive) Directory.CreateDirectory(outDir + "/responsive");

            Scene opened = default;
            GameObject canvasRoot = MailUiCapture.FindMainCanvas();
            if (canvasRoot == null)
            {
                opened = EditorSceneManager.OpenScene(MailArtwork.ScenePath, OpenSceneMode.Additive);
                canvasRoot = MailUiCapture.FindMainCanvas();
            }

            string tempDir = Path.Combine(Application.temporaryCachePath, "MailBannerCapture_" + Guid.NewGuid().ToString("N"));
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                MailCenterView source = canvasRoot != null ? canvasRoot.GetComponentInChildren<MailCenterView>(true) : null;
                var catalog = AssetDatabase.LoadAssetAtPath<MailCatalog>(MailArtwork.CatalogPath);
                var items = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
                if (source == null || catalog == null) throw new InvalidOperationException("MailCenterView / MailCatalog not found");

                int run = 0;
                for (int i = 0; i < Cases.Length; i++)
                {
                    bool official = MailArtBuilder.OfficialBanner(Cases[i].category) != null;
                    var resolutions = new List<Vector2Int> { MailUiCapture.Resolutions[0] };
                    if (responsive && official) resolutions.AddRange(MailUiCapture.Resolutions.Skip(1));
                    foreach (Vector2Int res in resolutions)
                    {
                        bool main = res == MailUiCapture.Resolutions[0];
                        string file = main ? $"{outDir}/{Cases[i].name}.png" : $"{outDir}/responsive/{Cases[i].name}_{res.x}x{res.y}.png";
                        shots.Add(RenderOne(source.gameObject, preview, res, file, i, catalog, items, tempDir + "/" + run++));
                    }
                }
            }
            finally
            {
                DOTween.KillAll();
                EditorSceneManager.ClosePreviewScene(preview);
                if (opened.IsValid()) EditorSceneManager.CloseScene(opened, true); // opened read-only by us: never saved
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }

            ContactSheet(outDir, shots.Where(s => s.Resolution == MailUiCapture.Resolutions[0]).ToList());
            if (closeups)
            {
                foreach (Shot s in shots) SaveCloseup(s);
            }

            WriteIndex(outDir, shots);
            return shots;
        }

        private static Shot RenderOne(GameObject source, Scene preview, Vector2Int res, string file, int index, MailCatalog catalog, MetaItemCatalog items, string profileDir)
        {
            var c = Cases[index];
            var save = new SaveService(new SaveFileRepository(profileDir));
            var profile = new PlayerProfileService(save, save.LoadOrCreateDefault(null, "L1"));
            var src = new MailUiCapture.ListSource();
            for (int k = 0; k < Cases.Length; k++) src.Mails.Add(Fixture(k)); // all 15 in the inbox: Previous / Next stay real
            var mail = new MailService(profile, catalog, items, () => Now, new IMailSource[] { src }, new MockMailRewardSink(), new MockMailRewardSink());

            Sprite expected = catalog.ResolveBanner(Fixture(index), out MailCatalog.BannerSource rule);
            var shot = new Shot
            {
                Name = c.name, File = file, Resolution = res, Category = c.category.ToString(), Rule = rule.ToString(),
                Expected = expected != null ? expected.name : "(none)",
            };
            var uiShot = new MailUiCapture.Shot { Name = c.name, Resolution = res, File = file };
            string label = $"EDITOR RENDER of the real Mail UI + MailCatalog - QA FIXTURE mail - {res.x}x{res.y} - {c.category}";
            MailUiCapture.Render(source, preview, res, uiShot, copy =>
            {
                var view = copy.GetComponent<MailCenterView>();
                var presenter = copy.AddComponent<MailCenterPresenter>();
                var so = new SerializedObject(presenter);
                so.FindProperty("_view").objectReferenceValue = view;
                so.ApplyModifiedPropertiesWithoutUndo();
                presenter.Initialize(mail, items);
                presenter.Open();
                MailUiCapture.Call(presenter, "OpenDetail", "qa_banner_" + c.category);
                DOTween.CompleteAll(true);
                DOTween.KillAll();
                return view;
            }, label, false, (view, root, s) => MeasureBanner(view, root, shot, expected, res));
            shot.Issues.AddRange(uiShot.Issues);
            return shot;
        }

        /// <summary>Real checks on the laid-out Mail Detail: the sprite shown is the resolved one, the masked area is 4:1 and
        /// the image is not cropped / stretched, neutral colour and default material, the date capsule sits inside the frame
        /// and shows the mail's date, nothing else draws over the banner.</summary>
        private static void MeasureBanner(MailCenterView v, RectTransform root, Shot shot, Sprite expected, Vector2Int res)
        {
            Image banner = v.Banner;
            if (banner == null || !banner.gameObject.activeInHierarchy)
            {
                shot.Issues.Add("banner image not visible");
                return;
            }

            shot.Shown = banner.sprite != null ? banner.sprite.name : "(none)";
            string path = banner.sprite != null ? AssetDatabase.GetAssetPath(banner.sprite) : null;
            if (banner.sprite != expected) shot.Issues.Add($"banner shows {shot.Shown}, expected {shot.Expected}");
            if (path != null && !path.StartsWith(MailArtBuilder.BannerDir + "/", StringComparison.Ordinal)) shot.Issues.Add("banner is not official artwork: " + path);
            if (banner.color != Color.white) shot.Issues.Add("banner tinted " + banner.color);
            if (banner.material != banner.defaultMaterial) shot.Issues.Add("banner uses a custom material " + banner.material.name);

            var mask = (RectTransform)banner.transform.parent;
            Rect m = MailUiCapture.RectIn(root, mask), b = MailUiCapture.RectIn(root, banner.rectTransform);
            shot.MaskAspect = m.width / Mathf.Max(1f, m.height);
            float px = res.y / 2280f; // canvas units -> screen pixels (match height)
            shot.BannerPixels = new Vector2(m.width * px, m.height * px);
            shot.BannerRectPx = new Rect((m.xMin - root.rect.xMin) * px, (m.yMin - root.rect.yMin) * px, m.width * px, m.height * px);
            if (Mathf.Abs(shot.MaskAspect - 4f) > 0.04f) shot.Issues.Add($"banner area {m.width:0}x{m.height:0} units is {shot.MaskAspect:0.###}:1, not 4:1");
            float cropX = Mathf.Max(0f, b.width - m.width), cropY = Mathf.Max(0f, b.height - m.height);
            if (cropX > 1.5f || cropY > 1.5f) shot.Issues.Add($"banner cropped by {cropX:0} x {cropY:0} units");
            float imgAspect = b.width / Mathf.Max(1f, b.height), spriteAspect = banner.sprite != null ? banner.sprite.rect.width / banner.sprite.rect.height : 4f;
            if (Mathf.Abs(imgAspect / spriteAspect - 1f) > 0.01f) shot.Issues.Add($"banner stretched: drawn {imgAspect:0.###}:1, sprite {spriteAspect:0.###}:1");
            if (banner.sprite != null) shot.Notes.Add($"texture {banner.sprite.texture.width}x{banner.sprite.texture.height} -> {shot.BannerPixels.x:0}x{shot.BannerPixels.y:0} px on screen");

            // date capsule: inside the frame, real date, one line, not clipped
            TMP_Text date = v.BannerDate;
            if (date != null && date.gameObject.activeInHierarchy)
            {
                Rect frame = MailUiCapture.RectIn(root, (RectTransform)mask.parent), cap = MailUiCapture.RectIn(root, (RectTransform)date.transform.parent);
                if (cap.xMin < frame.xMin || cap.xMax > frame.xMax + 0.5f || cap.yMin < frame.yMin || cap.yMax > frame.yMax + 0.5f) shot.Issues.Add("date capsule outside the banner frame");
                date.ForceMeshUpdate();
                if (date.isTextOverflowing || date.textInfo.lineCount != 1) shot.Issues.Add("date text clipped or wrapped: " + date.text);
                shot.Notes.Add($"date \"{date.text}\" covers {cap.width / m.width * 100f:0}% x {Mathf.Min(cap.yMax, m.yMax) - Mathf.Max(cap.yMin, m.yMin):0} units of the art (top-right)");
            }

            // nothing but the date capsule may draw over the art
            foreach (Graphic g in root.GetComponentsInChildren<Graphic>(false))
            {
                if (g == banner || !g.enabled || g.color.a < 0.02f) continue;
                Transform t = g.transform;
                if (t == mask || t == mask.parent || (date != null && (t == date.transform || t == date.transform.parent))) continue;
                if (t.IsChildOf(v.DetailPanel.transform) == false || g.name == "CaptureLabel") continue;
                if (!g.canvasRenderer.cull && t.GetSiblingIndex() >= 0 && IsDrawnAfter(t, banner.transform) && MailUiCapture.RectIn(root, g.rectTransform).Overlaps(m) &&
                    !t.IsChildOf(v.DetailScroll.verticalScrollbar != null ? v.DetailScroll.verticalScrollbar.transform : root))
                {
                    Rect o = MailUiCapture.RectIn(root, g.rectTransform);
                    Rect inter = Rect.MinMaxRect(Mathf.Max(o.xMin, m.xMin), Mathf.Max(o.yMin, m.yMin), Mathf.Min(o.xMax, m.xMax), Mathf.Min(o.yMax, m.yMax));
                    if (inter.width > 2f && inter.height > 2f && !IsClippedByViewport(v, root, inter)) shot.Issues.Add($"{g.name} draws over the banner ({inter.width:0}x{inter.height:0} units)");
                }
            }
        }

        private static bool IsClippedByViewport(MailCenterView v, RectTransform root, Rect r)
        {
            if (v.DetailScroll == null || v.DetailScroll.viewport == null) return false;
            Rect vp = MailUiCapture.RectIn(root, v.DetailScroll.viewport);
            return !vp.Overlaps(r);
        }

        /// <summary>True when a is rendered after b in the same canvas (hierarchy order).</summary>
        private static bool IsDrawnAfter(Transform a, Transform b)
        {
            var pa = new List<int>();
            var pb = new List<int>();
            for (Transform t = a; t != null; t = t.parent) pa.Insert(0, t.GetSiblingIndex());
            for (Transform t = b; t != null; t = t.parent) pb.Insert(0, t.GetSiblingIndex());
            for (int i = 0; i < Mathf.Min(pa.Count, pb.Count); i++)
            {
                if (pa[i] != pb[i]) return pa[i] > pb[i];
            }

            return pa.Count > pb.Count; // a is a child of b
        }

        // ------------------------------------------------------------------ outputs

        /// <summary>Banner area cut out of the saved render, pixel for pixel (quality comparison of import sizes).</summary>
        private static void SaveCloseup(Shot s)
        {
            if (!File.Exists(s.File) || s.BannerRectPx.width < 4f) return;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            tex.LoadImage(File.ReadAllBytes(s.File));
            int x = Mathf.Clamp(Mathf.RoundToInt(s.BannerRectPx.x), 0, tex.width - 1), y = Mathf.Clamp(Mathf.RoundToInt(s.BannerRectPx.y), 0, tex.height - 1);
            int w = Mathf.Min(Mathf.RoundToInt(s.BannerRectPx.width), tex.width - x), h = Mathf.Min(Mathf.RoundToInt(s.BannerRectPx.height), tex.height - y);
            var crop = new Texture2D(w, h, TextureFormat.RGB24, false);
            crop.SetPixels(tex.GetPixels(x, y, w, h));
            crop.Apply();
            File.WriteAllBytes(Path.ChangeExtension(s.File, null) + "_banner_closeup.png", crop.EncodeToPNG());
            Object.DestroyImmediate(crop);
            Object.DestroyImmediate(tex);
        }

        private static void ContactSheet(string outDir, List<Shot> shots)
        {
            shots = shots.Where(s => File.Exists(s.File)).ToList();
            if (shots.Count == 0) return;
            const int cols = 5, cellW = 324, cellH = 720, pad = 8;
            int rows = Mathf.CeilToInt(shots.Count / (float)cols);
            int w = cols * cellW + (cols + 1) * pad, h = rows * cellH + (rows + 1) * pad;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, new Color(0.03f, 0.05f, 0.16f, 1f));
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, w, h, 0);
            var loaded = new List<Texture2D>();
            for (int i = 0; i < shots.Count; i++)
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                tex.LoadImage(File.ReadAllBytes(shots[i].File));
                loaded.Add(tex);
                int cx = i % cols, cy = i / cols;
                Graphics.DrawTexture(new Rect(pad + cx * (cellW + pad), pad + cy * (cellH + pad), cellW, cellH), tex);
            }

            GL.PopMatrix();
            var outTex = new Texture2D(w, h, TextureFormat.RGB24, false);
            outTex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            outTex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(outDir + "/00_contact_sheet_1080x2400.png", outTex.EncodeToPNG());
            Object.DestroyImmediate(outTex);
            foreach (Texture2D t in loaded) Object.DestroyImmediate(t);
        }

        private static void WriteIndex(string outDir, List<Shot> shots)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("# Galactic Mail - final banner integration captures");
            sb.AppendLine();
            sb.AppendLine($"Generated {DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} by AlienDefense > Art > Galactic Mail Banner Preview.");
            sb.AppendLine();
            sb.AppendLine("**What these are:** Editor renders of the real MainMenu Mail screen, driven by the real `MailCenterPresenter` and the real `MailCatalog`, with QA FIXTURE mails (temporary profile, nothing claimed or saved). Android import settings are active in the Editor (ASTC decoded). **Not device captures.**");
            sb.AppendLine();
            sb.AppendLine("| Image | Resolution | Category | Rule | Banner shown | Banner area | Issues | Notes |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (Shot s in shots)
            {
                string f = s.File.Substring(outDir.Length + 1);
                sb.AppendLine($"| `{f}` | {s.Resolution.x}x{s.Resolution.y} | {s.Category} | {s.Rule} | {s.Shown} | {s.BannerPixels.x:0}x{s.BannerPixels.y:0} px ({s.MaskAspect:0.###}:1) | {(s.Issues.Count == 0 ? "none" : string.Join("<br>", s.Issues).Replace("|", "/"))} | {string.Join("<br>", s.Notes).Replace("|", "/")} |");
            }

            File.WriteAllText(outDir + "/README.md", sb.ToString());
        }
    }
}
