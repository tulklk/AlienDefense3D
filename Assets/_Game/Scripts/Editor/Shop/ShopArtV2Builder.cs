using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlienDefense.EditorTools.Saucers;
using AlienDefense.Shop;
using AlienDefense.UI.Shop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.Shop
{
    /// <summary>Menu 55: Shop artwork V2 - original, procedural (no Unity AI, no purchased or copied art).
    /// 1. renders 3D motif compositions (ShopMotifs on SaucerIconPainter) to transparent textures, then cartoon-styles
    ///    them (soft colour glow, dark outline): a hero illustration per ShopItemData (20), resource / refill icons and
    ///    one icon per Shop category;
    /// 2. paints new category tab backgrounds (normal / selected / pressed, 9-slice);
    /// 3. applies them: ShopItemData art (old secondary art cleared), ShopCatalog resource icons (tower-card icons keep
    ///    their identity art), the MainMenu Shop category bar and the VIP panel avatar. Old art files are NOT deleted;
    ///    their paths are listed in Docs/Shop/Review/ShopArt_V1_paths.txt for rollback;
    /// 4. writes contact sheets to Docs/Shop/Review.
    /// Prices, rewards, limits and every gameplay value are untouched.</summary>
    public static class ShopArtV2Builder
    {
        public const string Root = "Assets/_Game/Art/UI/ShopV2";
        public const string IconDir = Root + "/Icons";
        public const string NavDir = Root + "/Nav";
        public const string HeroDir = Root + "/Heroes";
        public const string ReviewDir = "Docs/Shop/Review";
        private const string DataDir = "Assets/_Game/Data/Shop";
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string VipPrefab = "Assets/_Game/Prefabs/UI/Shop/ShopVIPPanel.prefab";

        private sealed class Recipe
        {
            public string Name;
            public Color Glow;
            public Action<ShopMotifs> Paint;
            public float Distance = 11f;
        }

        private static Recipe R(string name, string glowHex, Action<ShopMotifs> paint, float distance = 11f)
        {
            ColorUtility.TryParseHtmlString("#" + glowHex, out Color glow);
            return new Recipe { Name = name, Glow = glow, Paint = paint, Distance = distance };
        }

        // ================================================================== recipes

        private static Recipe[] Icons() => new[]
        {
            R("Res_Coin", "FFC83A", m => { m.Coin(new Vector3(0f, 0f, 0f), 1.45f, -64f, 0f); }),
            R("Res_Gem", "5AC8FF", m => { m.Gem(new Vector3(0f, 0.05f, 0f), 1.9f, ShopMotifs.GemBlue); }),
            R("Res_Energy", "FFE84A", m => { m.P.Orb(new Vector3(0f, 0f, 0.6f), 1.05f, new Color(1f, 0.75f, 0.15f), 1.2f); m.P.Bolt(new Vector3(0f, 0f, -0.3f), 1.25f, new Color(1f, 0.95f, 0.35f)); }),
            R("Res_Wood", "E0A060", m => { m.LogPile(new Vector3(-0.55f, -0.55f, 0f), 1.05f); }),
            R("Res_VoltDrip", "5AE8FF", m => { m.Canister(new Vector3(0f, -1.05f, 0f), 1.45f, ShopMotifs.Volt); }),
            R("Res_EvolutionCoin", "B07CFF", m => { m.EvolutionCoin(new Vector3(0f, 0f, 0f), 1.45f); }),
            R("Res_Microcircuit", "5AFFA0", m => { m.Chip(new Vector3(0f, 0f, 0f), 1.35f, ShopMotifs.Green); }),
            R("Res_ConstructionQueue", "FFB040", m => { m.Hammer(new Vector3(-0.25f, -0.1f, 0f), 1.05f, 32f); m.P.Plus(new Vector3(0.85f, -0.75f, -0.5f), 0.55f, ShopMotifs.Green); }),
            R("Res_VipDays", "FFD24A", m => { m.Crown(new Vector3(0f, -0.55f, 0f), 1.3f, ShopMotifs.Gold, ShopMotifs.Pink); }),
            R("Res_PrivilegeDays", "FF8A5A", m => { m.Calendar(new Vector3(0f, -0.1f, 0f), 1.2f, ShopMotifs.Red, ShopMotifs.Orange); }),
            R("Refill_Pack", "FFC83A", m => { m.Chest(new Vector3(0f, -0.95f, 0f), 0.95f, new Color(0.32f, 0.45f, 0.95f), ShopMotifs.Gold, true, ShopMotifs.Gold); m.CoinStack(new Vector3(0.95f, -0.95f, -0.8f), 0.38f, 3); }),
            R("Refill_Campaign", "FF8A3A", m => { m.Rocket(new Vector3(0.1f, 0.25f, 0f), 1.1f, -35f, new Color(0.92f, 0.94f, 1f), ShopMotifs.Red); }),
            R("Refill_Mission", "FF5A5A", m => { m.Target(new Vector3(0f, 0f, 0f), 1.3f); }),
            R("Refill_Daily", "FF6AB4", m => { m.GiftBox(new Vector3(0f, -0.2f, 0f), 1.25f, new Color(0.58f, 0.35f, 1f), ShopMotifs.Gold); }),
            R("Refill_Friend", "7AF0A0", m => { m.Friends(new Vector3(0f, -0.35f, 0f), 1.15f); }),
            R("Refill_Ad", "8AB4FF", m => { m.Screen(new Vector3(0f, 0.05f, 0f), 1.05f); }),
            R("Refill_Exchange", "9AF07A", m => { m.Exchange(new Vector3(0f, 0f, 0f), 1.15f); }),
            R("Refill_Clock", "6AE0FF", m => { m.P.Clock(new Vector3(0f, 0f, 0f), 1.5f, ShopMotifs.Cyan); }),
        };

        private static Recipe[] NavIcons() => new[]
        {
            R("Nav_ConstructionQueue", "FFB040", m => { m.P.Gear(new Vector3(0.55f, 0.45f, 0.4f), 0.75f, ShopMotifs.Steel); m.Hammer(new Vector3(-0.3f, -0.15f, -0.2f), 0.95f, 35f); }),
            R("Nav_CampaignPacks", "FF8A3A", m => { m.Rocket(new Vector3(0f, 0.25f, 0f), 1.05f, -35f, new Color(0.95f, 0.96f, 1f), ShopMotifs.Orange); m.P.Star(new Vector3(-0.95f, 0.95f, -0.3f), 0.38f, ShopMotifs.Gold); }),
            R("Nav_Vip", "FFD24A", m => { m.Crown(new Vector3(0f, -0.55f, 0f), 1.3f, ShopMotifs.Gold, ShopMotifs.GemBlue); }),
            R("Nav_WeeklyMonthly", "FF8A5A", m => { m.Calendar(new Vector3(-0.3f, 0.2f, 0.3f), 1f, ShopMotifs.Red, ShopMotifs.Gold); m.Card(new Vector3(0.65f, -0.45f, -0.3f), 0.75f, ShopMotifs.Gold, -12f, (p, s) => m.P.Star(p, 0.3f * s, ShopMotifs.Gold)); }),
            R("Nav_ResourcePacks", "E0A060", m => { m.Crate(new Vector3(-0.15f, -0.35f, 0.3f), 1.1f, ShopMotifs.Wood, ShopMotifs.Steel); m.Canister(new Vector3(0.95f, -1.1f, -0.5f), 0.6f, ShopMotifs.Volt); }),
            R("Nav_Crystals", "5AC8FF", m => { m.CrystalCluster(new Vector3(0f, -0.65f, 0f), 1.15f, 5, ShopMotifs.GemBlue, 7); }),
        };

        private static Action<Vector3, float> TowerEmblem(ShopMotifs m, Color c) => (p, s) => m.P.Tower(p + new Vector3(0f, -0.4f * s, 0f), 0.6f * s, c);
        private static Action<Vector3, float> BaseEmblem(ShopMotifs m) => (p, s) => m.P.Base(p + new Vector3(0f, -0.3f * s, 0f), 0.48f * s, ShopMotifs.Cyan);

        /// <summary>Hero illustration per ShopItemData asset (file name). Each one its own composition.</summary>
        private static Recipe[] Heroes() => new[]
        {
            R("ConstructionQueue", "FFB040", m => { m.P.Base(new Vector3(0f, -0.65f, 0.4f), 1.35f, ShopMotifs.Cyan); m.Hammer(new Vector3(-1.35f, 0.35f, -0.3f), 0.85f, 30f); m.P.Gear(new Vector3(1.3f, 0.95f, 0.3f), 0.55f, ShopMotifs.Gold); m.LogPile(new Vector3(0.75f, -1.55f, -0.6f), 0.5f); m.P.Plus(new Vector3(1.45f, -0.15f, -0.8f), 0.45f, ShopMotifs.Green); }, 13f),
            R("CampaignPack01", "5AD0FF", m => { m.CityBlock(new Vector3(0f, -1.75f, 0.5f), 0.75f, ShopMotifs.Cyan); m.P.Beam(new Vector3(0f, -0.40f, -0.10f), 0.9f); m.P.Saucer(new Vector3(0f, 0.95f, -0.2f), 1.25f, ShopMotifs.Steel, ShopMotifs.Cyan, -24f); m.Gem(new Vector3(-1.45f, -0.55f, -0.8f), 0.55f, ShopMotifs.GemBlue); m.CoinStack(new Vector3(1.4f, -1.25f, -0.8f), 0.36f, 3); }, 13f),
            R("CampaignPack02", "9AF07A", m => { m.Barn(new Vector3(-0.2f, -1.7f, 0.5f), 0.85f); m.P.Beam(new Vector3(0.35f, -0.35f, -0.10f), 0.9f); m.P.Saucer(new Vector3(0.35f, 1f, -0.2f), 1.19f, new Color(0.95f, 0.85f, 0.55f), ShopMotifs.Cyan, -24f); m.Gem(new Vector3(-1.45f, 0.35f, -0.8f), 0.5f, ShopMotifs.GemBlue); m.EvolutionCoin(new Vector3(1.35f, -1.05f, -0.8f), 0.45f); }, 13f),
            R("CampaignPack03", "5AE8FF", m => { m.Lighthouse(new Vector3(-0.75f, -1.75f, 0.4f), 0.72f); m.P.Beam(new Vector3(0.55f, -0.40f, -0.10f), 0.9f); m.P.Saucer(new Vector3(0.55f, 0.95f, -0.2f), 1.19f, new Color(0.55f, 0.85f, 0.95f), ShopMotifs.Cyan, -24f); m.Gem(new Vector3(1.4f, -0.45f, -0.8f), 0.5f, ShopMotifs.GemBlue); m.EvolutionCoin(new Vector3(1.0f, -1.45f, -0.8f), 0.42f); }, 13f),
            R("CampaignPack05", "FFB45A", m => { m.Chest(new Vector3(0f, -1.55f, 0.5f), 0.95f, ShopMotifs.Wood, ShopMotifs.Gold, true, ShopMotifs.Gold); m.P.Beam(new Vector3(0f, -0.30f, -0.20f), 0.9f); m.P.Saucer(new Vector3(0f, 1.05f, -0.3f), 1.22f, new Color(0.95f, 0.7f, 0.35f), ShopMotifs.Gold, -24f); m.Gem(new Vector3(-1.45f, -0.5f, -0.8f), 0.5f, ShopMotifs.GemBlue); m.CoinStack(new Vector3(1.45f, -1.2f, -0.8f), 0.36f, 3); }, 13f),
            R("CampaignPack06", "5AFFD2", m => { m.CrystalCluster(new Vector3(0f, -1.6f, 0.4f), 0.9f, 5, ShopMotifs.Cyan, 21); m.P.Beam(new Vector3(0f, -0.30f, -0.20f), 0.9f); m.P.Saucer(new Vector3(0f, 1.05f, -0.3f), 1.22f, new Color(0.35f, 0.75f, 0.7f), ShopMotifs.Cyan, -24f); m.EvolutionCoin(new Vector3(1.45f, -0.7f, -0.8f), 0.45f); m.Gem(new Vector3(-1.45f, -0.6f, -0.8f), 0.5f, ShopMotifs.GemBlue); }, 13f),
            R("CampaignPack07", "FF6AC8", m => { m.Safe(new Vector3(0f, -1.55f, 0.5f), 0.85f); m.P.Beam(new Vector3(0f, -0.30f, -0.20f), 0.9f); m.P.Saucer(new Vector3(0f, 1.05f, -0.3f), 1.25f, new Color(0.6f, 0.35f, 0.65f), ShopMotifs.Pink, -24f); m.CrystalCluster(new Vector3(-1.4f, -1.2f, -0.8f), 0.45f, 3, ShopMotifs.GemBlue, 5); m.CoinStack(new Vector3(1.45f, -1.2f, -0.8f), 0.36f, 3); }, 13f),
            R("CampaignPack04", "C08AFF", m => { m.Spires(new Vector3(0f, -1.85f, 0.5f), 0.72f, ShopMotifs.Violet); m.P.Beam(new Vector3(0f, -0.30f, -0.20f), 0.9f); m.P.Saucer(new Vector3(0f, 1.05f, -0.3f), 1.25f, new Color(0.45f, 0.4f, 0.65f), ShopMotifs.Pink, -24f); m.Gem(new Vector3(-1.45f, -0.6f, -0.8f), 0.5f, ShopMotifs.GemBlue); m.EvolutionCoin(new Vector3(1.45f, -0.75f, -0.8f), 0.45f); }, 13f),
            R("BaseCardsPack", "5AD0FF", m => { m.Card(new Vector3(0.55f, 0.15f, 0.6f), 1.05f, ShopMotifs.Steel, -14f, null); m.Card(new Vector3(-0.25f, 0.05f, 0f), 1.25f, ShopMotifs.Gold, 8f, BaseEmblem(m)); m.CoinStack(new Vector3(1.25f, -1.45f, -0.8f), 0.4f, 3); m.Gem(new Vector3(-1.35f, -1.1f, -0.9f), 0.5f, ShopMotifs.GemBlue); }, 13f),
            R("CityConstructionPack", "E0A060", m => { m.Crate(new Vector3(-0.15f, -0.45f, 0.4f), 1.25f, ShopMotifs.Wood, ShopMotifs.Steel); m.LogPile(new Vector3(-1.75f, -1.55f, -0.3f), 0.55f); m.Canister(new Vector3(1.35f, -1.5f, -0.5f), 0.62f, ShopMotifs.Volt); m.Chip(new Vector3(0.1f, -1.55f, -1.0f), 0.55f, ShopMotifs.Green); m.Gem(new Vector3(1.25f, 0.95f, -0.3f), 0.45f, ShopMotifs.GemBlue); }, 13f),
            R("CityLifelinePack", "5AE8FF", m => { m.Chest(new Vector3(0f, -1.05f, 0.4f), 1.05f, new Color(0.2f, 0.55f, 0.75f), ShopMotifs.Gold, true, ShopMotifs.Volt); m.Canister(new Vector3(-1.55f, -1.45f, -0.4f), 0.55f, ShopMotifs.Volt); m.LogPile(new Vector3(0.95f, -1.6f, -0.6f), 0.48f); m.Chip(new Vector3(0f, 1.15f, -0.2f), 0.45f, ShopMotifs.Green); }, 13f),
            R("EvolutionCoinsPack", "B07CFF", m => { m.EvolutionCoin(new Vector3(-0.7f, -0.35f, 0.4f), 0.85f); m.EvolutionCoin(new Vector3(0.7f, -0.25f, 0.2f), 0.85f); m.EvolutionCoin(new Vector3(0f, 0.35f, -0.3f), 1.05f); m.Gem(new Vector3(1.35f, -1.25f, -0.8f), 0.45f, ShopMotifs.GemBlue); m.CoinStack(new Vector3(-1.3f, -1.5f, -0.8f), 0.32f, 2); }, 13f),
            R("TowerWrenchPack", "FF9A4A", m => { m.P.Tower(new Vector3(0f, -1.2f, 0.4f), 1.35f, ShopMotifs.Orange); m.Wrench(new Vector3(-1.25f, 0.2f, -0.4f), 0.85f, 35f); m.Card(new Vector3(1.35f, 0.65f, -0.2f), 0.55f, ShopMotifs.Steel, -12f, null); m.Card(new Vector3(1.45f, -0.45f, -0.4f), 0.55f, ShopMotifs.Gold, 6f, null); }, 13f),
            R("VoltDripPack", "5AE8FF", m => { m.Canister(new Vector3(0f, -1.25f, 0.3f), 1.15f, ShopMotifs.Volt); m.Canister(new Vector3(-1.25f, -1.45f, -0.3f), 0.65f, ShopMotifs.Volt); m.Canister(new Vector3(1.25f, -1.45f, -0.3f), 0.65f, ShopMotifs.Volt); m.P.Bolt(new Vector3(-1.1f, 0.85f, -0.6f), 0.4f, new Color(1f, 0.95f, 0.35f), 15f); m.P.Bolt(new Vector3(1.15f, 0.75f, -0.6f), 0.33f, new Color(1f, 0.95f, 0.35f), -15f); }, 13f),
            R("Crystal160", "5AC8FF", m => { m.CrystalCluster(new Vector3(0f, -0.55f, 0f), 0.75f, 3, ShopMotifs.GemBlue, 3); }, 13f),
            R("Crystal1000", "5AC8FF", m => { m.CrystalCluster(new Vector3(0f, -0.75f, 0f), 0.95f, 6, ShopMotifs.GemBlue, 5); }, 13f),
            R("Crystal2400", "5AC8FF", m => { m.Suitcase(new Vector3(0f, -0.85f, 0.3f), 1.05f, new Color(0.3f, 0.42f, 0.85f)); m.CrystalCluster(new Vector3(0f, 0.05f, -0.3f), 0.7f, 5, ShopMotifs.GemBlue, 9); }, 13f),
            R("Crystal5000", "5AC8FF", m => { m.Chest(new Vector3(0f, -1.25f, 0.3f), 1.0f, new Color(0.55f, 0.3f, 0.85f), ShopMotifs.Gold, true, ShopMotifs.GemBlue); m.CrystalCluster(new Vector3(0f, -0.15f, -0.2f), 0.75f, 6, ShopMotifs.GemBlue, 13); }, 13f),
            R("Crystal13000", "5AC8FF", m => { m.Safe(new Vector3(-0.35f, -0.65f, 0.4f), 1.0f); m.CrystalCluster(new Vector3(0.95f, -1.0f, -0.6f), 0.62f, 5, ShopMotifs.GemBlue, 17); m.CrystalCluster(new Vector3(-1.35f, -1.35f, -0.7f), 0.42f, 3, ShopMotifs.GemBlue, 19); }, 13f),
            R("Crystal28000", "8AE0FF", m => { m.CrystalCluster(new Vector3(0f, -0.85f, 0.4f), 1.35f, 10, ShopMotifs.GemBlue, 23); m.CrystalCluster(new Vector3(-1.35f, -1.45f, -0.4f), 0.55f, 4, ShopMotifs.GemBlue, 29); m.CrystalCluster(new Vector3(1.35f, -1.45f, -0.4f), 0.55f, 4, ShopMotifs.GemBlue, 31); m.P.Star(new Vector3(1.3f, 1.2f, -0.6f), 0.3f, ShopMotifs.White); }, 13f),
            R("CombatMonthly", "FF8A5A", m => { m.Calendar(new Vector3(-0.65f, 0.35f, 0.5f), 1.2f, ShopMotifs.Red, ShopMotifs.Gold); m.P.Tower(new Vector3(0.75f, -1.35f, -0.3f), 1.0f, ShopMotifs.Orange); m.P.Shield(new Vector3(-1.2f, -1.05f, -0.6f), 0.5f, new Color(0.25f, 0.55f, 1f), ShopMotifs.Steel); }, 13f),
            R("Vip10Day", "FFD24A", m => { m.Crown(new Vector3(0f, -0.35f, 0.2f), 1.35f, ShopMotifs.Gold, ShopMotifs.Pink); m.Coin(new Vector3(-1.35f, -1.25f, -0.6f), 0.45f, -60f); m.P.Star(new Vector3(1.3f, 0.95f, -0.5f), 0.32f, ShopMotifs.Gold); }, 13f),
            R("Vip30Day", "FFD24A", m => { m.Crown(new Vector3(0f, -0.15f, 0.2f), 1.5f, ShopMotifs.Gold, ShopMotifs.GemBlue); m.CrystalCluster(new Vector3(-1.3f, -1.55f, -0.6f), 0.45f, 3, ShopMotifs.GemBlue, 37); m.CoinStack(new Vector3(1.3f, -1.6f, -0.6f), 0.34f, 3); m.P.Star(new Vector3(-1.25f, 1.05f, -0.5f), 0.3f, ShopMotifs.Gold); m.P.Star(new Vector3(1.35f, 0.95f, -0.5f), 0.36f, ShopMotifs.Gold); }, 13f),
        };

        // ================================================================== menu

        [MenuItem("AlienDefense/Setup/55. Build Shop Artwork V2 + Navigation")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ShopArtV2] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build(true));
        }

        public static string Build(bool apply)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            foreach (string d in new[] { IconDir, NavDir, HeroDir, ReviewDir }) Directory.CreateDirectory(d);
            var report = new List<string> { "[ShopArtV2]" };
            var sprites = new Dictionary<string, Sprite>();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var iconTiles = new List<Texture2D>();
            var navTiles = new List<Texture2D>();
            var heroTiles = new List<Texture2D>();
            try
            {
                SaucerBuilder.Lights(scene);
                var fill = new GameObject("Fill");
                SceneManager.MoveGameObjectToScene(fill, scene);
                fill.transform.rotation = Quaternion.Euler(20f, -140f, 0f);
                Light fl = fill.AddComponent<Light>();
                fl.type = LightType.Directional;
                fl.intensity = 0.6f;
                fl.color = new Color(0.75f, 0.85f, 1f);
                var painter = new SaucerIconPainter(new SaucerKit(), scene);
                var motifs = new ShopMotifs(painter);

                foreach (Recipe r in Icons()) iconTiles.Add(RenderInto(scene, painter, motifs, r, 256, IconDir, 128, 4, sprites));
                foreach (Recipe r in NavIcons()) navTiles.Add(RenderInto(scene, painter, motifs, r, 256, NavDir, 128, 4, sprites));
                foreach (Recipe r in Heroes()) heroTiles.Add(RenderInto(scene, painter, motifs, r, 512, HeroDir, 512, 7, sprites));
                painter.Clear();
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            report.Add("  " + Icons().Length + " resource / refill icons (256, Android 128) -> " + IconDir);
            report.Add("  " + NavIcons().Length + " category icons (256, Android 128) -> " + NavDir);
            report.Add("  " + Heroes().Length + " package hero illustrations (512, Android 512) -> " + HeroDir);

            Sprite tabNormal = PaintTab("Tab_Normal", new Color(0.26f, 0.5f, 0.95f), new Color(0.1f, 0.22f, 0.6f), new Color(0.62f, 0.82f, 1f), false);
            Sprite tabSelected = PaintTab("Tab_Selected", new Color(1f, 0.8f, 0.3f), new Color(0.95f, 0.43f, 0.1f), new Color(1f, 0.96f, 0.72f), true);
            Sprite tabPressed = PaintTab("Tab_Pressed", new Color(0.16f, 0.33f, 0.72f), new Color(0.07f, 0.15f, 0.44f), new Color(0.42f, 0.62f, 0.95f), false);
            report.Add("  tab backgrounds Tab_Normal / Tab_Selected / Tab_Pressed (9-slice) -> " + NavDir);

            WriteSheets(iconTiles, navTiles, heroTiles, tabNormal, tabSelected, tabPressed, report);
            foreach (Texture2D t in iconTiles.Concat(navTiles).Concat(heroTiles)) UnityEngine.Object.DestroyImmediate(t);

            if (apply)
            {
                ApplyData(sprites, report);
                ApplyScene(sprites, tabNormal, tabSelected, tabPressed, report);
                if (AssetDatabase.LoadAssetAtPath<Sprite>(ShopNavigationBuilder.IconDir + "/1.png") != null)
                {
                    report.Add(ShopNavigationBuilder.Apply()); // the user's own tab icons + tab style win over the procedural ones
                }

                if (AssetDatabase.LoadAssetAtPath<Sprite>(ShopConstructionCardBuilder.ArtPath) != null)
                {
                    report.Add(ShopConstructionCardBuilder.Apply()); // the user's Construction Queue illustration wins over the procedural hero
                }

                report.Add(ShopPacksBuilder.Apply()); // the reference pack set (before 59: the Special Offers header depends on it)
                report.Add(ShopTabsBuilder.Apply()); // the user's tab art (crystals, resource chests, weekly/monthly, special offers)
                report.Add(ShopCampaignPackBuilder.Apply()); // campaign packs + items from the user's CampaignPackage art (last: overrides 55/60)
                report.Add(ShopPriceTable.Apply()); // prices: the reference packs, slightly lower (menu 63)
                report.Add(ShopSpecialOfferBuilder.Apply()); // Special Offers panel after the user reference (after 59 + 60)
                report.Add(ShopPremiumPanelBuilder.Apply()); // Premium panel layout after the user reference (menu 64)
            }

            AssetDatabase.SaveAssets();
            return string.Join("\n", report);
        }

        // ================================================================== render

        private static Texture2D RenderInto(Scene scene, SaucerIconPainter painter, ShopMotifs motifs, Recipe r, int size, string dir, int android, int outline, Dictionary<string, Sprite> sprites)
        {
            painter.Clear();
            r.Paint(motifs);
            Texture2D raw = SaucerBuilder.Render(scene, Vector3.zero, Quaternion.Euler(10f, 0f, 0f), r.Distance, 20f, size, size, true);
            Texture2D fitted = Fit(raw, size, 0.07f);
            Texture2D styled = Stylize(fitted, outline, new Color(0.05f, 0.07f, 0.2f), r.Glow, 0.55f);
            UnityEngine.Object.DestroyImmediate(raw);
            UnityEngine.Object.DestroyImmediate(fitted);
            string path = dir + "/" + (dir == HeroDir ? "Hero_" : string.Empty) + r.Name + ".png";
            sprites[r.Name] = SaveSprite(styled, path, size, android, Vector4.zero);
            return styled;
        }

        /// <summary>Crops to the alpha bounds and scales into a square with <paramref name="pad"/> margin, centred.</summary>
        private static Texture2D Fit(Texture2D src, int n, float pad)
        {
            int w = src.width, h = src.height;
            Color[] p = src.GetPixels();
            int x0 = w, y0 = h, x1 = -1, y1 = -1;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (p[x + y * w].a < 0.02f) continue;
                if (x < x0) x0 = x;
                if (y < y0) y0 = y;
                if (x > x1) x1 = x;
                if (y > y1) y1 = y;
            }

            var dst = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var o = new Color[n * n];
            if (x1 < 0)
            {
                dst.SetPixels(o);
                dst.Apply();
                return dst;
            }

            float bw = x1 - x0 + 1, bh = y1 - y0 + 1;
            float inner = n * (1f - pad * 2f);
            float s = Mathf.Min(inner / bw, inner / bh);
            float ox = (n - bw * s) * 0.5f, oy = (n - bh * s) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float sx = x0 + (x + 0.5f - ox) / s, sy = y0 + (y + 0.5f - oy) / s;
                if (sx < x0 - 1 || sy < y0 - 1 || sx > x1 + 1 || sy > y1 + 1) continue;
                o[x + y * n] = src.GetPixelBilinear(sx / w, sy / h);
            }

            dst.SetPixels(o);
            dst.Apply();
            return dst;
        }

        /// <summary>Cartoon finish: soft colour glow behind, a dark rounded outline, then the render (alpha kept).</summary>
        private static Texture2D Stylize(Texture2D src, int outline, Color outlineColor, Color glowColor, float glowStrength)
        {
            int n = src.width;
            Color[] p = src.GetPixels();
            var a = new float[n * n];
            for (int i = 0; i < a.Length; i++) a[i] = p[i].a;
            float[] dil = Dilate(a, n, outline);
            float[] glow = Blur(Blur(Dilate(a, n, outline * 2), n, outline * 3), n, outline * 3);
            var o = new Color[n * n];
            for (int i = 0; i < o.Length; i++)
            {
                Color c = new Color(glowColor.r, glowColor.g, glowColor.b, glow[i] * glowStrength);
                c = Over(c, new Color(outlineColor.r, outlineColor.g, outlineColor.b, dil[i]));
                Color src1 = p[i];
                if (src1.a > 0f) src1 = new Color(src1.r / Mathf.Max(src1.a, 1e-3f) * 1f, src1.g / Mathf.Max(src1.a, 1e-3f), src1.b / Mathf.Max(src1.a, 1e-3f), src1.a); // un-premultiply the transparent render
                src1.r = Mathf.Clamp01(src1.r);
                src1.g = Mathf.Clamp01(src1.g);
                src1.b = Mathf.Clamp01(src1.b);
                o[i] = Over(c, src1);
            }

            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.SetPixels(o);
            t.Apply();
            return t;
        }

        private static Color Over(Color dst, Color src)
        {
            float a = src.a + dst.a * (1f - src.a);
            if (a <= 1e-5f) return Color.clear;
            Color c = (src * src.a + dst * dst.a * (1f - src.a)) / a;
            c.a = a;
            return c;
        }

        private static float[] Dilate(float[] a, int n, int r)
        {
            var o = new float[a.Length];
            var offs = new List<Vector2Int>();
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
                if (dx * dx + dy * dy <= r * r) offs.Add(new Vector2Int(dx, dy));
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float m = 0f;
                foreach (Vector2Int d in offs)
                {
                    int xx = x + d.x, yy = y + d.y;
                    if (xx < 0 || yy < 0 || xx >= n || yy >= n) continue;
                    float v = a[xx + yy * n];
                    if (v > m) { m = v; if (m >= 1f) break; }
                }

                o[x + y * n] = m;
            }

            return o;
        }

        private static float[] Blur(float[] a, int n, int r)
        {
            var tmp = new float[a.Length];
            var o = new float[a.Length];
            for (int y = 0; y < n; y++)
            {
                float sum = 0f;
                for (int x = -r; x <= r; x++) sum += a[Mathf.Clamp(x, 0, n - 1) + y * n];
                for (int x = 0; x < n; x++)
                {
                    tmp[x + y * n] = sum / (2 * r + 1);
                    sum += a[Mathf.Clamp(x + r + 1, 0, n - 1) + y * n] - a[Mathf.Clamp(x - r, 0, n - 1) + y * n];
                }
            }

            for (int x = 0; x < n; x++)
            {
                float sum = 0f;
                for (int y = -r; y <= r; y++) sum += tmp[x + Mathf.Clamp(y, 0, n - 1) * n];
                for (int y = 0; y < n; y++)
                {
                    o[x + y * n] = sum / (2 * r + 1);
                    sum += tmp[x + Mathf.Clamp(y + r + 1, 0, n - 1) * n] - tmp[x + Mathf.Clamp(y - r, 0, n - 1) * n];
                }
            }

            return o;
        }

        // ================================================================== tab backgrounds

        private static Sprite PaintTab(string name, Color top, Color bottom, Color rim, bool glowing)
        {
            const int n = 256;
            const float radius = 52f, rimW = 6f;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - n * 0.5f) - (n * 0.5f - radius - 4f), 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - n * 0.5f) - (n * 0.5f - radius - 4f), 0f);
                float d = Mathf.Sqrt(dx * dx + dy * dy) - radius; // < 0 inside
                float v = (y + 0.5f) / n;
                Color c;
                if (d < 0f)
                {
                    c = Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, v));
                    if (v > 0.62f) c = Color.Lerp(c, Color.Lerp(top, Color.white, 0.4f), (v - 0.62f) / 0.38f * 0.35f); // glossy top
                    if (v < 0.16f) c = Color.Lerp(c, bottom * 0.7f, (0.16f - v) / 0.16f * 0.5f); // bottom lip
                    if (-d < rimW) c = Color.Lerp(c, rim, (1f - -d / rimW) * 0.85f);
                    if (glowing && -d < 22f) c = Color.Lerp(c, new Color(1f, 0.98f, 0.8f), (1f - -d / 22f) * 0.22f);
                    c.a = Mathf.Clamp01(-d + 0.5f);
                }
                else
                {
                    c = new Color(0.03f, 0.05f, 0.16f, Mathf.Clamp01(1f - d / 4f) * 0.85f); // dark outline / soft edge
                }

                px[x + y * n] = c;
            }

            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            Sprite s = SaveSprite(tex, NavDir + "/" + name + ".png", 256, 256, new Vector4(64f, 64f, 64f, 64f));
            UnityEngine.Object.DestroyImmediate(tex);
            return s;
        }

        // ================================================================== save

        private static Sprite SaveSprite(Texture2D tex, string path, int maxSize, int androidSize, Vector4 border)
        {
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = maxSize;
            imp.spriteBorder = border;
            imp.npotScale = TextureImporterNPOTScale.None;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = androidSize;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ================================================================== apply

        private static void ApplyData(Dictionary<string, Sprite> s, List<string> report)
        {
            var log = new List<string> { "Shop art V1 -> V2 (" + DateTime.Now.ToString("yyyy-MM-dd") + "). Old files are kept in the project; restore by re-assigning these paths." };
            int items = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:ShopItemData", new[] { DataDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var item = AssetDatabase.LoadAssetAtPath<ShopItemData>(path);
                if (item == null || !s.TryGetValue(item.name, out Sprite hero)) continue;
                var so = new SerializedObject(item);
                SerializedProperty art = so.FindProperty("_art"), second = so.FindProperty("_secondaryArt");
                if (art.objectReferenceValue != hero)
                {
                    log.Add(item.name + " art " + AssetDatabase.GetAssetPath(art.objectReferenceValue) + " | secondary " + AssetDatabase.GetAssetPath(second.objectReferenceValue));
                }

                art.objectReferenceValue = hero;
                second.objectReferenceValue = null; // the composition already includes the reward motifs
                so.ApplyModifiedPropertiesWithoutUndo();
                items++;
            }

            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(DataDir + "/ShopCatalog.asset");
            int icons = 0;
            if (catalog != null)
            {
                var so = new SerializedObject(catalog);
                void Set(string prop, string key)
                {
                    SerializedProperty p = so.FindProperty(prop);
                    if (p == null || !s.TryGetValue(key, out Sprite sp)) return;
                    if (p.objectReferenceValue != sp) log.Add("catalog " + prop + " " + AssetDatabase.GetAssetPath(p.objectReferenceValue));
                    p.objectReferenceValue = sp;
                    icons++;
                }

                // Coins / Gems keep the game's currency icons (same as the TopHUD and Shop header): identity, not decoration
                RestoreCurrency(so, "_gemIcon", "Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png", log);
                RestoreCurrency(so, "_coinIcon", "Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png", log);
                Set("_constructionQueueIcon", "Res_ConstructionQueue");
                Set("_vipIcon", "Res_VipDays");
                Set("_privilegeIcon", "Res_PrivilegeDays");
                var map = new Dictionary<string, string> { { "wood", "Res_Wood" }, { "volt_drip", "Res_VoltDrip" }, { "rare_atom", "Res_EvolutionCoin" }, { "microcircuit", "Res_Microcircuit" } };
                SerializedProperty arr = so.FindProperty("_itemIcons");
                for (int i = 0; i < arr.arraySize; i++)
                {
                    SerializedProperty e = arr.GetArrayElementAtIndex(i);
                    string id = e.FindPropertyRelative("ItemId").stringValue;
                    if (!map.TryGetValue(id, out string key) || !s.TryGetValue(key, out Sprite sp)) continue; // tower cards keep their identity art
                    SerializedProperty icon = e.FindPropertyRelative("Icon");
                    if (icon.objectReferenceValue != sp) log.Add("catalog icon " + id + " " + AssetDatabase.GetAssetPath(icon.objectReferenceValue));
                    icon.objectReferenceValue = sp;
                    icons++;
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(catalog);
            }

            string logPath = ReviewDir + "/ShopArt_V1_paths.txt";
            if (!File.Exists(logPath)) File.WriteAllLines(logPath, log); // the V1 list is written once, never replaced
            else if (log.Count > 1) File.AppendAllLines(logPath, log.Skip(1));
            report.Add("  applied: " + items + " ShopItemData heroes (secondary art cleared), " + icons + " ShopCatalog icons (tower-card icons unchanged); V1 paths -> " + logPath);

            // VIP panel avatar (prefab)
            if (s.TryGetValue("Vip30Day", out Sprite crown) && File.Exists(VipPrefab))
            {
                GameObject root = PrefabUtility.LoadPrefabContents(VipPrefab);
                try
                {
                    Transform avatar = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Avatar");
                    Image img = avatar != null ? avatar.GetComponent<Image>() : null;
                    if (img != null)
                    {
                        img.sprite = crown;
                        img.preserveAspect = true;
                        PrefabUtility.SaveAsPrefabAsset(root, VipPrefab);
                        report.Add("  VIP panel avatar -> Hero_Vip30Day");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        /// <summary>Re-applies the already rendered category icons + tab backgrounds to the MainMenu Shop bar (no render).</summary>
        public static string ApplyNavigation()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var s = new Dictionary<string, Sprite>();
            foreach (string key in NavKeys) s[key] = AssetDatabase.LoadAssetAtPath<Sprite>(NavDir + "/" + key + ".png");
            var report = new List<string> { "[ShopArtV2] navigation" };
            ApplyScene(s, AssetDatabase.LoadAssetAtPath<Sprite>(NavDir + "/Tab_Normal.png"), AssetDatabase.LoadAssetAtPath<Sprite>(NavDir + "/Tab_Selected.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>(NavDir + "/Tab_Pressed.png"), report);
            return string.Join(System.Environment.NewLine, report);
        }

        private static void RestoreCurrency(SerializedObject so, string prop, string path, List<string> log)
        {
            SerializedProperty p = so.FindProperty(prop);
            var original = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (p == null || original == null || p.objectReferenceValue == original) return;
            log.Add("catalog " + prop + " " + AssetDatabase.GetAssetPath(p.objectReferenceValue) + " -> kept currency icon " + path);
            p.objectReferenceValue = original;
        }

        private static readonly string[] NavKeys = { "Nav_ConstructionQueue", "Nav_CampaignPacks", "Nav_Vip", "Nav_WeeklyMonthly", "Nav_ResourcePacks", "Nav_Crystals" };

        private static void ApplyScene(Dictionary<string, Sprite> s, Sprite normal, Sprite selected, Sprite pressed, List<string> report)
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // the old exchange ShopPanel (parked) also carries a ShopScreenView: take the one with the category bar
            ShopScreenView view = UnityEngine.Object.FindObjectsByType<ShopScreenView>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderByDescending(v => v.CategoryButtons != null ? v.CategoryButtons.Count(x => x != null) : 0).FirstOrDefault();
            ShopCategoryButtonView[] buttons = view != null ? view.CategoryButtons : null;
            if (buttons == null || buttons.Length == 0)
            {
                report.Add("  MainMenu Shop category bar not found - not updated");
                return;
            }

            int done = 0;
            for (int i = 0; i < buttons.Length && i < NavKeys.Length; i++)
            {
                ShopCategoryButtonView b = buttons[i];
                if (b == null || !s.TryGetValue(NavKeys[i], out Sprite icon)) continue;
                Transform iconT = b.transform.Find("IconRoot/Icon");
                if (iconT != null && iconT.GetComponent<Image>() is Image img)
                {
                    img.sprite = icon;
                    img.preserveAspect = true;
                }

                var so = new SerializedObject(b);
                so.FindProperty("_normalSprite").objectReferenceValue = normal;
                so.FindProperty("_selectedSprite").objectReferenceValue = selected;
                so.FindProperty("_pressedSprite").objectReferenceValue = pressed;
                so.ApplyModifiedPropertiesWithoutUndo();
                Transform bg = b.transform.Find("Background");
                if (bg != null && bg.GetComponent<Image>() is Image bgImg)
                {
                    bgImg.sprite = normal;
                    bgImg.type = Image.Type.Sliced;
                }

                done++;
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            report.Add("  MainMenu Shop category bar: " + done + " tabs got the new icon + normal / selected / pressed backgrounds");
        }

        // ================================================================== review

        private static void WriteSheets(List<Texture2D> icons, List<Texture2D> nav, List<Texture2D> heroes, Sprite normal, Sprite selected, Sprite pressed, List<string> report)
        {
            var bg = new Color(0.06f, 0.08f, 0.16f);
            SaucerBuilder.Sheet(heroes, 5, 240, ReviewDir + "/Shop_Heroes_20.png", bg);
            SaucerBuilder.Sheet(icons, 6, 128, ReviewDir + "/Shop_Icons.png", bg);

            // navigation: each icon on normal / selected / pressed
            var states = new List<Texture2D>();
            Texture2D[] tabBg = { Load(normal), Load(selected), Load(pressed) };
            foreach (Texture2D icon in nav)
            foreach (Texture2D tab in tabBg)
                states.Add(Compose(tab, icon));
            SaucerBuilder.Sheet(states, 6, 160, ReviewDir + "/Shop_Nav_States.png", bg);
            foreach (Texture2D t in states) UnityEngine.Object.DestroyImmediate(t);
            foreach (Texture2D t in tabBg) UnityEngine.Object.DestroyImmediate(t);

            // before / after per package (old art from disk, read-only)
            var pairs = new List<Texture2D>();
            var created = new List<Texture2D>();
            Recipe[] recipes = Heroes();
            for (int i = 0; i < recipes.Length; i++)
            {
                var item = AssetDatabase.LoadAssetAtPath<ShopItemData>(DataDir + "/" + recipes[i].Name + ".asset");
                Texture2D old = null;
                string oldPath = OldArtPath(recipes[i].Name);
                if (!string.IsNullOrEmpty(oldPath) && File.Exists(oldPath))
                {
                    old = new Texture2D(2, 2);
                    old.LoadImage(File.ReadAllBytes(oldPath));
                    created.Add(old);
                }

                if (old == null)
                {
                    old = new Texture2D(8, 8);
                    var blank = new Color[64];
                    for (int k = 0; k < 64; k++) blank[k] = new Color(0.1f, 0.12f, 0.2f, 1f);
                    old.SetPixels(blank);
                    old.Apply();
                    created.Add(old);
                }

                pairs.Add(old);
                pairs.Add(heroes[i]);
                _ = item;
            }

            SaucerBuilder.Sheet(pairs, 8, 150, ReviewDir + "/Shop_Heroes_BeforeAfter.png", bg);
            foreach (Texture2D t in created) UnityEngine.Object.DestroyImmediate(t);
            report.Add("  sheets: " + ReviewDir + "/Shop_Heroes_20.png, Shop_Icons.png, Shop_Nav_States.png, Shop_Heroes_BeforeAfter.png");
        }

        /// <summary>The V1 art path of a package: from the rollback list when V2 was already applied, else the asset.</summary>
        private static string OldArtPath(string itemName)
        {
            string log = ReviewDir + "/ShopArt_V1_paths.txt";
            if (File.Exists(log))
            {
                string line = File.ReadAllLines(log).FirstOrDefault(l => l.StartsWith(itemName + " art "));
                if (line != null)
                {
                    string rest = line.Substring((itemName + " art ").Length);
                    int bar = rest.IndexOf(" |", StringComparison.Ordinal);
                    return bar >= 0 ? rest.Substring(0, bar) : rest;
                }
            }

            var item = AssetDatabase.LoadAssetAtPath<ShopItemData>(DataDir + "/" + itemName + ".asset");
            string path = item != null && item.Art != null ? AssetDatabase.GetAssetPath(item.Art) : null;
            return path != null && path.StartsWith(HeroDir) ? null : path;
        }

        private static Texture2D Load(Sprite s)
        {
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(s)));
            return t;
        }

        private static Texture2D Compose(Texture2D tab, Texture2D icon)
        {
            const int n = 160;
            var o = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c = tab.GetPixelBilinear((x + 0.5f) / n, (y + 0.5f) / n);
                float u = (x - n * 0.14f) / (n * 0.72f), v = (y - n * 0.2f) / (n * 0.72f);
                if (u >= 0f && v >= 0f && u <= 1f && v <= 1f) c = Over(c, icon.GetPixelBilinear(u, v));
                o[x + y * n] = c;
            }

            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.SetPixels(o);
            t.Apply();
            return t;
        }
    }
}
