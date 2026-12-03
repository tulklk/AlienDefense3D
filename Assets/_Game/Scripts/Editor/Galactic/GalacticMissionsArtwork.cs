using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using AlienDefense.Meta;
using AlienDefense.Missions;
using AlienDefense.UI.Missions;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Official Galactic Missions artwork (Assets/_Game/Art/GalacticMissions, owner files, never written here):
    /// mapping rules by stable ids, the MissionArtworkCatalog rebind, approved import settings (importer only - PNG bytes,
    /// .meta GUIDs and references stay) and a read-only validation report. Edit mode only.</summary>
    public static class GalacticMissionsArtwork
    {
        public const string Root = "Assets/_Game/Art/GalacticMissions";
        public const string CatalogPath = "Assets/_Game/Data/Meta/Missions/MissionArtworkCatalog.asset";
        public const string ContentPath = "Assets/_Game/Data/Meta/MetaContentCatalog.asset";
        public const string ReportPath = "Docs/Missions/MissionArtworkValidationReport.md";
        public const string MappingPath = "Docs/Missions/MissionArtworkMapping.md";

        // ------------------------------------------------------------------ mapping rules (stable ids -> official file names)

        /// <summary>Exact mission id -> MissionIcons file (without T_Mission_ / .png). Campaign "perfect clear" ids are added
        /// from the real catalog (LevelCleared with Param >= 100), never from titles.</summary>
        public static readonly Dictionary<string, string> MissionIds = new Dictionary<string, string>
        {
            { "d_zombie_hunter", "ZombieHunter" }, { "d_energy_collector", "EnergyCollector" }, { "d_tower_engineer", "TowerEngineer" },
            { "d_tower_upgrader", "TowerUpgrader" }, { "d_alien_defender", "AlienDefender" }, { "d_boss_slayer", "BossHunter" },
            { "d_perfect_guardian", "PerfectDefense" }, { "d_mission_specialist", "MissionChecklist" }, { "d_event_runner", "EventMission" },
            { "d_daily_challenger", "Arena" }, { "d_gift_collector", "Gift" },
            { "w_zombie_extermination", "ZombieExtermination" }, { "w_tower_mastery", "TowerMastery" }, { "w_tower_tuning", "TowerTuning" },
            { "w_campaign_defender", "CampaignDefender" }, { "w_boss_hunter", "BossHunter" }, { "w_perfect_defense", "PerfectDefense" },
            { "w_energy_specialist", "EnergySpecialist" }, { "w_base_development", "BaseDevelopment" }, { "w_event_veteran", "EventMission" },
            { "w_boss_hunt", "BossDefeated" }, { "w_survivor", "AlienDefender" },
            { "c_l1_clear", "FirstContact" },
            { "e_battles", "EventMission" }, { "e_zombies", "ZombieExtermination" }, { "e_survival_10", "AlienDefender" },
            { "e_survival_25", "AlienDefender" }, { "e_boss", "BossDefeated" }, { "e_daily", "Arena" },
        };

        public static readonly Dictionary<MissionObjective, string> Objectives = new Dictionary<MissionObjective, string>
        {
            { MissionObjective.ZombiesDefeated, "ZombieHunter" }, { MissionObjective.BossesDefeated, "BossHunter" },
            { MissionObjective.EnergyCollected, "EnergyCollector" }, { MissionObjective.TowersBuilt, "TowerEngineer" },
            { MissionObjective.TowersUpgraded, "TowerUpgrader" }, { MissionObjective.LevelsWon, "AlienDefender" },
            { MissionObjective.HighHpWins, "PerfectDefense" }, { MissionObjective.PerfectClears, "PerfectClear" },
            { MissionObjective.LevelBossDefeated, "BossDefeated" }, { MissionObjective.LevelTowerStrategy, "TowerStrategy" },
            { MissionObjective.EventBattlesCompleted, "EventMission" }, { MissionObjective.BossHuntsWon, "BossDefeated" },
            { MissionObjective.DailyChallengesWon, "Arena" }, { MissionObjective.SurvivalWavesReached, "AlienDefender" },
            { MissionObjective.LevelCleared, "FirstContact" }, { MissionObjective.CampaignLevelsCleared, "CampaignDefender" },
            { MissionObjective.PlayerLevelReached, "Ranking" }, { MissionObjective.CombatPowerReached, "Arena" },
            { MissionObjective.ResearchLevels, "Research" }, { MissionObjective.BaseBuildingsCompleted, "BaseCommander" },
            { MissionObjective.EquipmentUpgrades, "UFOEngineer" }, { MissionObjective.DailyMissionsCompleted, "MissionChecklist" },
            { MissionObjective.FriendsMade, "Social" }, { MissionObjective.GiftsSent, "Gift" }, { MissionObjective.GiftsClaimed, "Gift" },
        };

        /// <summary>Old MissionIcon values (rail / toast / reward callers) -> official art.</summary>
        public static readonly Dictionary<MissionIcon, string> LegacyIcons = new Dictionary<MissionIcon, string>
        {
            { MissionIcon.Zombie, "ZombieHunter" }, { MissionIcon.Energy, "EnergyCollector" }, { MissionIcon.TowerBuild, "TowerEngineer" },
            { MissionIcon.TowerUpgrade, "TowerUpgrader" }, { MissionIcon.Victory, "AlienDefender" }, { MissionIcon.Boss, "BossHunter" },
            { MissionIcon.Shield, "PerfectDefense" }, { MissionIcon.Checklist, "MissionChecklist" }, { MissionIcon.Research, "Research" },
            { MissionIcon.Base, "BaseCommander" }, { MissionIcon.Equipment, "UFOEngineer" }, { MissionIcon.Campaign, "CampaignDefender" },
            { MissionIcon.Trophy, "Ranking" }, { MissionIcon.Star, "EventMission" },
        };

        public const string FallbackIcon = "MissionChecklist";

        /// <summary>Honor group id (MissionService.GetAchievementGroups) -> badge / emblem base name.</summary>
        public static readonly Dictionary<string, string> HonorGroups = new Dictionary<string, string>
        {
            { "a_first_victory", "FirstVictory" }, { "zombie_exterminator", "ZombieExterminator" }, { "master_builder", "MasterBuilder" },
            { "perfect_commander", "PerfectCommander" }, { "boss_destroyer", "BossDestroyer" }, { "galactic_collector", "GalacticCollector" },
            { "ufo_engineer", "UFOEngineer" }, { "alien_scientist", "AlienScientist" }, { "base_commander", "BaseCommander" },
            { "earth_defender", "EarthDefender" }, { "elite_commander", "EliteCommander" }, { "galactic_warrior", "GalacticWarrior" },
            { "social_commander", "SocialCommander" }, { "generous_commander", "GenerousCommander" },
        };

        /// <summary>The game's tiers (MissionTier). The art also has an Epic variant: the game has no Epic tier, so it stays unused.</summary>
        public static readonly string[] SupportedTiers = { "Locked", "Bronze", "Silver", "Gold", "Legendary" };

        public static string IconPath(string name) => Root + "/MissionIcons/T_Mission_" + name + ".png";
        public static string BadgePath(string honor, string tier) => Root + "/HonorBadges/T_Honor_" + honor + "_" + tier + ".png";
        public static string EmblemPath(string honor) => Root + "/HonorEmblems/T_HonorEmblem_" + honor + ".png";
        public static string FramePath(string tier) => Root + "/HonorFrames/T_HonorFrame_" + tier + ".png";
        public static string ChestPath(string state) => Root + "/RewardChests/T_MissionChest_" + state + ".png";
        public static string StatusPath(string state) => Root + "/StatusIcons/T_MissionStatus_" + state + ".png";
        private static Sprite S(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        // ------------------------------------------------------------------ menus

        [MenuItem("AlienDefense/UI/Galactic Missions/Rebind Official Artwork", false, 40)]
        private static void RebindMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[MissionArt] exit Play mode first");
                return;
            }

            int imp = ApplyImportSettings();
            Debug.Log("[MissionArt] import settings changed on " + imp + " file(s)\n" + Rebind());
            Debug.Log(GalacticMissionsPremium.ApplyToScene(true));
            Debug.Log(WriteReports());
        }

        [MenuItem("AlienDefense/UI/Galactic Missions/Validate Official Artwork", false, 41)]
        private static void ValidateMenu() => Debug.Log(WriteReports());

        // ------------------------------------------------------------------ import settings

        /// <summary>Approved importer settings for the official art only (never other folders). Returns files changed.</summary>
        public static int ApplyImportSettings()
        {
            int changed = 0;
            foreach (string path in OfficialPngs())
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter imp) || ImportChanges(imp).Count == 0) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                var ts = new TextureImporterSettings();
                imp.ReadTextureSettings(ts);
                ts.spriteMeshType = SpriteMeshType.FullRect;
                ts.spriteGenerateFallbackPhysicsShape = false;
                imp.SetTextureSettings(ts);
                imp.mipmapEnabled = false;
                imp.sRGBTexture = true;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = true;
                imp.isReadable = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.anisoLevel = 1;
                imp.maxTextureSize = 256;
                TextureImporterPlatformSettings a = imp.GetPlatformTextureSettings("Android");
                a.overridden = true;
                a.maxTextureSize = 256;
                a.format = TextureImporterFormat.ASTC_4x4; // thin badge rims + soft alpha edges: 4x4 keeps them clean
                a.compressionQuality = 100;
                imp.SetPlatformTextureSettings(a);
                imp.SaveAndReimport();
                changed++;
            }

            return changed;
        }

        public static List<string> ImportChanges(TextureImporter imp)
        {
            var c = new List<string>();
            void D(string n, object cur, object want)
            {
                if (!Equals(cur, want)) c.Add($"{n}: {cur} -> {want}");
            }

            var ts = new TextureImporterSettings();
            imp.ReadTextureSettings(ts);
            D("Texture Type", imp.textureType, TextureImporterType.Sprite);
            D("Sprite Mode", imp.spriteImportMode, SpriteImportMode.Single);
            D("Mesh Type", ts.spriteMeshType, SpriteMeshType.FullRect);
            D("Physics Shape", ts.spriteGenerateFallbackPhysicsShape, false);
            D("Mip Maps", imp.mipmapEnabled, false);
            D("sRGB", imp.sRGBTexture, true);
            D("Alpha Source", imp.alphaSource, TextureImporterAlphaSource.FromInput);
            D("Alpha Is Transparency", imp.alphaIsTransparency, true);
            D("Read/Write", imp.isReadable, false);
            D("Wrap", imp.wrapMode, TextureWrapMode.Clamp);
            D("Filter", imp.filterMode, FilterMode.Bilinear);
            D("Aniso", imp.anisoLevel, 1);
            D("Max Size", imp.maxTextureSize, 256);
            TextureImporterPlatformSettings a = imp.GetPlatformTextureSettings("Android");
            D("Android override", a.overridden, true);
            D("Android Max Size", a.maxTextureSize, 256);
            D("Android Format", a.format, TextureImporterFormat.ASTC_4x4);
            return c;
        }

        public static IEnumerable<string> OfficialPngs() =>
            Directory.Exists(Root)
                ? Directory.GetFiles(Root, "*.png", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal)
                : Enumerable.Empty<string>();

        // ------------------------------------------------------------------ catalog rebind

        public static MissionCatalog RealMissions() => AssetDatabase.LoadAssetAtPath<MetaContentCatalog>(ContentPath)?.Missions;

        /// <summary>Exact id table: the fixed rules above + campaign perfect clears read from the real catalog.</summary>
        public static Dictionary<string, string> EffectiveMissionIds(MissionCatalog missions)
        {
            var ids = new Dictionary<string, string>(MissionIds);
            if (missions != null)
            {
                foreach (MissionDefinition d in missions.Missions)
                {
                    if (d != null && d.Category == MissionCategory.Campaign && d.Objective == MissionObjective.LevelCleared && d.Param >= 100) ids[d.Id] = "PerfectClear";
                }
            }

            return ids;
        }

        public static string Rebind()
        {
            var log = new List<string>();
            var catalog = AssetDatabase.LoadAssetAtPath<MissionArtworkCatalog>(CatalogPath);
            if (catalog == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
                catalog = ScriptableObject.CreateInstance<MissionArtworkCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
                log.Add("created " + CatalogPath);
            }

            var so = new SerializedObject(catalog);
            Dictionary<string, string> ids = EffectiveMissionIds(RealMissions());
            Fill(so.FindProperty("_missionIcons"), ids.OrderBy(k => k.Key, StringComparer.Ordinal).ToList(), (el, kv) =>
            {
                el.FindPropertyRelative("MissionId").stringValue = kv.Key;
                el.FindPropertyRelative("Icon").objectReferenceValue = S(IconPath(kv.Value));
            });
            Fill(so.FindProperty("_objectiveIcons"), Objectives.ToList(), (el, kv) =>
            {
                el.FindPropertyRelative("Objective").intValue = (int)kv.Key;
                el.FindPropertyRelative("Icon").objectReferenceValue = S(IconPath(kv.Value));
            });
            Fill(so.FindProperty("_legacyIcons"), LegacyIcons.ToList(), (el, kv) =>
            {
                el.FindPropertyRelative("Icon").intValue = (int)kv.Key;
                el.FindPropertyRelative("Sprite").objectReferenceValue = S(IconPath(kv.Value));
            });
            so.FindProperty("_fallbackIcon").objectReferenceValue = S(IconPath(FallbackIcon));
            Fill(so.FindProperty("_honors"), HonorGroups.ToList(), (el, kv) =>
            {
                el.FindPropertyRelative("Group").stringValue = kv.Key;
                foreach (string tier in SupportedTiers) el.FindPropertyRelative(tier).objectReferenceValue = S(BadgePath(kv.Value, tier));
                el.FindPropertyRelative("Emblem").objectReferenceValue = S(EmblemPath(kv.Value));
            });
            so.FindProperty("_secretBadge").objectReferenceValue = S(BadgePath("SecretHonor", "Locked"));
            SerializedProperty frames = so.FindProperty("_frames");
            frames.arraySize = SupportedTiers.Length;
            for (int i = 0; i < SupportedTiers.Length; i++) frames.GetArrayElementAtIndex(i).objectReferenceValue = S(FramePath(SupportedTiers[i]));
            so.FindProperty("_chestLocked").objectReferenceValue = S(ChestPath("Locked"));
            so.FindProperty("_chestClaimable").objectReferenceValue = S(ChestPath("Claimable"));
            so.FindProperty("_chestClaimed").objectReferenceValue = S(ChestPath("Claimed"));
            so.FindProperty("_statusCompleted").objectReferenceValue = S(StatusPath("Completed"));
            so.FindProperty("_statusLocked").objectReferenceValue = S(StatusPath("Locked"));
            so.FindProperty("_statusNotification").objectReferenceValue = S(StatusPath("Notification"));
            so.FindProperty("_statusNext").objectReferenceValue = S(StatusPath("Next"));
            bool dirty = so.ApplyModifiedPropertiesWithoutUndo();
            if (dirty)
            {
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
            }

            log.Add($"MissionArtworkCatalog: {ids.Count} mission ids, {Objectives.Count} objectives, {LegacyIcons.Count} icon types, {HonorGroups.Count} honor groups x {SupportedTiers.Length} tiers" + (dirty ? " (updated)" : " (unchanged)"));
            return string.Join("\n", log);
        }

        private static void Fill<T>(SerializedProperty list, List<T> rows, Action<SerializedProperty, T> write)
        {
            list.arraySize = rows.Count;
            for (int i = 0; i < rows.Count; i++) write(list.GetArrayElementAtIndex(i), rows[i]);
        }

        // ------------------------------------------------------------------ validation (read-only)

        public sealed class Report
        {
            public int Pngs, NotSprite, ImportIssues;
            public readonly List<string> Errors = new List<string>();
            public readonly List<string> Warnings = new List<string>();
            public readonly List<(string id, string category, string title, string file, string rule)> Missions = new List<(string, string, string, string, string)>();
            public readonly HashSet<string> Used = new HashSet<string>(StringComparer.Ordinal);
        }

        public static Report Validate()
        {
            var r = new Report();
            var catalog = AssetDatabase.LoadAssetAtPath<MissionArtworkCatalog>(CatalogPath);
            MissionCatalog missions = RealMissions();
            foreach (string p in OfficialPngs())
            {
                r.Pngs++;
                if (!(AssetImporter.GetAtPath(p) is TextureImporter imp)) { r.Errors.Add(p + ": not imported"); continue; }
                if (imp.textureType != TextureImporterType.Sprite) r.NotSprite++;
                List<string> c = ImportChanges(imp);
                if (c.Count > 0) { r.ImportIssues++; r.Warnings.Add(Path.GetFileName(p) + ": " + string.Join("; ", c)); }
            }

            if (catalog == null)
            {
                r.Errors.Add("MissionArtworkCatalog missing - run Rebind Official Artwork");
                return r;
            }

            if (missions == null)
            {
                r.Errors.Add("MissionCatalog not found");
                return r;
            }

            var catalogIds = new HashSet<string>(missions.Missions.Where(d => d != null).Select(d => d.Id));
            foreach (string id in EffectiveMissionIds(missions).Keys.Where(id => !catalogIds.Contains(id))) r.Errors.Add("mapping for unknown mission id " + id);
            foreach (MissionDefinition d in missions.Missions)
            {
                if (d == null || d.Category == MissionCategory.Achievement) continue;
                Sprite s = catalog.ResolveMissionIcon(d, out MissionArtworkCatalog.IconRule rule);
                string path = s != null ? AssetDatabase.GetAssetPath(s) : null;
                if (s == null) r.Errors.Add(d.Id + ": no icon");
                else if (!path.StartsWith(Root + "/", StringComparison.Ordinal)) r.Errors.Add(d.Id + ": not official art " + path);
                if (rule == MissionArtworkCatalog.IconRule.Fallback) r.Warnings.Add(d.Id + ": generic fallback icon");
                if (path != null) r.Used.Add(path);
                r.Missions.Add((d.Id, d.Category.ToString(), d.Title, path != null ? Path.GetFileName(path) : "-", rule.ToString()));
            }

            var groups = missions.Missions.Where(d => d != null && d.Category == MissionCategory.Achievement)
                .Select(d => string.IsNullOrEmpty(d.Group) ? d.Id : d.Group).Distinct().ToList();
            foreach (string g in groups)
            {
                if (!catalog.TryGetHonor(g, out MissionArtworkCatalog.HonorBadgeSet set))
                {
                    bool secret = missions.Missions.Any(d => d != null && (d.Group == g || d.Id == g) && d.Secret);
                    if (secret) r.Warnings.Add(g + ": secret honor - hidden = SecretHonor badge, revealed = official frame + legacy emblem (FALLBACK, no official badge for this honor)");
                    else r.Errors.Add(g + ": no badge set");
                    continue;
                }

                foreach (MissionTier t in new[] { MissionTier.None, MissionTier.Bronze, MissionTier.Silver, MissionTier.Gold, MissionTier.Legendary })
                {
                    Sprite b = catalog.ResolveBadge(g, t, false);
                    if (b == null) r.Errors.Add($"{g} {t}: badge missing");
                    else r.Used.Add(AssetDatabase.GetAssetPath(b));
                }

                if (set.Emblem != null) r.Used.Add(AssetDatabase.GetAssetPath(set.Emblem));
            }

            foreach (string k in HonorGroups.Keys.Where(k => !groups.Contains(k))) r.Errors.Add("mapping for unknown honor group " + k);
            foreach (Sprite s in new[] { catalog.ResolveBadge("x", MissionTier.None, true), catalog.ChestLocked, catalog.ChestClaimable, catalog.ChestClaimed,
                         catalog.StatusCompleted, catalog.StatusLocked, catalog.StatusNotification, catalog.StatusNext, catalog.FallbackIcon })
            {
                if (s == null) r.Errors.Add("a chest / status / secret / fallback slot is empty");
                else r.Used.Add(AssetDatabase.GetAssetPath(s));
            }

            for (int i = 0; i < SupportedTiers.Length; i++)
            {
                Sprite f = catalog.ResolveFrame((MissionTier)i);
                if (f != null) r.Used.Add(AssetDatabase.GetAssetPath(f));
            }

            foreach (MissionIcon icon in Enum.GetValues(typeof(MissionIcon)))
            {
                Sprite s = catalog.ResolveLegacy(icon);
                if (s == null) r.Errors.Add("icon type " + icon + " unmapped");
                else r.Used.Add(AssetDatabase.GetAssetPath(s));
            }

            return r;
        }

        public static string Sha256(string path)
        {
            using (SHA256 sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", string.Empty).ToLowerInvariant();
        }

        public static string WriteReports()
        {
            Report r = Validate();
            List<string> all = OfficialPngs().ToList();
            List<string> unused = all.Where(p => !r.Used.Contains(p)).ToList();
            var sb = new StringBuilder();
            sb.AppendLine("# Galactic Missions - official artwork validation");
            sb.AppendLine();
            sb.AppendLine($"Generated {DateTime.Now:yyyy-MM-dd HH:mm} by AlienDefense > UI > Galactic Missions > Validate Official Artwork (read-only).");
            sb.AppendLine();
            sb.AppendLine("| Official PNGs | Not Sprite | Import deviations | Bound (used at runtime) | Unused alternatives | Errors | Warnings |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            sb.AppendLine($"| {r.Pngs} | {r.NotSprite} | {r.ImportIssues} | {r.Used.Count} | {unused.Count} | {r.Errors.Count} | {r.Warnings.Count} |");
            sb.AppendLine();
            sb.AppendLine("## Errors");
            sb.AppendLine();
            foreach (string e in r.Errors.DefaultIfEmpty("none")) sb.AppendLine("- " + e);
            sb.AppendLine();
            sb.AppendLine("## Warnings");
            sb.AppendLine();
            foreach (string e in r.Warnings.DefaultIfEmpty("none")) sb.AppendLine("- " + e);
            sb.AppendLine();
            sb.AppendLine("## UNUSED ALTERNATIVE (kept, not referenced at runtime)");
            sb.AppendLine();
            foreach (string p in unused) sb.AppendLine("- `" + p.Substring(Root.Length + 1) + "`");
            File.WriteAllText(ReportPath, sb.ToString());

            var m = new StringBuilder();
            m.AppendLine("# Galactic Missions - artwork mapping (generated)");
            m.AppendLine();
            m.AppendLine("Resolution: exact mission id -> objective type -> legacy icon type -> generic fallback (`T_Mission_" + FallbackIcon + "`). Generated from the real MissionCatalog by Validate Official Artwork.");
            m.AppendLine();
            m.AppendLine("## Missions");
            m.AppendLine();
            m.AppendLine("| Mission id | Category | Title (catalog) | Official icon | Rule |");
            m.AppendLine("|---|---|---|---|---|");
            foreach (var x in r.Missions) m.AppendLine($"| `{x.id}` | {x.category} | {x.title} | `{x.file}` | {x.rule} |");
            m.AppendLine();
            m.AppendLine("## Honors (complete badges; the game tiers are Bronze / Silver / Gold / Legendary, not earned = Locked)");
            m.AppendLine();
            m.AppendLine("| Honor group | Badge set | Emblem (toasts) |");
            m.AppendLine("|---|---|---|");
            foreach (var kv in HonorGroups) m.AppendLine($"| `{kv.Key}` | `T_Honor_{kv.Value}_{{Locked,Bronze,Silver,Gold,Legendary}}` | `T_HonorEmblem_{kv.Value}` |");
            m.AppendLine("| `a_atlantis_conqueror` (secret) | hidden: `T_Honor_SecretHonor_Locked`; revealed: official `T_HonorFrame_*` + legacy `Emb_AtlantisConqueror` (FALLBACK) | legacy |");
            m.AppendLine();
            m.AppendLine("## Reward track / status");
            m.AppendLine();
            m.AppendLine("| State | Art |");
            m.AppendLine("|---|---|");
            m.AppendLine("| Milestone locked (points not reached) | `T_MissionChest_Locked` |");
            m.AppendLine("| Milestone claimable (MissionService: ReadyToClaim) | `T_MissionChest_Claimable` + existing glow / wobble |");
            m.AppendLine("| Milestone claimed (committed) | `T_MissionChest_Claimed` + `T_MissionStatus_Completed` tick |");
            m.AppendLine("| Mission card claimed (committed) | `T_MissionStatus_Completed` on the icon |");
            m.AppendLine("| Mission card locked | `T_MissionStatus_Locked` |");
            m.AppendLine("| Honor tile tier claimable | `T_MissionStatus_Notification` |");
            m.AppendLine("| Chapter expand / collapse arrow | `T_MissionStatus_Next` (rotated when expanded) |");
            File.WriteAllText(MappingPath, m.ToString());
            return $"[MissionArt] {r.Pngs} PNGs, {r.Used.Count} bound, {unused.Count} unused alternatives, {r.ImportIssues} import deviations, {r.Errors.Count} errors, {r.Warnings.Count} warnings -> {ReportPath}, {MappingPath}";
        }
    }
}
