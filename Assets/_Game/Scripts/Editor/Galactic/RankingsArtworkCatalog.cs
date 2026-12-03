using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Single source for the owner's Galactic Rankings artwork: what every PNG means, where it is bound (or why it
    /// is kept as an unused alternative), and a validator that writes the mapping + validation reports. Editor only; the
    /// runtime only holds the serialized Sprite references the builder (menu 3h) writes - no AssetDatabase at runtime.</summary>
    public static class RankingsArtworkCatalog
    {
        public const string Root = GalacticRankingsPremium.ArtRoot;
        public const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        public const string HashBaseline = "Docs/Rankings/RankingsArtworkHashes.txt";
        public const string MappingDoc = "Docs/Rankings/RankingsArtworkMapping.md";
        public const string ValidationDoc = "Docs/Rankings/RankingsArtworkValidationReport.md";

        public enum Status
        {
            Bound,
            UnusedAlternative,
            Missing,
        }

        public sealed class Entry
        {
            public string File;     // relative to Root
            public string Meaning;
            public string Usage;    // where it is bound, or why it is not
            public string Key;      // mapping key
            public string Fallback;
            public Status Status;
            public string Path => Root + "/" + File;
        }

        private static Entry B(string file, string meaning, string usage, string key, string fallback) =>
            new Entry { File = file, Meaning = meaning, Usage = usage, Key = key, Fallback = fallback, Status = Status.Bound };

        private static Entry U(string file, string meaning, string why) =>
            new Entry { File = file, Meaning = meaning, Usage = why, Key = "-", Fallback = "-", Status = Status.UnusedAlternative };

        private static Entry M(string file, string meaning) =>
            new Entry { File = file, Meaning = meaning, Usage = "Not in the project (the pack README lists it; optional, not needed by the tab design)", Key = "-", Fallback = "TMP tab labels", Status = Status.Missing };

        public static readonly Entry[] Entries =
        {
            // season rank badges: index = (int)SeasonRankTier, Bronze = 1 ... CosmicLegend = 7 (never by file order or colour)
            B("RankBadges/T_Ranking_Bronze.png", "Bronze shield with star", "Season carousel card, Rank Detail, Rank promotion popup", "SeasonRankTier.Bronze (1)", "Tier_1 (procedural)"),
            B("RankBadges/T_Ranking_Silver.png", "Silver shield with chevrons", "Season carousel card, Rank Detail, Rank promotion popup", "SeasonRankTier.Silver (2)", "Tier_2"),
            B("RankBadges/T_Ranking_Gold.png", "Gold winged shield with star", "Season carousel card, Rank Detail, Rank promotion popup", "SeasonRankTier.Gold (3)", "Tier_3"),
            B("RankBadges/T_Ranking_Platinum.png", "Cyan shield with chevrons", "Season carousel card, Rank Detail, Rank promotion popup", "SeasonRankTier.Platinum (4)", "Tier_4"),
            B("RankBadges/T_Ranking_Diamond.png", "Blue diamond", "Season carousel card, Rank Detail, Rank promotion popup", "SeasonRankTier.Diamond (5)", "Tier_5"),
            B("RankBadges/T_Ranking_GalacticElite.png", "Purple winged UFO badge", "Season carousel card, Rank Detail, Rank promotion popup", "SeasonRankTier.GalacticElite (6)", "Tier_6"),
            B("RankBadges/T_Ranking_CosmicLegend.png", "Green alien with crown + gold wings", "Season carousel card, Rank Detail, Rank promotion popup", "SeasonRankTier.CosmicLegend (7)", "Tier_7"),

            // podiums: by real board place (slot 0 = 1st), never by rank tier
            B("Podiums/T_Ranking_Podium_Gold.png", "Gold podium, numeral 1, crown + wings baked", "Personal + Global Top 3, centre place", "podium place 1", "light rank card only"),
            B("Podiums/T_Ranking_Podium_Silver.png", "Silver podium, numeral 2", "Personal + Global Top 3, left place", "podium place 2", "light rank card only"),
            B("Podiums/T_Ranking_Podium_Bronze.png", "Bronze podium, numeral 3", "Personal + Global Top 3, right place", "podium place 3", "light rank card only"),

            // medals: real place 1 / 2 / 3 only; 4+ keep the TMP number
            B("Medals/T_Ranking_Medal_Gold.png", "Gold medal, numeral 1", "List rows rank 1 (Personal / Global / social boards), sticky bar when the player is #1", "board place 1", "Gal_Medal_Gold"),
            B("Medals/T_Ranking_Medal_Silver.png", "Silver medal, numeral 2", "List rows rank 2, sticky bar when the player is #2", "board place 2", "Gal_Medal_Silver"),
            B("Medals/T_Ranking_Medal_Bronze.png", "Bronze medal, numeral 3", "List rows rank 3, sticky bar when the player is #3", "board place 3", "Gal_Medal_Bronze"),

            B("CommonIcons/T_Ranking_Trophy.png", "Golden trophy, transparent", "Rankings header icon + MainMenu Ranks shortcut", "rankings.trophy", "Missions trophy -> Gal_Trophy"),
            B("CommonIcons/T_Ranking_Leaderboard.png", "Blue ranking chart", "Personal \"YOUR LEVEL RECORDS\" heading", "personal.records.heading", "no icon"),
            B("CommonIcons/T_Ranking_PerfectClear.png", "Blue shield with check", "Personal record row badge for a real Perfect Clear (100 % base HP)", "record.perfectclear", "Ic_Perfect"),
            U("CommonIcons/T_Ranking_Crown.png", "Golden crown", "Not used: the gold podium art already carries a crown (README: never overlay a duplicate crown)"),
            B("CommonIcons/T_Ranking_Players.png", "Players group", "Commander Profile header icon (V4)", "profile.header", "trophy"),
            B("CommonIcons/T_Ranking_SeasonCalendar.png", "Small season calendar", "Commander Profile Season Rank card when no season runs / no rank is held (neutral, never a rank badge)", "profile.season.neutral", "none"),
            B("CommonIcons/T_Ranking_Star.png", "Golden star", "Commander Profile Honors statistic card", "profile.stat.honors", "none"),

            B("Season/T_Ranking_SeasonEmblem.png", "Purple season emblem (not an earned rank)", "Season hero: Coming Soon / Active / Closing / Finalizing / Archived / Offline / Unavailable", "season.hero.default", "previous hero emblem"),
            B("Season/T_Ranking_ComingSoonCalendar.png", "Calendar with planet ring", "Season hero when the real state is Upcoming (schedule known)", "season.hero.upcoming", "season emblem"),
            B("Season/T_Ranking_EmptyUFO.png", "Cartoon UFO", "Personal 'no records yet' state + Global online board with no verified score", "empty.board", "Gal_Offline / previous icon"),

            B("StatusIcons/T_Ranking_Help.png", "Purple ? button", "Rankings Help button (replaces the kit button + TMP ?)", "header.help", "Kit_Button_Purple + ?"),
            B("StatusIcons/T_Ranking_Alert.png", "Red alert", "Global network card for real errors / offline; Season hero status Offline / Unavailable; profile sync problem", "status.alert", "Gal_Offline / dot"),
            B("StatusIcons/T_Ranking_Countdown.png", "Hourglass", "Season hero status for Upcoming / Closing / Finalizing; profile visibility pending sync (real pending flag only)", "status.countdown", "coloured dot"),
            B("StatusIcons/T_Ranking_Completed.png", "Green check", "Rank Detail state: reached / current tier; profile: chosen PUBLIC / PRIVATE option and server-confirmed sync", "detail.state.reached", "text only"),
            B("StatusIcons/T_Ranking_Locked.png", "Padlock", "Rank Detail state: tier above the player's real standing", "detail.state.locked", "text only"),
            B("StatusIcons/T_Ranking_NotEarned.png", "Minus", "Rank Detail state: no standing yet (no active season)", "detail.state.notearned", "text only"),
            B("StatusIcons/T_Ranking_Information.png", "Info i", "How Ranking Works header icon, Level Record provenance strip, Commander Profile sync strip (informational state)", "info", "none"),
            U("StatusIcons/T_Ranking_Refresh.png", "Refresh arrows", "Not used: Rankings has no refresh action (removed 2026-11-27; boards load on open / tab) - no fake button"),
            U("StatusIcons/T_Ranking_Next.png", "Next chevron", "Not used: the rank carousel is swipe + tap; no arrow controls exist"),
            U("StatusIcons/T_Ranking_Previous.png", "Previous chevron", "Not used: the rank carousel is swipe + tap; no arrow controls exist"),
            U("StatusIcons/T_Ranking_Expand.png", "Down chevron", "Not used: no expandable section; not used for rank movement (no rank history data)"),
            U("StatusIcons/T_Ranking_Collapse.png", "Up chevron", "Not used: no collapsible section; not used for rank movement (no rank history data)"),

            B("AvatarFrames/T_Ranking_Frame_Default.png", "Cyan frame", "Ranking-only plate behind the player portrait in the sticky 'your rank' bar (not a cosmetic, not tied to a tier)", "sticky.portrait.frame", "T_Prof_AvatarFrame"),
            U("AvatarFrames/T_Ranking_Frame_Elite.png", "Gold frame with purple wings + star", "Not used: its opening (114x94 of 256) would cover the alien's head on square portraits, and its wings would double the gold podium wings; purple wings could also read as the Galactic Elite rank"),
            U("AvatarFrames/T_Ranking_Frame_Gold.png", "Gold frame with crown", "Not used: the gold podium already carries a crown (no duplicate crown); a crown frame elsewhere could read as an owned premium cosmetic"),
            U("AvatarFrames/T_Ranking_Frame_Purple.png", "Purple frame", "Not used: no ranking meaning distinct from the cosmetic frames (social boards show the player's real equipped frame)"),

            M("TabIcons/T_Ranking_Tab_Personal.png", "Personal tab icon"),
            M("TabIcons/T_Ranking_Tab_Global.png", "Global tab icon"),
            M("TabIcons/T_Ranking_Tab_Season.png", "Season tab icon"),
        };

        public static IEnumerable<Entry> Bound => Entries.Where(e => e.Status == Status.Bound);

        // ------------------------------------------------------------------ checks

        public static string Sha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = System.IO.File.OpenRead(path))
            {
                return string.Concat(sha.ComputeHash(fs).Select(b => b.ToString("x2")));
            }
        }

        public static string Guid(string path) => AssetDatabase.AssetPathToGUID(path);

        /// <summary>Baseline: path -> (sha256, guid), from Docs/Rankings/RankingsArtworkHashes.txt.</summary>
        public static Dictionary<string, (string hash, string guid)> Baseline()
        {
            var map = new Dictionary<string, (string, string)>();
            if (!System.IO.File.Exists(HashBaseline)) return map;
            foreach (string line in System.IO.File.ReadAllLines(HashBaseline))
            {
                if (line.StartsWith("#") || string.IsNullOrWhiteSpace(line)) continue;
                string[] p = line.Split(' ');
                if (p.Length >= 3) map[p[2]] = (p[0], p[1]);
            }

            return map;
        }

        /// <summary>How many serialized references to the asset's GUID the MainMenu scene holds.</summary>
        public static int SceneReferences(string sceneText, string guid) => string.IsNullOrEmpty(guid) ? 0 : CountOf(sceneText, "guid: " + guid);

        private static int CountOf(string text, string token)
        {
            int n = 0, i = 0;
            while ((i = text.IndexOf(token, i, StringComparison.Ordinal)) >= 0)
            {
                n++;
                i += token.Length;
            }

            return n;
        }

        public static bool ImporterOk(string path, out string why)
        {
            why = null;
            if (!(AssetImporter.GetAtPath(path) is TextureImporter imp))
            {
                why = "no TextureImporter";
                return false;
            }

            var ts = new TextureImporterSettings();
            imp.ReadTextureSettings(ts);
            TextureImporterPlatformSettings a = imp.GetPlatformTextureSettings("Android");
            var bad = new List<string>();
            if (imp.textureType != TextureImporterType.Sprite) bad.Add("type");
            if (imp.spriteImportMode != SpriteImportMode.Single) bad.Add("mode");
            if (ts.spriteMeshType != SpriteMeshType.FullRect) bad.Add("mesh");
            if (ts.spriteGenerateFallbackPhysicsShape) bad.Add("physics");
            if (!imp.alphaIsTransparency) bad.Add("alpha");
            if (imp.mipmapEnabled) bad.Add("mips");
            if (!imp.sRGBTexture) bad.Add("sRGB");
            if (imp.isReadable) bad.Add("read/write");
            if (imp.wrapMode != TextureWrapMode.Clamp) bad.Add("wrap");
            if (imp.filterMode != FilterMode.Bilinear) bad.Add("filter");
            if (!a.overridden || a.format != TextureImporterFormat.ASTC_4x4) bad.Add("android");
            why = string.Join(",", bad);
            return bad.Count == 0;
        }

        // ------------------------------------------------------------------ report

        [MenuItem("AlienDefense/UI/Galactic Rankings/Validate Official Artwork", false, 40)]
        private static void Menu()
        {
            string r = Validate(true);
            Debug.Log("[RankingsArtwork] " + r);
        }

        /// <summary>Writes the mapping + validation reports. Read-only on assets (PNG bytes, .meta and the scene are never written).</summary>
        public static string Validate(bool writeDocs)
        {
            string scene = System.IO.File.Exists(ScenePath) ? System.IO.File.ReadAllText(ScenePath) : string.Empty;
            Dictionary<string, (string hash, string guid)> baseline = Baseline();
            var map = new StringBuilder();
            var val = new StringBuilder();
            int pngs = 0, bound = 0, boundRefOk = 0, unused = 0, missing = 0, hashOk = 0, guidOk = 0, importOk = 0;
            var problems = new List<string>();
            var onDisk = Directory.Exists(Root) ? Directory.GetFiles(Root, "*.png", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).ToList() : new List<string>();

            map.AppendLine("# Galactic Rankings - official artwork mapping (generated)");
            map.AppendLine();
            map.AppendLine("**Source:** `RankingsArtworkCatalog` (menu `AlienDefense > UI > Galactic Rankings > Validate Official Artwork`). Bindings are written by `AlienDefense > Galactic > 3h`.");
            map.AppendLine();
            map.AppendLine("| File | Size | GUID | Meaning | Usage / binding | Mapping key | Fallback | Status | Scene refs |");
            map.AppendLine("|---|---|---|---|---|---|---|---|---|");

            foreach (Entry e in Entries)
            {
                bool exists = System.IO.File.Exists(e.Path);
                string guid = exists ? Guid(e.Path) : "-";
                string size = "-";
                int refs = exists ? SceneReferences(scene, guid) : 0;
                if (exists)
                {
                    pngs++;
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(e.Path);
                    if (AssetImporter.GetAtPath(e.Path) is TextureImporter ti)
                    {
                        ti.GetSourceTextureWidthAndHeight(out int sw, out int sh);
                        size = sw + "x" + sh;
                    }
                    else if (tex != null) size = tex.width + "x" + tex.height;

                    if (ImporterOk(e.Path, out string why)) importOk++;
                    else problems.Add($"importer {e.File}: {why}");
                    if (baseline.TryGetValue(e.Path, out var b))
                    {
                        if (Sha256(e.Path) == b.hash) hashOk++;
                        else problems.Add("PNG bytes changed: " + e.File);
                        if (guid == b.guid) guidOk++;
                        else problems.Add("GUID changed: " + e.File);
                    }
                    else problems.Add("not in the hash baseline: " + e.File);
                }

                string status = e.Status == Status.Bound ? (exists ? (refs > 0 ? "BOUND, VERIFIED (scene)" : "BOUND - NO SCENE REFERENCE") : "MISSING (fallback)")
                    : e.Status == Status.UnusedAlternative ? (exists ? "UNUSED ALTERNATIVE" : "UNUSED, MISSING") : (exists ? "PRESENT (not bound)" : "MISSING");
                if (e.Status == Status.Bound)
                {
                    bound++;
                    if (exists && refs > 0) boundRefOk++;
                    else problems.Add("bound art without a scene reference: " + e.File);
                }
                else if (e.Status == Status.UnusedAlternative)
                {
                    unused++;
                    if (refs > 0) problems.Add("unused alternative referenced by the scene: " + e.File);
                }
                else missing++;

                map.AppendLine($"| `{e.File}` | {size} | `{guid}` | {e.Meaning} | {e.Usage} | {e.Key} | {e.Fallback} | {status} | {refs} |");
            }

            foreach (string extra in onDisk.Where(p => Entries.All(e => e.Path != p))) problems.Add("PNG not in the catalog: " + extra);

            // old placeholders still referenced by the rankings panel (inactive helper objects are listed, not hidden)
            string[] oldArt = { "Gal_Trophy", "Gal_Medal_Gold", "Gal_Medal_Silver", "Gal_Medal_Bronze", "Gal_Offline", "Gal_Crown", "Ic_Perfect", "Tier_1", "T_Prof_AvatarFrame", "Gal3_ThumbRim" };
            var placeholders = new List<string>();
            foreach (string n in oldArt)
            {
                string path = AssetDatabase.FindAssets(n + " t:Sprite").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => System.IO.Path.GetFileNameWithoutExtension(p) == n);
                if (path == null) continue;
                int r = SceneReferences(scene, Guid(path));
                if (r > 0) placeholders.Add($"`{n}`: {r} reference(s) in MainMenu.unity");
            }

            val.AppendLine("# Galactic Rankings - artwork validation report (generated " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ")");
            val.AppendLine();
            val.AppendLine($"- PNG files under `{Root}`: **{pngs}** (catalog: {Entries.Length} entries, {missing} listed by the pack README but not imported).");
            val.AppendLine($"- Bound: **{bound}** ({boundRefOk} verified as referenced by `MainMenu.unity`). Unused alternatives: **{unused}**. Missing: **{missing}** (TabIcons).");
            val.AppendLine($"- PNG bytes unchanged vs baseline: **{hashOk}/{pngs}**. GUIDs unchanged: **{guidOk}/{pngs}**. Importer settings valid: **{importOk}/{pngs}**.");
            val.AppendLine();
            val.AppendLine("## Problems");
            val.AppendLine();
            if (problems.Count == 0) val.AppendLine("None.");
            foreach (string p in problems) val.AppendLine("- " + p);
            val.AppendLine();
            val.AppendLine("## Older art still referenced by MainMenu.unity");
            val.AppendLine();
            val.AppendLine("Includes inactive helper objects kept for other screens or as fallbacks (for example the podium `Medal` / `Crown` objects, switched off because the podium art carries the numeral and crown). The scan counts GUID references in the whole MainMenu scene, so some hits belong to other panels.");
            val.AppendLine();
            if (placeholders.Count == 0) val.AppendLine("None.");
            foreach (string p in placeholders) val.AppendLine("- " + p);

            if (writeDocs)
            {
                System.IO.File.WriteAllText(MappingDoc, map.ToString());
                System.IO.File.WriteAllText(ValidationDoc, val.ToString());
            }

            return $"{pngs} PNG, bound {boundRefOk}/{bound}, unused {unused}, missing {missing}, hashes {hashOk}/{pngs}, GUIDs {guidOk}/{pngs}, importer {importOk}/{pngs}, problems {problems.Count}";
        }
    }
}
