using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AlienDefense.Mail;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Mail
{
    /// <summary>AlienDefense > Art > Galactic Mail Artwork Manager. Overview + browser of the 43 Galactic Mail artwork files,
    /// read-only validation, approved import settings (with a change preview), catalog rebind, an Editor preview render,
    /// report export and a guarded folder import (exact names, checks, backup, confirmation). Editor only.</summary>
    public sealed class MailArtworkManagerWindow : EditorWindow
    {
        private List<MailArtworkStatus> _status = new List<MailArtworkStatus>();
        private List<MailArtworkPreview.Result> _preview = new List<MailArtworkPreview.Result>();
        private List<MailArtwork.ImportItem> _plan;
        private string _planFolder;
        private bool _allowCustomReplace;
        private string _filterGroup = "All", _filterState = "All", _search = string.Empty;
        private string _selected;
        private Vector2 _scroll, _detailScroll;
        private string _lastAction = string.Empty;

        private static readonly string[] Groups = { "All", "Banner", "Icon", "Backdrop", "Category", "Status", "Other" };
        private static readonly string[] States = { "All", "MISSING", "PLACEHOLDER", "OFFICIAL ARTWORK", "CUSTOM ARTWORK", "VERIFIED", "OWNER APPROVED", "Not bound", "Has errors", "Import changes" };
        private List<MailArtwork.BannerMapRow> _bannerMap = new List<MailArtwork.BannerMapRow>();

        [MenuItem("AlienDefense/Art/Galactic Mail Artwork Manager", false, 60)]
        public static void Open()
        {
            var w = GetWindow<MailArtworkManagerWindow>("Mail Artwork");
            w.minSize = new Vector2(860f, 560f);
            w.Revalidate();
        }

        private void OnEnable() => Revalidate();

        private void Revalidate()
        {
            try
            {
                MailArtwork.Load(true);
                _status = MailArtwork.ValidateAll();
                _bannerMap = MailArtwork.BannerMap(AssetDatabase.LoadAssetAtPath<MailCatalog>(MailArtwork.CatalogPath));
            }
            catch (Exception e)
            {
                _lastAction = "Validation failed: " + e.Message;
                _status = new List<MailArtworkStatus>();
            }
        }

        private void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Exit Play mode to manage artwork (no builder or import runs in Play mode).", MessageType.Warning);
                return;
            }

            DrawOverview();
            DrawActions();
            EditorGUILayout.BeginHorizontal();
            DrawList();
            DrawDetail();
            EditorGUILayout.EndHorizontal();
            if (_plan != null) DrawImportPlan();
            if (!string.IsNullOrEmpty(_lastAction)) EditorGUILayout.HelpBox(_lastAction, MessageType.None);
        }

        // ------------------------------------------------------------------ overview

        private void DrawOverview()
        {
            int total = _status.Count;
            int Count(Func<MailArtworkStatus, bool> f) => _status.Count(f);
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            GUILayout.Label($"Total {total}", EditorStyles.boldLabel);
            GUILayout.Label($"Missing {Count(s => s.State == MailArtState.Missing)}");
            GUILayout.Label($"Placeholder {Count(s => s.State == MailArtState.Placeholder)}");
            GUILayout.Label($"Custom {Count(s => s.State == MailArtState.CustomArtwork)}");
            GUILayout.Label($"Bound {Count(s => s.Bound)}");
            GUILayout.Label($"Verified {Count(s => s.Verified)}");
            GUILayout.Label($"Owner approved {Count(s => s.OwnerApproved)}");
            GUILayout.Label($"Errors {Count(s => s.Errors.Count > 0)}");
            GUILayout.Label($"Import changes {Count(s => s.ImportChanges.Count > 0)}");
            EditorGUILayout.EndHorizontal();
        }

        private void DrawActions()
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Validate All")) { Revalidate(); _lastAction = "Validated (read-only) " + DateTime.Now.ToString("HH:mm:ss"); }
            if (GUILayout.Button("Apply Import Settings...")) ApplyImportSettings();
            if (GUILayout.Button("Rebind Mail Sprites")) Rebind();
            if (GUILayout.Button("Preview Mail UI")) Preview();
            if (GUILayout.Button("Export Report")) Export();
            if (GUILayout.Button("Import Artwork Folder...")) PlanFolder();
            if (GUILayout.Button("Open Folder")) EditorUtility.RevealInFinder(MailArtwork.Folder);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Preview Banners in Mail Detail")) PreviewBanners();
            if (GUILayout.Button("Report Missing Banners")) ReportMissingBanners();
            if (GUILayout.Button("Open Banner Folder")) EditorUtility.RevealInFinder(MailArtBuilder.BannerDir);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            _filterGroup = Groups[EditorGUILayout.Popup("Group", Array.IndexOf(Groups, _filterGroup), Groups)];
            _filterState = States[EditorGUILayout.Popup("State", Array.IndexOf(States, _filterState), States)];
            _search = EditorGUILayout.TextField("Search", _search);
            EditorGUILayout.EndHorizontal();
        }

        private bool Visible(MailArtworkStatus s)
        {
            if (_filterGroup != "All" && s.Entry.group != _filterGroup) return false;
            if (!string.IsNullOrEmpty(_search) && s.Entry.file.IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0 &&
                s.Entry.usage.IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0) return false;
            switch (_filterState)
            {
                case "All": return true;
                case "Not bound": return !s.Bound;
                case "Has errors": return s.Errors.Count > 0;
                case "Import changes": return s.ImportChanges.Count > 0;
                case "VERIFIED": return s.Verified;
                case "OWNER APPROVED": return s.OwnerApproved;
                case "MISSING": return s.State == MailArtState.Missing;
                case "OFFICIAL ARTWORK": return s.State == MailArtState.CustomArtwork && s.Entry.IsBanner;
                default: return s.Label == _filterState || (_filterState == "CUSTOM ARTWORK" && s.State == MailArtState.CustomArtwork);
            }
        }

        // ------------------------------------------------------------------ list + detail

        private void DrawList()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(position.width * 0.56f));
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (MailArtworkStatus s in _status.Where(Visible))
            {
                EditorGUILayout.BeginHorizontal(_selected == s.Entry.file ? EditorStyles.helpBox : GUIStyle.none);
                if (GUILayout.Button(s.Entry.file, EditorStyles.label, GUILayout.Width(230f))) _selected = s.Entry.file;
                GUILayout.Label(s.Entry.group, GUILayout.Width(66f));
                GUILayout.Label(s.Label, GUILayout.Width(112f));
                GUILayout.Label(s.Bound ? "BOUND" : "-", GUILayout.Width(52f));
                GUILayout.Label(s.Errors.Count > 0 ? "ERR " + s.Errors.Count : s.Warnings.Count > 0 ? "warn " + s.Warnings.Count : "ok", GUILayout.Width(52f));
                if (GUILayout.Button("Ping", GUILayout.Width(40f))) Ping(s.Entry);
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawDetail()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);
            MailArtworkStatus s = _status.FirstOrDefault(x => x.Entry.file == _selected);
            if (s == null)
            {
                GUILayout.Label("Select a file.");
            }
            else
            {
                MailArtworkEntry e = s.Entry;
                GUILayout.Label(e.id + "  " + e.file, EditorStyles.boldLabel);
                GUILayout.Label($"State: {s.Label}   Bound: {(s.Bound ? "yes" : "no")}   GUID: {s.Guid ?? "-"}");
                GUILayout.Label($"Expected {e.width}x{e.height} ({e.aspect}), min {e.minWidth}x{e.minHeight}, {(e.transparent ? "transparent" : "opaque")}");
                GUILayout.Label($"Actual {(s.Width > 0 ? s.Width + "x" + s.Height : "-")}, {(s.Bytes > 0 ? (s.Bytes / 1024f).ToString("0.#") + " KB" : "-")}, hash {s.Hash ?? "-"}");
                GUILayout.Label($"Import (approved): Android max {e.maxSize}, {e.androidFormat}");
                EditorGUILayout.SelectableLabel("Path: " + e.AssetPath, GUILayout.Height(18f));
                if (AssetImporter.GetAtPath(e.AssetPath) is TextureImporter ti)
                {
                    var ts = new TextureImporterSettings();
                    ti.ReadTextureSettings(ts);
                    TextureImporterPlatformSettings a = ti.GetPlatformTextureSettings("Android");
                    GUILayout.Label($"Import (actual): {ti.textureType}, mesh {ts.spriteMeshType}, physics {(ts.spriteGenerateFallbackPhysicsShape ? "on" : "off")}, mips {(ti.mipmapEnabled ? "on" : "off")}, " +
                                    $"{ti.filterMode}, Android {(a.overridden ? a.maxTextureSize + " " + a.format + " q" + a.compressionQuality : "not overridden")}");
                }

                if (e.IsBanner)
                {
                    List<string> shows = MailArtwork.CategoriesShowing(e.AssetPath, _bannerMap);
                    GUILayout.Label("Shown for: " + (shows.Count > 0 ? string.Join(", ", shows) : "-"), EditorStyles.wordWrappedLabel);
                    if (s.State == MailArtState.Missing && !string.IsNullOrEmpty(e.fallback)) GUILayout.Label("FALLBACK: this category shows the " + e.fallback + " banner until the file exists.");
                }
                EditorGUILayout.LabelField("Usage", e.usage, EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Binding", e.binding, EditorStyles.wordWrappedLabel);
                foreach (string x in s.Errors) EditorGUILayout.HelpBox(x, MessageType.Error);
                foreach (string x in s.Warnings) EditorGUILayout.HelpBox(x, MessageType.Warning);
                foreach (string x in s.ImportChanges) EditorGUILayout.HelpBox("Import change: " + x, MessageType.Info);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(e.AssetPath);
                if (tex != null)
                {
                    float wPx = Mathf.Min(position.width * 0.4f, 360f);
                    Rect r = GUILayoutUtility.GetRect(wPx, wPx * e.height / e.width, GUILayout.ExpandWidth(false));
                    EditorGUI.DrawTextureTransparent(r, tex, ScaleMode.ScaleToFit);
                }

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Copy filename")) { EditorGUIUtility.systemCopyBuffer = e.file; _lastAction = "Copied " + e.file; }
                if (GUILayout.Button("Copy prompt")) { EditorGUIUtility.systemCopyBuffer = e.prompt + "\n\nNegative: " + e.negative; _lastAction = "Copied prompt of " + e.file; }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.LabelField("Prompt", e.prompt, EditorStyles.wordWrappedLabel);

                // owner approval: only custom artwork without errors; recorded with its content hash (lapses when the file changes)
                using (new EditorGUI.DisabledScope(s.State != MailArtState.CustomArtwork || s.Errors.Count > 0))
                {
                    if (!s.OwnerApproved && GUILayout.Button("Mark OWNER APPROVED (owner only)") &&
                        EditorUtility.DisplayDialog("Owner approval", $"Record {e.file} (hash {s.Hash}) as approved by the owner?", "Approve", "Cancel"))
                    {
                        MailArtwork.SetApproval(e.file, s.Hash, true);
                        Revalidate();
                    }

                    if (s.OwnerApproved && GUILayout.Button("Revoke approval"))
                    {
                        MailArtwork.SetApproval(e.file, null, false);
                        Revalidate();
                    }
                }
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private static void Ping(MailArtworkEntry e)
        {
            var o = AssetDatabase.LoadMainAssetAtPath(e.AssetPath);
            if (o != null) EditorGUIUtility.PingObject(o);
            else EditorUtility.RevealInFinder(e.Folder);
        }

        private void PreviewBanners()
        {
            if (!EditorUtility.DisplayDialog("Preview banners", "Render the real Mail Detail once per category (15) with QA FIXTURE mails into " + MailBannerCapture.OutDir +
                    "?\n\nEditor render only: no Play mode, no save, no server, nothing claimed. MainMenu is opened additively if needed and closed without saving.", "Render", "Cancel")) return;
            List<MailBannerCapture.Shot> shots = MailBannerCapture.Run();
            _lastAction = $"Banner preview: {shots.Count} render(s), {shots.Sum(x => x.Issues.Count)} issue(s) -> {MailBannerCapture.OutDir}";
        }

        private void ReportMissingBanners()
        {
            Revalidate();
            List<MailArtworkStatus> missing = _status.Where(s => s.Entry.IsBanner && s.State == MailArtState.Missing).ToList();
            _lastAction = missing.Count == 0
                ? "Every banner of the manifest has official artwork."
                : $"{missing.Count} banner(s) missing in {MailArtBuilder.BannerDir}:\n" + string.Join("\n", missing.Select(s => $"  {s.Entry.file} -> shown with the {s.Entry.fallback ?? "System"} banner"));
        }

        // ------------------------------------------------------------------ actions

        private void ApplyImportSettings()
        {
            List<MailArtworkStatus> todo = _status.Where(s => s.ImportChanges.Count > 0).ToList();
            if (todo.Count == 0)
            {
                _lastAction = "Import settings already match the approved rules.";
                return;
            }

            var sb = new StringBuilder();
            foreach (MailArtworkStatus s in todo.Take(12)) sb.AppendLine(s.Entry.file + ": " + string.Join("; ", s.ImportChanges));
            if (todo.Count > 12) sb.AppendLine("... and " + (todo.Count - 12) + " more (see the report)");
            if (!EditorUtility.DisplayDialog("Apply approved import settings", $"{todo.Count} file(s) change (importer only; PNG bytes, .meta GUIDs and references stay):\n\n{sb}", "Apply", "Cancel")) return;
            List<string> changed = MailArtwork.ApplyImportSettingsAll(todo.Select(s => s.Entry));
            Revalidate();
            _lastAction = "Import settings applied to " + changed.Count + " file(s): " + string.Join(", ", changed);
        }

        private void Rebind()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MailCatalog>(MailArtwork.CatalogPath);
            List<string> log = MailArtwork.Rebind(catalog);
            Revalidate();
            _lastAction = log.Count == 0 ? "Rebind: nothing to change." : "Rebind:\n" + string.Join("\n", log);
        }

        private void Preview()
        {
            if (EditorUtility.DisplayDialog("Preview Mail UI", "Render the mail screen with QA FIXTURE data at 4 resolutions into " + MailArtworkPreview.OutDir +
                    "?\n\nEditor preview only: no Play mode, no save, no server. MainMenu is opened additively if needed and closed without saving.", "Render", "Cancel"))
            {
                _preview = MailArtworkPreview.Run(true);
                _lastAction = $"Preview: {_preview.Count} render(s), {_preview.Sum(p => p.Issues.Count)} layout issue(s). Export the report for details.";
            }
        }

        private void Export()
        {
            Revalidate();
            string path = MailArtworkReport.Write(_status, _preview);
            File.WriteAllText("Docs/Mail/MailArtworkManifest.csv", MailArtwork.Csv());
            File.WriteAllText("Docs/Mail/MailArtworkGenerationPrompts.md", MailArtworkReport.Prompts());
            _lastAction = "Exported " + path + ", Docs/Mail/MailArtworkManifest.csv, Docs/Mail/MailArtworkGenerationPrompts.md";
        }

        // ------------------------------------------------------------------ guarded folder import

        private void PlanFolder()
        {
            string folder = EditorUtility.OpenFolderPanel("Folder with Galactic Mail PNGs (exact names)", string.Empty, string.Empty);
            if (string.IsNullOrEmpty(folder)) return;
            foreach (string own in new[] { MailArtwork.Folder, MailArtBuilder.BannerDir })
            {
                if (!Path.GetFullPath(folder).TrimEnd('\\', '/').Equals(Path.GetFullPath(own).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) continue;
                _lastAction = "Pick a folder outside " + own + ".";
                return;
            }

            _planFolder = folder;
            _plan = MailArtwork.PlanImport(folder);
            _allowCustomReplace = false;
        }

        private void DrawImportPlan()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label("Import plan (nothing copied yet): " + _planFolder, EditorStyles.boldLabel);
            foreach (MailArtwork.ImportItem it in _plan)
            {
                GUILayout.Label($"{it.Action,-18} {it.File}  {string.Join(" | ", it.Notes)}");
            }

            bool hasCustom = _plan.Any(p => p.Action == MailArtwork.ImportAction.ReplaceCustom);
            if (hasCustom) _allowCustomReplace = EditorGUILayout.ToggleLeft("Also replace files that are already CUSTOM ARTWORK (backed up first)", _allowCustomReplace);
            int n = _plan.Count(p => p.Action == MailArtwork.ImportAction.New || p.Action == MailArtwork.ImportAction.ReplacePlaceholder ||
                                     (p.Action == MailArtwork.ImportAction.ReplaceCustom && _allowCustomReplace));
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(n == 0))
            {
                if (GUILayout.Button($"Import {n} file(s)") && EditorUtility.DisplayDialog("Import artwork",
                        $"Copy {n} PNG(s) into their manifest folders (banners: {MailArtBuilder.BannerDir}, other art: {MailArtwork.Folder})?\n\nExisting files are backed up to {MailArtwork.BackupRoot}/<time>/ first. Only PNG bytes change; .meta files and GUIDs stay. Then the approved import settings and the catalog rebind run.",
                        "Import", "Cancel"))
                {
                    List<string> log = MailArtwork.ExecuteImport(_plan, _allowCustomReplace, out string backup);
                    _plan = null;
                    Revalidate();
                    _lastAction = "Import done (backup: " + backup + "):\n" + string.Join("\n", log);
                }
            }

            if (GUILayout.Button("Cancel plan")) _plan = null;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }
    }

    /// <summary>Markdown exports of the artwork manager (validation report + generation prompts).</summary>
    public static class MailArtworkReport
    {
        public const string ReportPath = "Docs/Mail/MailArtworkValidationReport.md";

        public static string Write(List<MailArtworkStatus> status, List<MailArtworkPreview.Result> preview)
        {
            var sb = new StringBuilder();
            string now = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
            sb.AppendLine("# Galactic Mail - artwork validation report");
            sb.AppendLine();
            sb.AppendLine($"Generated {now} by AlienDefense > Art > Galactic Mail Artwork Manager > Export (read-only validation).");
            sb.AppendLine();
            sb.AppendLine("**Status labels:** MISSING (no file, UI fallback; banners: MISSING (FALLBACK) = shown with another category's official banner) · PLACEHOLDER (procedural file, builder marker matches) · OFFICIAL ARTWORK (owner banner in " + MailArtBuilder.BannerDir + ") · CUSTOM ARTWORK (other file not made by the builder) · BOUND (referenced by MailCatalog or MainMenu) · VERIFIED (custom + no error + approved import settings + bound) · OWNER APPROVED (owner clicked approve; recorded with the content hash).");
            sb.AppendLine();
            int C(Func<MailArtworkStatus, bool> f) => status.Count(f);
            sb.AppendLine("| Total | Missing | Placeholder | Custom | Bound | Verified | Owner approved | With errors | Import changes pending |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            sb.AppendLine($"| {status.Count} | {C(s => s.State == MailArtState.Missing)} | {C(s => s.State == MailArtState.Placeholder)} | {C(s => s.State == MailArtState.CustomArtwork)} | {C(s => s.Bound)} | {C(s => s.Verified)} | {C(s => s.OwnerApproved)} | {C(s => s.Errors.Count > 0)} | {C(s => s.ImportChanges.Count > 0)} |");
            sb.AppendLine();
            sb.AppendLine("## Files");
            sb.AppendLine();
            sb.AppendLine("| ID | File | Group | State | Bound | Actual size | Errors | Warnings | Import changes |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (MailArtworkStatus s in status)
            {
                string Cell(List<string> l) => l.Count == 0 ? "-" : string.Join("<br>", l).Replace("|", "/");
                sb.AppendLine($"| {s.Entry.id} | `{s.Entry.file}` | {s.Entry.group} | {s.Label} | {(s.Bound ? "BOUND" : "-")} | {(s.Width > 0 ? s.Width + "x" + s.Height : "-")} | {Cell(s.Errors)} | {Cell(s.Warnings)} | {Cell(s.ImportChanges)} |");
            }

            sb.AppendLine();
            List<MailArtwork.BannerMapRow> map = MailArtwork.BannerMap(AssetDatabase.LoadAssetAtPath<MailCatalog>(MailArtwork.CatalogPath));
            sb.AppendLine("## Banner per category (resolved from the real MailCatalog)");
            sb.AppendLine();
            sb.AppendLine("| Category | Banner shown | Rule | Asset |");
            sb.AppendLine("|---|---|---|---|");
            foreach (MailArtwork.BannerMapRow r in map)
            {
                string shown = r.Sprite != null ? r.Sprite.name : "(none)";
                string rule = r.Source == MailCatalog.BannerSource.Category ? "own OFFICIAL ARTWORK" : r.Source == MailCatalog.BannerSource.Fallback ? "FALLBACK (" + r.FallbackTo + ")" : r.Source.ToString().ToUpperInvariant();
                sb.AppendLine($"| {r.Category} | {shown} | {rule} | {(r.Path != null ? "`" + r.Path + "`" : "-")} |");
            }

            sb.AppendLine();
            int official = status.Count(s => s.Entry.IsBanner && s.State == MailArtState.CustomArtwork);
            sb.AppendLine("## Banner memory (ASTC block math: ceil(w/6) x ceil(h/6) x 16 bytes, no mip maps)");
            sb.AppendLine();
            long b1024 = MailArtwork.AstcBytes(1024, 256, 1024, 6), b2048 = MailArtwork.AstcBytes(2048, 512, 2048, 6);
            sb.AppendLine($"| Android import | One banner | {official} official banners (all referenced by MailCatalog, loaded at app start via Bootstrap > MetaContentCatalog) |");
            sb.AppendLine("|---|---|---|");
            sb.AppendLine($"| Max 1024 -> 1024x256 | {b1024 / 1024f:0.#} KB | {b1024 * official / 1048576f:0.##} MB |");
            sb.AppendLine($"| Max 2048 (approved) -> 2048x512 | {b2048 / 1024f:0.#} KB | {b2048 * official / 1048576f:0.##} MB |");
            sb.AppendLine();
            if (preview != null && preview.Count > 0)
            {
                sb.AppendLine("## Editor preview (QA fixture data, Editor render - not a device capture)");
                sb.AppendLine();
                sb.AppendLine("| Resolution | State | Canvas units | Banner on screen (px) | Layout issues | Image |");
                sb.AppendLine("|---|---|---|---|---|---|");
                foreach (MailArtworkPreview.Result p in preview)
                {
                    string banner = p.BannerPixels.x > 0f ? $"{p.BannerPixels.x:0}x{p.BannerPixels.y:0}" : "-";
                    string issues = p.Issues.Count == 0 ? "none" : string.Join("<br>", p.Issues).Replace("|", "/");
                    sb.AppendLine($"| {p.Resolution.x}x{p.Resolution.y} | {p.State} | {p.CanvasUnits.x:0}x{p.CanvasUnits.y:0} | {banner} | {issues} | {(p.File != null ? "`" + p.File + "`" : "-")} |");
                }

                sb.AppendLine();
            }

            File.WriteAllText(ReportPath, sb.ToString());
            return ReportPath;
        }

        public static string Prompts()
        {
            MailArtworkManifestData m = MailArtwork.Load();
            var sb = new StringBuilder();
            sb.AppendLine("# Galactic Mail - artwork generation prompts");
            sb.AppendLine();
            sb.AppendLine("**For:** the owner (or an artist) producing the final Galactic Mail art with their own image tool.");
            sb.AppendLine($"**Source of truth:** `{MailArtwork.ManifestPath}` ({m.entries.Count} entries). `Docs/Mail/MailArtworkManifest.csv` is the same data. This file is exported from it (Artwork Manager > Export); do not edit it by hand.");
            sb.AppendLine();
            sb.AppendLine("**Global style (part of every prompt):** " + m.style + ".");
            sb.AppendLine();
            sb.AppendLine("**Delivery rules**");
            sb.AppendLine("- PNG, sRGB, 8-bit; the exact file name below (case-sensitive).");
            sb.AppendLine("- Banners: 2048x512 opaque (1024x256 is accepted; 4:1 is required), delivered into " + MailArtBuilder.BannerDir + ". Icons: the listed size, transparent background.");
            sb.AppendLine("- No text, dates, numbers or reward amounts in any image. The UI draws them.");
            sb.AppendLine("- Original designs only.");
            sb.AppendLine();
            sb.AppendLine("| Group | Count |");
            sb.AppendLine("|---|---|");
            foreach (string g in new[] { "Banner", "Icon", "Backdrop", "Category", "Status", "Other" }) sb.AppendLine($"| {g} | {m.entries.Count(e => e.group == g)} |");
            sb.AppendLine($"| **Total** | **{m.entries.Count}** |");
            sb.AppendLine();
            foreach (MailArtworkEntry e in m.entries)
            {
                sb.AppendLine($"## {e.id} · `{e.file}`");
                sb.AppendLine();
                sb.AppendLine("| | |");
                sb.AppendLine("|---|---|");
                sb.AppendLine($"| Dimensions | {e.width}x{e.height} ({e.aspect}){(e.IsBanner ? "; minimum 1024x256" : "")} |");
                sb.AppendLine($"| Transparency | {(e.transparent ? "yes (transparent background)" : "no (opaque)")} |");
                sb.AppendLine($"| Import | Sprite, mip maps off, Android max {e.maxSize}, {e.androidFormat.Replace("_", " ")} |");
                sb.AppendLine($"| UI usage | {e.usage} |");
                sb.AppendLine($"| Binding | `{e.binding}` |");
                sb.AppendLine($"| Folder | `{e.Folder}` |");
                if (!string.IsNullOrEmpty(e.fallback)) sb.AppendLine($"| Fallback while missing | the {e.fallback} banner |");
                sb.AppendLine($"| Padding / safe area | {e.padding} |");
                sb.AppendLine();
                sb.AppendLine("**Prompt**");
                sb.AppendLine();
                sb.AppendLine("> " + e.prompt);
                sb.AppendLine();
                sb.AppendLine("**Negative prompt**");
                sb.AppendLine();
                sb.AppendLine("> " + e.negative);
                sb.AppendLine();
            }

            return sb.ToString();
        }
    }
}
