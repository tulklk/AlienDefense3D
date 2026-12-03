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
    [Serializable]
    public sealed class MailArtworkEntry
    {
        public string id, file, group, aspect, androidFormat, usage, binding, padding, prompt, negative;
        public int width, height, minWidth, minHeight, maxSize;
        public bool transparent;

        /// <summary>Optional per-file folder (official banners live in Assets/_Game/Art/Banners); empty = the manifest folder.</summary>
        public string folder;

        /// <summary>Banners only: category whose banner is shown while this file is missing (visual only).</summary>
        public string fallback;

        public string Folder => string.IsNullOrEmpty(folder) ? MailArtwork.Folder : folder;
        public string AssetPath => Folder + "/" + file;
        public bool IsBanner => group == "Banner";
    }

    [Serializable]
    public sealed class MailArtworkManifestData
    {
        public int version;
        public string folder, style, note;
        public List<MailArtworkEntry> entries = new List<MailArtworkEntry>();
    }

    public enum MailArtState
    {
        Missing,
        Placeholder,
        CustomArtwork,
    }

    /// <summary>Validation result of one file. Read-only: producing it never changes a file or a .meta.</summary>
    public sealed class MailArtworkStatus
    {
        public MailArtworkEntry Entry;
        public MailArtState State;
        public bool Bound, OwnerApproved, Verified;
        public int Width, Height;
        public long Bytes;
        public string Hash, Guid;
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> ImportChanges = new List<string>();

        public string Label =>
            State == MailArtState.Missing ? (Entry != null && Entry.IsBanner && !string.IsNullOrEmpty(Entry.fallback) ? "MISSING (FALLBACK)" : "MISSING") :
            State == MailArtState.Placeholder ? "PLACEHOLDER" :
            OwnerApproved ? "OWNER APPROVED" : Verified ? "VERIFIED" : Entry != null && Entry.IsBanner ? "OFFICIAL ARTWORK" : "CUSTOM ARTWORK";
    }

    /// <summary>Galactic Mail artwork rules (one place): manifest, validation, approved import settings, catalog rebind, folder
    /// import with backup. Owner files are never overwritten without an explicit confirmation and a backup, and a .meta is
    /// never deleted or rewritten by hand (only TextureImporter settings change, so GUIDs and references survive).</summary>
    public static class MailArtwork
    {
        public const string Folder = MailArtBuilder.Dir;
        public const string ManifestPath = "Assets/_Game/Scripts/Editor/Mail/MailArtworkManifest.json";
        public const string CatalogPath = "Assets/_Game/Data/Mail/MailCatalog.asset";
        public const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        public const string ApprovalsPath = "Docs/Mail/MailArtworkApprovals.json"; // project root, outside Assets
        public const string BackupRoot = "Backups/MailArtwork"; // project root, git-ignored (/[Bb]ackups/)
        public const float PaddingWarn = 0.06f; // the brief asks 10 %; below 6 % the icon reads cramped

        /// <summary>Android ASTC quality of banners: 100 = "Best" (import time only; the runtime size is the same).</summary>
        public const int BannerCompressionQuality = 100;

        private static MailArtworkManifestData _cached;

        public static MailArtworkManifestData Load(bool reload = false)
        {
            if (_cached != null && !reload) return _cached;
            string json = File.ReadAllText(ManifestPath);
            _cached = JsonUtility.FromJson<MailArtworkManifestData>(json) ?? new MailArtworkManifestData();
            return _cached;
        }

        public static MailArtworkEntry Find(string file) => Load().entries.FirstOrDefault(e => string.Equals(e.file, file, StringComparison.Ordinal));

        // ------------------------------------------------------------------ validation (read-only)

        public static List<MailArtworkStatus> ValidateAll()
        {
            HashSet<string> catalogDeps = Deps(CatalogPath), sceneDeps = Deps(ScenePath);
            Dictionary<string, string> approvals = LoadApprovals();
            return Load().entries.Select(e => Validate(e, catalogDeps, sceneDeps, approvals)).ToList();
        }

        public static MailArtworkStatus Validate(MailArtworkEntry e, HashSet<string> catalogDeps, HashSet<string> sceneDeps,
            Dictionary<string, string> approvals)
        {
            var s = new MailArtworkStatus { Entry = e };
            string path = e.AssetPath;
            if (!File.Exists(path))
            {
                s.State = MailArtState.Missing;
                s.Warnings.Add(e.IsBanner && !string.IsNullOrEmpty(e.fallback)
                    ? "file missing - mails of this category show the " + e.fallback + " banner (visual fallback)"
                    : "file missing - the UI uses its fallback");
                return s;
            }

            byte[] bytes = File.ReadAllBytes(path);
            s.Bytes = bytes.LongLength;
            s.Hash = MailArtBuilder.FileHash(path);
            s.Guid = AssetDatabase.AssetPathToGUID(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            s.State = IsPlaceholder(importer, s.Hash) ? MailArtState.Placeholder : MailArtState.CustomArtwork;

            if (!TryReadPngSize(bytes, out s.Width, out s.Height)) s.Errors.Add("not a PNG file");
            else CheckDimensions(e, s.Width, s.Height, s.Errors, s.Warnings);

            if (s.Errors.Count == 0) CheckPixels(e, bytes, s.Errors, s.Warnings);
            if (importer == null) s.Errors.Add("no TextureImporter (not imported yet)");
            else s.ImportChanges.AddRange(ImportChanges(e, importer));

            s.Bound = IsBound(e, catalogDeps, sceneDeps);
            if (!s.Bound) s.Warnings.Add("not referenced by MailCatalog / MainMenu yet - run Rebind");
            s.Verified = s.State == MailArtState.CustomArtwork && s.Errors.Count == 0 && s.ImportChanges.Count == 0 && s.Bound;
            s.OwnerApproved = s.State == MailArtState.CustomArtwork && approvals != null && approvals.TryGetValue(e.file, out string h) && h == s.Hash;
            return s;
        }

        public static bool IsPlaceholder(TextureImporter importer, string hash) =>
            importer != null && importer.userData == MailArtBuilder.ProceduralMarker + ":" + hash;

        /// <summary>Aspect must match (2 %), size at least the minimum. Bigger than the delivery size is fine (downscaled on import).</summary>
        public static void CheckDimensions(MailArtworkEntry e, int w, int h, List<string> errors, List<string> warnings)
        {
            if (w <= 0 || h <= 0)
            {
                errors.Add("invalid size " + w + "x" + h);
                return;
            }

            float want = e.width / (float)e.height, got = w / (float)h;
            if (Mathf.Abs(got / want - 1f) > 0.02f)
            {
                errors.Add($"aspect {w}x{h} ({got:0.###}:1) - expected {e.aspect} ({e.width}x{e.height})");
                return;
            }

            if (w < e.minWidth || h < e.minHeight) errors.Add($"too small {w}x{h} - minimum {e.minWidth}x{e.minHeight}");
            else if (w < e.width) warnings.Add($"{w}x{h} is below the delivery size {e.width}x{e.height} (accepted)");
            else if (w > e.width * 2) warnings.Add($"{w}x{h} is much larger than needed ({e.width}x{e.height}); Android imports at max {e.maxSize}");
        }

        /// <summary>Alpha rules: opaque files must be fully opaque; transparent files need transparent corners and padding.</summary>
        public static void CheckPixels(MailArtworkEntry e, byte[] png, List<string> errors, List<string> warnings)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(png, false))
                {
                    errors.Add("PNG could not be decoded");
                    return;
                }

                CheckPixels(e, tex.GetPixels32(), tex.width, tex.height, errors, warnings);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        public static void CheckPixels(MailArtworkEntry e, Color32[] px, int w, int h, List<string> errors, List<string> warnings)
        {
            if (!e.transparent)
            {
                int clear = 0;
                for (int i = 0; i < px.Length; i++)
                {
                    if (px[i].a < 250) clear++;
                }

                if (clear > 0) warnings.Add($"{clear} non-opaque pixel(s) in an opaque {e.group.ToLowerInvariant()} (alpha is ignored on import)");
                return;
            }

            int corners = px[0].a + px[w - 1].a + px[(h - 1) * w].a + px[h * w - 1].a;
            if (corners > 4 * 25) errors.Add("background is not transparent (corner alpha)");
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (px[x + y * w].a <= 25) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }

            if (maxX < 0)
            {
                errors.Add("image is fully transparent");
                return;
            }

            float pad = Mathf.Min(Mathf.Min(minX, w - 1 - maxX) / (float)w, Mathf.Min(minY, h - 1 - maxY) / (float)h);
            if (pad < PaddingWarn) warnings.Add($"padding {pad * 100f:0.#} % (brief: 10 %) - the subject may look cramped or clipped");
        }

        public static bool TryReadPngSize(byte[] b, out int w, out int h)
        {
            w = h = 0;
            if (b == null || b.Length < 24 || b[0] != 0x89 || b[1] != 0x50 || b[2] != 0x4E || b[3] != 0x47) return false;
            w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
            h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
            return true;
        }

        private static HashSet<string> Deps(string assetPath) =>
            File.Exists(assetPath) ? new HashSet<string>(AssetDatabase.GetDependencies(assetPath, false)) : new HashSet<string>();

        public static bool IsBound(MailArtworkEntry e, HashSet<string> catalogDeps, HashSet<string> sceneDeps)
        {
            bool catalog = e.binding.Contains("catalog."), scene = e.binding.Contains("scene:");
            return (catalog && catalogDeps.Contains(e.AssetPath)) || (scene && sceneDeps.Contains(e.AssetPath));
        }

        // ------------------------------------------------------------------ approved import settings

        public static TextureImporterFormat AndroidFormat(MailArtworkEntry e) =>
            e.androidFormat == "ASTC_4x4" ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;

        /// <summary>Differences between the importer and the approved settings ("field: current -> approved"). Read-only.</summary>
        public static List<string> ImportChanges(MailArtworkEntry e, TextureImporter imp)
        {
            var c = new List<string>();
            void Diff(string name, object cur, object want)
            {
                if (!Equals(cur, want)) c.Add($"{name}: {cur} -> {want}");
            }

            Diff("Texture Type", imp.textureType, TextureImporterType.Sprite);
            Diff("Sprite Mode", imp.spriteImportMode, SpriteImportMode.Single);
            Diff("Mip Maps", imp.mipmapEnabled, false);
            Diff("Wrap Mode", imp.wrapMode, TextureWrapMode.Clamp);
            Diff("Non-Power of 2", imp.npotScale, TextureImporterNPOTScale.None);
            Diff("sRGB", imp.sRGBTexture, true);
            Diff("Alpha Source", imp.alphaSource, e.transparent ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None);
            if (e.transparent) Diff("Alpha Is Transparency", imp.alphaIsTransparency, true);
            if (e.IsBanner)
            {
                // official full-bleed artwork: exact quad, no physics outline, GPU only, plain bilinear
                var ts = new TextureImporterSettings();
                imp.ReadTextureSettings(ts);
                Diff("Mesh Type", ts.spriteMeshType, SpriteMeshType.FullRect);
                Diff("Generate Physics Shape", ts.spriteGenerateFallbackPhysicsShape, false);
                Diff("Alpha Is Transparency", imp.alphaIsTransparency, false);
                Diff("Read/Write", imp.isReadable, false);
                Diff("Filter Mode", imp.filterMode, FilterMode.Bilinear);
                Diff("Aniso Level", imp.anisoLevel, 1);
            }

            TextureImporterPlatformSettings a = imp.GetPlatformTextureSettings("Android");
            Diff("Android override", a.overridden, true);
            Diff("Android Max Size", a.maxTextureSize, e.maxSize);
            Diff("Android Format", a.format, AndroidFormat(e));
            if (e.IsBanner) Diff("Android Compression Quality", a.compressionQuality, BannerCompressionQuality);
            return c;
        }

        /// <summary>Writes the approved settings into the importer (not the PNG; the .meta keeps its GUID). Caller re-imports.</summary>
        public static void ApplyImportSettings(MailArtworkEntry e, TextureImporter imp)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.sRGBTexture = true;
            imp.alphaSource = e.transparent ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            imp.alphaIsTransparency = e.transparent;
            if (e.IsBanner)
            {
                var ts = new TextureImporterSettings();
                imp.ReadTextureSettings(ts);
                ts.spriteMeshType = SpriteMeshType.FullRect;
                ts.spriteGenerateFallbackPhysicsShape = false;
                imp.SetTextureSettings(ts);
                imp.isReadable = false;
                imp.filterMode = FilterMode.Bilinear;
                imp.anisoLevel = 1;
            }

            TextureImporterPlatformSettings a = imp.GetPlatformTextureSettings("Android");
            a.overridden = true;
            a.maxTextureSize = e.maxSize;
            a.format = AndroidFormat(e);
            if (e.IsBanner) a.compressionQuality = BannerCompressionQuality;
            imp.SetPlatformTextureSettings(a);
        }

        /// <summary>Applies the approved import settings to every listed file that differs. Returns the files changed.</summary>
        public static List<string> ApplyImportSettingsAll(IEnumerable<MailArtworkEntry> entries)
        {
            var changed = new List<string>();
            foreach (MailArtworkEntry e in entries)
            {
                if (!(AssetImporter.GetAtPath(e.AssetPath) is TextureImporter imp) || ImportChanges(e, imp).Count == 0) continue;
                ApplyImportSettings(e, imp);
                imp.SaveAndReimport();
                changed.Add(e.file);
            }

            return changed;
        }

        // ------------------------------------------------------------------ catalog rebind

        /// <summary>Points MailCatalog at the files by exact name. Owner category / status files fill CustomIcon / StatusArt
        /// (empty when the file is missing = code fallback); banners and built-in icons are only replaced by an existing file.
        /// Scene bindings ("scene:") already follow the file by GUID. Returns one line per change.</summary>
        public static List<string> Rebind(MailCatalog catalog)
        {
            var log = new List<string>();
            if (catalog == null) return log;
            var so = new SerializedObject(catalog);
            SerializedProperty cats = so.FindProperty("_categories");
            foreach (MailArtworkEntry e in Load().entries)
            {
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(e.AssetPath);
                if (File.Exists(e.AssetPath) && sprite == null) log.Add(e.file + ": exists but is not a Sprite - apply the import settings first");
                foreach (string part in e.binding.Split(';'))
                {
                    string[] kv = part.Split(':');
                    string key = kv[0], arg = kv.Length > 1 ? kv[1] : null;
                    switch (key)
                    {
                        case "catalog.banner":
                            // official art or EMPTY: an empty slot shows the visual fallback category, never an old placeholder
                            SetCategory(cats, arg, "Banner", sprite, e.file, log);
                            break;
                        case "catalog.icon":
                            if (sprite != null) SetCategory(cats, arg, "Icon", sprite, e.file, log);
                            break;
                        case "catalog.custom-icon":
                            foreach (string c in arg.Split(',')) SetCategory(cats, c, "CustomIcon", sprite, e.file, log);
                            break;
                        case "catalog.default-banner":
                            if (sprite != null) Set(so.FindProperty("_defaultBanner"), sprite, e.file + " -> default banner", log);
                            break;
                        case "catalog.default-icon":
                            if (sprite != null) Set(so.FindProperty("_defaultIcon"), sprite, e.file + " -> default icon", log);
                            break;
                        case "catalog.status":
                            Set(so.FindProperty("_statusArt").FindPropertyRelative(arg), sprite, e.file + " -> StatusArt." + arg, log);
                            break;
                    }
                }
            }

            RebindBannerFallbacks(so.FindProperty("_bannerFallbacks"), log);
            if (so.ApplyModifiedPropertiesWithoutUndo())
            {
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
            }

            return log;
        }

        /// <summary>Writes MailCatalog._bannerFallbacks from the manifest ("fallback" of each banner entry). The rows stay when
        /// the category's own banner arrives: its own artwork always wins, so adding a PNG + Rebind is the whole update.</summary>
        private static void RebindBannerFallbacks(SerializedProperty list, List<string> log)
        {
            if (list == null) return;
            var rows = new List<(MailCategory cat, MailCategory use)>();
            foreach (MailArtworkEntry e in Load().entries.Where(x => x.IsBanner && !string.IsNullOrEmpty(x.fallback)))
            {
                string catName = BannerCategoryOf(e);
                if (!Enum.TryParse(catName, out MailCategory cat) || !Enum.TryParse(e.fallback, out MailCategory use))
                {
                    log.Add(e.file + ": invalid fallback " + catName + " -> " + e.fallback);
                    continue;
                }

                rows.Add((cat, use));
            }

            bool same = list.arraySize == rows.Count;
            for (int i = 0; same && i < rows.Count; i++)
            {
                SerializedProperty el = list.GetArrayElementAtIndex(i);
                same = el.FindPropertyRelative("Category").intValue == (int)rows[i].cat && el.FindPropertyRelative("UseBannerOf").intValue == (int)rows[i].use;
            }

            if (same) return;
            list.arraySize = rows.Count;
            for (int i = 0; i < rows.Count; i++)
            {
                SerializedProperty el = list.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("Category").intValue = (int)rows[i].cat;
                el.FindPropertyRelative("UseBannerOf").intValue = (int)rows[i].use;
                log.Add($"banner fallback {rows[i].cat} -> {rows[i].use}");
            }
        }

        /// <summary>The category a banner entry binds ("catalog.banner:X"), or null.</summary>
        public static string BannerCategoryOf(MailArtworkEntry e)
        {
            foreach (string part in (e.binding ?? string.Empty).Split(';'))
            {
                if (part.StartsWith("catalog.banner:", StringComparison.Ordinal)) return part.Substring("catalog.banner:".Length);
            }

            return null;
        }

        private static void SetCategory(SerializedProperty cats, string category, string field, Sprite sprite, string file, List<string> log)
        {
            if (!Enum.TryParse(category, out MailCategory cat))
            {
                log.Add(file + ": unknown category " + category);
                return;
            }

            for (int i = 0; i < cats.arraySize; i++)
            {
                SerializedProperty el = cats.GetArrayElementAtIndex(i);
                if (el.FindPropertyRelative("Category").intValue != (int)cat) continue;
                Set(el.FindPropertyRelative(field), sprite, $"{file} -> {cat}.{field}", log);
                return;
            }

            log.Add(file + ": category " + cat + " has no art row in MailCatalog (run the Mail Center builder)");
        }

        private static void Set(SerializedProperty p, Sprite sprite, string what, List<string> log)
        {
            if (p == null || p.objectReferenceValue == sprite) return;
            p.objectReferenceValue = sprite;
            log.Add(what + (sprite == null ? " = (empty: fallback)" : " = bound"));
        }

        // ------------------------------------------------------------------ banner mapping (read-only)

        public sealed class BannerMapRow
        {
            public MailCategory Category;
            public Sprite Sprite;
            public MailCatalog.BannerSource Source;
            public string Path;
            public MailCategory? FallbackTo;
        }

        /// <summary>What every category shows in Mail Detail right now (own artwork / visual fallback / default), as the
        /// runtime resolves it from the real MailCatalog.</summary>
        public static List<BannerMapRow> BannerMap(MailCatalog catalog)
        {
            var rows = new List<BannerMapRow>();
            if (catalog == null) return rows;
            foreach (MailCategory c in (MailCategory[])Enum.GetValues(typeof(MailCategory)))
            {
                Sprite s = catalog.GetCategoryBanner(c, out MailCatalog.BannerSource src);
                rows.Add(new BannerMapRow
                {
                    Category = c, Sprite = s, Source = src, Path = s != null ? AssetDatabase.GetAssetPath(s) : null,
                    FallbackTo = catalog.TryGetFallback(c, out MailCategory f) ? f : (MailCategory?)null,
                });
            }

            return rows;
        }

        /// <summary>Categories whose Mail Detail shows this file (own category and every category falling back to it).</summary>
        public static List<string> CategoriesShowing(string assetPath, List<BannerMapRow> map) =>
            map.Where(r => r.Path == assetPath).Select(r => r.Source == MailCatalog.BannerSource.Category ? r.Category.ToString() : r.Category + " (" + r.Source.ToString().ToLowerInvariant() + ")").ToList();

        // ------------------------------------------------------------------ owner approval (Docs/Mail/MailArtworkApprovals.json)

        [Serializable]
        private sealed class ApprovalRow
        {
            public string file, hash, approvedAtUtc;
        }

        [Serializable]
        private sealed class ApprovalFile
        {
            public List<ApprovalRow> rows = new List<ApprovalRow>();
        }

        /// <summary>file -> content hash at approval time (an approval lapses when the file changes).</summary>
        public static Dictionary<string, string> LoadApprovals()
        {
            var d = new Dictionary<string, string>();
            if (!File.Exists(ApprovalsPath)) return d;
            ApprovalFile f = JsonUtility.FromJson<ApprovalFile>(File.ReadAllText(ApprovalsPath));
            if (f?.rows != null)
            {
                foreach (ApprovalRow r in f.rows) d[r.file] = r.hash;
            }

            return d;
        }

        public static void SetApproval(string file, string hash, bool approved)
        {
            ApprovalFile f = File.Exists(ApprovalsPath) ? JsonUtility.FromJson<ApprovalFile>(File.ReadAllText(ApprovalsPath)) : new ApprovalFile();
            f.rows.RemoveAll(r => r.file == file);
            if (approved) f.rows.Add(new ApprovalRow { file = file, hash = hash, approvedAtUtc = DateTime.UtcNow.ToString("u", CultureInfo.InvariantCulture) });
            File.WriteAllText(ApprovalsPath, JsonUtility.ToJson(f, true));
        }

        // ------------------------------------------------------------------ folder import (backup + confirmation in the window)

        public enum ImportAction
        {
            New,
            ReplacePlaceholder,
            ReplaceCustom,
            Identical,
            Invalid,
            NotInManifest,
        }

        public sealed class ImportItem
        {
            public string Source, File;
            public MailArtworkEntry Entry;
            public ImportAction Action;
            public readonly List<string> Notes = new List<string>();
        }

        /// <summary>Read-only plan: exact (case-sensitive) names only, size / aspect / alpha checked before anything is copied.</summary>
        public static List<ImportItem> PlanImport(string sourceFolder)
        {
            var plan = new List<ImportItem>();
            if (!Directory.Exists(sourceFolder)) return plan;
            foreach (string src in Directory.GetFiles(sourceFolder, "*.png", SearchOption.TopDirectoryOnly).OrderBy(p => p, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(src);
                var it = new ImportItem { Source = src, File = name, Entry = Find(name) };
                plan.Add(it);
                if (it.Entry == null)
                {
                    it.Action = ImportAction.NotInManifest;
                    MailArtworkEntry near = Load().entries.FirstOrDefault(e => string.Equals(e.file, name, StringComparison.OrdinalIgnoreCase));
                    it.Notes.Add(near != null ? "name differs only by case from " + near.file + " - rename it" : "not a Galactic Mail artwork name - ignored");
                    continue;
                }

                byte[] bytes = System.IO.File.ReadAllBytes(src);
                var errors = new List<string>();
                if (!TryReadPngSize(bytes, out int w, out int h)) errors.Add("not a PNG file");
                else CheckDimensions(it.Entry, w, h, errors, it.Notes);
                if (errors.Count == 0) CheckPixels(it.Entry, bytes, errors, it.Notes);
                if (errors.Count > 0)
                {
                    it.Action = ImportAction.Invalid;
                    it.Notes.InsertRange(0, errors);
                    continue;
                }

                string dest = it.Entry.AssetPath;
                if (!System.IO.File.Exists(dest)) it.Action = ImportAction.New;
                else if (MailArtBuilder.FileHash(dest) == MailArtBuilder.FileHash(src)) it.Action = ImportAction.Identical;
                else it.Action = IsPlaceholder(AssetImporter.GetAtPath(dest) as TextureImporter, MailArtBuilder.FileHash(dest))
                    ? ImportAction.ReplacePlaceholder
                    : ImportAction.ReplaceCustom;
            }

            return plan;
        }

        /// <summary>Copies the planned files: existing PNG + .meta are first copied to Backups/MailArtwork/&lt;stamp&gt;/, only the PNG
        /// bytes are replaced (the .meta and its GUID stay), then approved import settings and the catalog rebind run.
        /// ReplaceCustom items are skipped unless allowCustomReplace (a second, explicit confirmation in the window).</summary>
        public static List<string> ExecuteImport(List<ImportItem> plan, bool allowCustomReplace, out string backupDir)
        {
            var log = new List<string>();
            backupDir = Path.Combine(BackupRoot, DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture));
            var imported = new List<MailArtworkEntry>();
            foreach (ImportItem it in plan)
            {
                bool go = it.Action == ImportAction.New || it.Action == ImportAction.ReplacePlaceholder ||
                          (it.Action == ImportAction.ReplaceCustom && allowCustomReplace);
                if (!go)
                {
                    log.Add($"skip {it.File} ({it.Action})");
                    continue;
                }

                string dest = it.Entry.AssetPath;
                if (System.IO.File.Exists(dest))
                {
                    Directory.CreateDirectory(backupDir);
                    System.IO.File.Copy(dest, Path.Combine(backupDir, it.File), true);
                    if (System.IO.File.Exists(dest + ".meta")) System.IO.File.Copy(dest + ".meta", Path.Combine(backupDir, it.File + ".meta.bak"), true);
                }

                System.IO.File.Copy(it.Source, dest, true); // PNG bytes only; the .meta (GUID) is untouched
                imported.Add(it.Entry);
                log.Add($"{it.Action} {it.File}");
            }

            AssetDatabase.Refresh();
            foreach (MailArtworkEntry e in imported)
            {
                AssetDatabase.ImportAsset(e.AssetPath, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(e.AssetPath) is TextureImporter imp)
                {
                    ApplyImportSettings(e, imp);
                    imp.SaveAndReimport();
                }
            }

            if (imported.Count > 0) log.AddRange(Rebind(AssetDatabase.LoadAssetAtPath<MailCatalog>(CatalogPath)));
            return log;
        }

        // ------------------------------------------------------------------ memory estimate (ASTC block math, no guess)

        /// <summary>Android size after import (longest side capped at maxSize, aspect kept) and its ASTC byte size.</summary>
        public static long AstcBytes(int w, int h, int maxSize, int block)
        {
            ImportedSize(w, h, maxSize, out int iw, out int ih);
            return (long)Mathf.CeilToInt(iw / (float)block) * Mathf.CeilToInt(ih / (float)block) * 16L;
        }

        public static void ImportedSize(int w, int h, int maxSize, out int iw, out int ih)
        {
            float k = Mathf.Min(1f, maxSize / (float)Mathf.Max(w, h));
            iw = Mathf.Max(1, Mathf.RoundToInt(w * k));
            ih = Mathf.Max(1, Mathf.RoundToInt(h * k));
        }

        public static int BlockOf(MailArtworkEntry e) => e.androidFormat == "ASTC_4x4" ? 4 : 6;

        // ------------------------------------------------------------------ exports

        public static string Csv()
        {
            var sb = new StringBuilder("id,file,group,width,height,aspect,transparent,maxSize,androidFormat,binding,usage\n");
            string Q(object v) => "\"" + Convert.ToString(v, CultureInfo.InvariantCulture).Replace("\"", "\"\"") + "\"";
            foreach (MailArtworkEntry e in Load().entries)
            {
                sb.AppendLine(string.Join(",", new object[] { e.id, e.file, e.group, e.width, e.height, e.aspect, e.transparent ? "true" : "false", e.maxSize, e.androidFormat, e.binding, e.usage }.Select(Q)));
            }

            return sb.ToString();
        }
    }
}
