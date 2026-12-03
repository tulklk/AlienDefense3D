using System.Collections.Generic;
using System.IO;
using AlienDefense.Mail;
using AlienDefense.Meta;
using AlienDefense.UI;

using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Mail;
using AlienDefense.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Mail
{
    /// <summary>AlienDefense/LiveOps/Build Galactic Mail Center (UI + data). Builds:
    /// - data: Data/Mail/MailCatalog.asset (category icons reuse approved project art, banners from MailArtBuilder),
    ///   two real bundled mails WITHOUT rewards (rewards need owner approval) and the development samples (mock economy,
    ///   Editor / development builds only), linked into MetaContentCatalog;
    /// - MainMenu: the Mail shortcut on the Play panel (bottom right, count badge) and the full-screen MailCenterPanel
    ///   (inbox with All / Unread / Rewards, cards, footer; detail with banner, contents, rewards, claim, expiry, previous /
    ///   next, delete; confirm / summary dialogs, toast), wired to MailCenterPresenter + MainMenuPresenter.
    /// Deterministic and idempotent: the panel and shortcut are rebuilt from scratch; admin-edited definitions are kept.
    /// Refuses in Play mode.</summary>
    public static class MailCenterBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string DataDir = "Assets/_Game/Data/Mail";
        public const string CatalogPath = DataDir + "/MailCatalog.asset";
        public const string DefinitionDir = DataDir + "/Definitions";
        private const string MetaContentPath = "Assets/_Game/Data/Meta/MetaContentCatalog.asset";
        private const string PanelName = "MailCenterPanel";
        private const string ShortcutName = "MailShortcut";
        private const int SortingOrder = 410; // above the 400 popups: the mailbox is a full-screen layer

        private static readonly Color Light = new Color(0.62f, 0.84f, 0.98f, 1f);

        // UI V2 inbox card geometry (canvas units, 1080x2280 match-height canvas)
        public const float CardHeight = 200f;
        public const float CardIconZone = 186f;  // left: 140 icon + margins
        public const float CardRightZone = 216f; // right: reserved for gift / check / Expired / Processing (+ optional glyph)
        private static readonly Color Navy = new Color(0.05f, 0.12f, 0.3f, 1f);
        private static readonly Color Cyan = new Color(0.45f, 0.92f, 1f, 1f);

        [MenuItem("AlienDefense/LiveOps/Build Galactic Mail Center (UI + data)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[MailCenter] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build());
        }

        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var report = new List<string> { "[MailCenter]" };
            MailArtBuilder.Art art = MailArtBuilder.Build();
            report.Add("  art: " + MailArtBuilder.Dir + " (procedural placeholders: holo icon, glyphs); banners: " + MailArtBuilder.BannerDir + " (official, read only)");
            MailCatalog catalog = BuildData(art, report);
            report.Add("  " + BuildUi(art, catalog));
            report.Add("  " + ExportItemCatalog());
            AssetDatabase.SaveAssets();
            return string.Join("\n", report);
        }

        /// <summary>UI V2 rebuild of the Mail screen + shortcut only (no catalog definitions, no item export). Edit mode only;
        /// owner PNGs are kept by MailArtBuilder; the catalog artwork is rebound by exact file name.</summary>
        [MenuItem("AlienDefense/LiveOps/Rebuild Galactic Mail UI only (V2)")]
        public static string BuildUiOnly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            MailArtBuilder.Art art = MailArtBuilder.Build();
            var catalog = AssetDatabase.LoadAssetAtPath<MailCatalog>(CatalogPath);
            if (catalog == null) return "ABORT: MailCatalog missing - run the full builder once";
            string r = BuildUi(art, catalog);
            MailArtwork.Rebind(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("[MailCenter] " + r);
            return r;
        }

        // ================================================================== data

        private static MailCatalog BuildData(MailArtBuilder.Art art, List<string> report)
        {
            Directory.CreateDirectory(DefinitionDir);
            var catalog = AssetDatabase.LoadAssetAtPath<MailCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<MailCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            var icons = new Dictionary<MailCategory, string>
            {
                { MailCategory.System, "Assets/_Game/Art/UI/Profile/T_Prof_IconGear.png" },
                { MailCategory.Welcome, MailArtBuilder.Dir + "/T_Mail_Envelope.png" },
                { MailCategory.DeveloperUpdate, "Assets/_Game/Art/Shop/CampaignPackage/22_item_wrench.png" },
                { MailCategory.PatchNotes, "Assets/_Game/Art/UI/Galactic/Gal_Missions.png" },
                { MailCategory.Maintenance, "Assets/_Game/Art/Shop/CampaignPackage/23_item_gear.png" },
                { MailCategory.EventRewards, "Assets/_Game/Art/Sprite/MainMenu/Reward/chest.png" },
                { MailCategory.DailyLogin, "Assets/_Game/Art/Sprite/MainMenu/Defense/card/icon_calendar.png" },
                { MailCategory.Compensation, "Assets/_Game/Art/Shop/SpecialOffer/2.png" },
                { MailCategory.CampaignRewards, "Assets/_Game/Art/UI/Galactic/Ic_Victory.png" },
                { MailCategory.RankingRewards, "Assets/_Game/Art/UI/Galactic/Gal_Trophy.png" },
                { MailCategory.SeasonRewards, "Assets/_Game/Art/UI/Galactic/Gal_Medal_Gold.png" },
                { MailCategory.ClanRewards, "Assets/_Game/Art/UI/Galactic/Gal_Icon_Shield.png" },
                { MailCategory.SocialGift, "Assets/_Game/Art/UI/Galactic/Soc_GiftChest.png" },
                { MailCategory.Receipt, MailArtBuilder.Dir + "/T_Mail_Receipt.png" },
                { MailCategory.SystemGift, "Assets/_Game/Art/Shop/SpecialOffer/2.png" },
            };
            var frames = new Dictionary<MailCategory, string>
            {
                { MailCategory.System, "5C7CA8" }, { MailCategory.Welcome, "3FA9F5" }, { MailCategory.DeveloperUpdate, "7A5CE0" },
                { MailCategory.PatchNotes, "3F7FE0" }, { MailCategory.Maintenance, "8A96AA" }, { MailCategory.EventRewards, "C04BD8" },
                { MailCategory.DailyLogin, "2FC1D8" }, { MailCategory.Compensation, "3FBF8F" }, { MailCategory.CampaignRewards, "6BBF4A" },
                { MailCategory.RankingRewards, "E0A62B" }, { MailCategory.SeasonRewards, "8E3CC9" }, { MailCategory.ClanRewards, "C93C4A" },
                { MailCategory.SocialGift, "FF7AC2" }, { MailCategory.Receipt, "4F8EB0" }, { MailCategory.SystemGift, "B04BE0" },
            };

            var so = new SerializedObject(catalog);
            SerializedProperty cats = so.FindProperty("_categories");
            cats.arraySize = icons.Count;
            int i = 0;
            foreach (KeyValuePair<MailCategory, string> kv in icons)
            {
                SerializedProperty e = cats.GetArrayElementAtIndex(i++);
                e.FindPropertyRelative("Category").intValue = (int)kv.Key;
                e.FindPropertyRelative("Icon").objectReferenceValue = SpriteAt(kv.Value);
                e.FindPropertyRelative("Banner").objectReferenceValue = art.Banners[kv.Key]; // official art or empty (visual fallback)
                e.FindPropertyRelative("Frame").colorValue = Hex(frames[kv.Key]);
            }

            so.FindProperty("_defaultIcon").objectReferenceValue = art.Envelope;
            so.FindProperty("_defaultBanner").objectReferenceValue = art.Banners[MailCategory.System];
            so.ApplyModifiedPropertiesWithoutUndo();
            MailArtwork.Rebind(catalog); // owner category / status artwork by exact file name (empty slot = code fallback)

            // real bundled mail: content only, no attachments (reward amounts / expiry need the owner)
            var mails = new List<MailDefinition>
            {
                Definition("mail_welcome_commander", MailCategory.Welcome, MailDefinitionStatus.Published, false, 10, false, "Galactic Command",
                    "Welcome, Commander!", "Your saucer is fuelled and the base is waiting for orders.",
                    "<b>Welcome to Alien Defense, Commander!</b>\n\nGalactic Command is glad to have you aboard. Your saucer is fuelled, the base is online and the zombie hordes are already marching on the colonies.\n\n<color=#FFD24A><b>Your first orders</b></color>\n- Build towers along the enemy route and upgrade them between waves.\n- Use your saucer's tractor beam to lift scrap and energy from the battlefield.\n- Return to the base to research, evolve your UFO and expand the colony.\n\nThis mailbox keeps announcements, event results and rewards in one place. Check it after every mission!",
                    "2026-01-01T00:00:00Z", null),
                Definition("mail_update_2026_11", MailCategory.PatchNotes, MailDefinitionStatus.Published, false, 5, false, "Development Team",
                    "Update: Galactic Shop & Mail", "A new Shop, Special Offers, Premium and this mailbox.",
                    "<b>Update - November 2026</b>\n\n<color=#FF9B4A><b>Galactic Shop:</b></color> every tab was redrawn - Construction Queue, Campaign Packs, Crystals, Resource Packs, Weekly / Monthly Cards and Premium.\n\n<color=#FF9B4A><b>Special Offers:</b></color> the Base Special Pack with a free daily gift box, a weekly purchase limit and a tower of your choice.\n\n<color=#FF9B4A><b>Galactic Mail:</b></color> announcements, event results and rewards now arrive here. Use <b>Read &amp; Claim All</b> to collect everything at once.\n\n<color=#7CF0FF><b>Improvements:</b></color> clearer reward tiles, centred Premium panel and many layout fixes.\n\nThank you for defending the galaxy!",
                    "2026-11-30T00:00:00Z", null),
            };

            // development samples (mock economy, never in release builds)
            mails.Add(Sample("dev_sample_daily_login", MailCategory.DailyLogin, "Daily Login Rewards", "Here are the rewards you did not claim.",
                "The <b>Daily Login</b> event is over.\nHere are the rewards you did not claim.", "2026-11-30T08:00:00Z", "2026-12-30T08:00:00Z",
                A(MailAttachmentType.Gems, 200), A(MailAttachmentType.Item, 50, "volt_drip"), A(MailAttachmentType.Item, 2, "key_equipment"), A(MailAttachmentType.Item, 1, "key_artifact_epic"), A(MailAttachmentType.Item, 5, "speedup_5m")));
            mails.Add(Sample("dev_sample_event_completed", MailCategory.EventRewards, "Zombie Invasion Completed", "Your event rewards are ready.",
                "The <b>Zombie Invasion</b> event has ended. Great defending, Commander!\nYour earned rewards are attached below.", "2026-11-29T12:00:00Z", "2026-12-29T12:00:00Z",
                A(MailAttachmentType.Coins, 5000), A(MailAttachmentType.Gems, 30), A(MailAttachmentType.PlayerXp, 250)));
            mails.Add(Sample("dev_sample_season_results", MailCategory.SeasonRewards, "Galactic Season Results", "Season 1 has ended - here is your reward.",
                "<b>Galactic Season 1</b> is over.\nYou finished in <color=#FFD24A>Gold League</color>. Thank you for playing!", "2026-11-28T00:00:00Z", null,
                A(MailAttachmentType.Gems, 100), A(MailAttachmentType.Item, 10, "card_ufo")));
            mails.Add(Sample("dev_sample_maintenance", MailCategory.Maintenance, "Scheduled Maintenance", "Servers will be updated on December 3.",
                "Galactic servers will be under maintenance on <b>December 3, 2026 from 02:00 to 04:00 UTC</b>.\nOnline features (events, rankings, friends) are unavailable during that time.", "2026-11-27T00:00:00Z", null));
            mails.Add(Sample("dev_sample_compensation", MailCategory.Compensation, "Sorry for the Trouble", "A small gift from the support team.",
                "We are sorry for the connection issues during the last event. Please accept this gift from the support team.", "2026-11-26T00:00:00Z", "2026-12-26T00:00:00Z",
                A(MailAttachmentType.Gems, 50)));
            mails.Add(Sample("dev_sample_expired", MailCategory.EventRewards, "Expired Transmission", "These rewards were not claimed in time.",
                "This transmission expired before its rewards were claimed.", "2026-10-01T00:00:00Z", "2026-10-31T00:00:00Z",
                A(MailAttachmentType.Coins, 1000)));
            mails.Add(Sample("dev_sample_long", MailCategory.DeveloperUpdate, "Long Transmission", "A very long message to test scrolling.",
                LongBody(), "2026-11-25T00:00:00Z", null));
            mails.Add(Sample("dev_sample_invalid", MailCategory.System, "Invalid Attachment (QA)", "Contains an item id that does not exist.",
                "QA sample: the attachment below references an unknown item and must NOT be claimable.", "2026-11-24T00:00:00Z", null,
                A(MailAttachmentType.Item, 1, "qa_unknown_item")));

            var cso = new SerializedObject(catalog);
            SerializedProperty list = cso.FindProperty("_mails");
            list.arraySize = mails.Count;
            for (int m = 0; m < mails.Count; m++) list.GetArrayElementAtIndex(m).objectReferenceValue = mails[m];
            cso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);

            var meta = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>(MetaContentPath);
            if (meta != null)
            {
                var mso = new SerializedObject(meta);
                mso.FindProperty("_mail").objectReferenceValue = catalog;
                mso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(meta);
            }

            report.Add("  data: " + CatalogPath + " (" + mails.Count + " definitions: 2 real without rewards, " + (mails.Count - 2) +
                       " dev samples), local rewards approved=" + catalog.LocalRewardsApproved + ", linked to MetaContentCatalog=" + (meta != null));
            return catalog;
        }

        private static MailAttachment A(MailAttachmentType t, int n, string id = null) => new MailAttachment(t, n, id);

        private static string LongBody()
        {
            var sb = new System.Text.StringBuilder("<b>Long transmission (QA)</b>\n\n");
            for (int i = 1; i <= 12; i++)
            {
                sb.Append("<color=#FF9B4A><b>Section ").Append(i).Append(":</b></color> ")
                  .Append("This paragraph checks wrapping, scrolling and readability of long developer notes in the mail detail screen. ")
                  .Append("It contains <b>bold</b>, <i>italic</i> and <color=#7CF0FF>coloured</color> words.\n\n");
            }

            sb.Append("Unsafe tags are shown as text: <link=\"x\">link</link> <sprite=0>");
            return sb.ToString();
        }

        private static MailDefinition Sample(string id, MailCategory cat, string subject, string preview, string body, string deliver, string expires,
            params MailAttachment[] att) =>
            Definition(id, cat, MailDefinitionStatus.Published, true, 0, false, "Galactic Command (QA)", subject, preview, body, deliver, expires, att);

        /// <summary>Creates a definition, or - for builder-owned development samples only - refreshes it. Real mail edited
        /// in the admin window is never overwritten.</summary>
        private static MailDefinition Definition(string id, MailCategory cat, MailDefinitionStatus status, bool sample, int priority, bool pinned,
            string sender, string subject, string preview, string body, string deliver, string expires, params MailAttachment[] att)
        {
            string path = DefinitionDir + "/Mail_" + id + ".asset";
            var d = AssetDatabase.LoadAssetAtPath<MailDefinition>(path);
            bool isNew = d == null;
            if (isNew)
            {
                d = ScriptableObject.CreateInstance<MailDefinition>();
                AssetDatabase.CreateAsset(d, path);
            }
            else if (!sample)
            {
                return d;
            }

            var so = new SerializedObject(d);
            so.FindProperty("_mailId").stringValue = id;
            so.FindProperty("_templateId").stringValue = sample ? "dev_sample" : "bundled";
            so.FindProperty("_category").intValue = (int)cat;
            so.FindProperty("_status").intValue = (int)status;
            so.FindProperty("_devSample").boolValue = sample;
            so.FindProperty("_sender").stringValue = sender;
            so.FindProperty("_subject").stringValue = subject;
            so.FindProperty("_previewText").stringValue = preview;
            so.FindProperty("_body").stringValue = body;
            so.FindProperty("_priority").intValue = priority;
            so.FindProperty("_pinned").boolValue = pinned;
            so.FindProperty("_deliverAtUtc").stringValue = deliver ?? string.Empty;
            so.FindProperty("_expiresAtUtc").stringValue = expires ?? string.Empty;
            SerializedProperty a = so.FindProperty("_attachments");
            a.arraySize = att.Length;
            for (int i = 0; i < att.Length; i++)
            {
                SerializedProperty e = a.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Type").intValue = (int)att[i].Type;
                e.FindPropertyRelative("ItemId").stringValue = att[i].ItemId ?? string.Empty;
                e.FindPropertyRelative("Amount").intValue = att[i].Amount;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(d);
            return d;
        }

        // ================================================================== UI

        private static string BuildUi(MailArtBuilder.Art art, MailCatalog catalog)
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject canvasGo = GameObject.Find("Canvas");
            var menuPresenter = Object.FindFirstObjectByType<MainMenuPresenter>(FindObjectsInactive.Include);
            var shell = Object.FindFirstObjectByType<MenuShellPresenter>(FindObjectsInactive.Include);
            if (canvasGo == null || menuPresenter == null) return "ABORT: MainMenu Canvas / MainMenuPresenter not found";
            Transform canvas = canvasGo.transform;
            Transform old = canvas.Find(PanelName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // ---- root
            RectTransform root = Stretch(Node(canvas, PanelName));
            MakeOverlayCanvas(root.gameObject, SortingOrder);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            Image backdrop = Image(root, "Backdrop", art.Background, Color.white, false, true);
            Stretch(backdrop.rectTransform);
            backdrop.preserveAspect = false;
            // UI V2: the shop pattern is TILED small and very faint (it was stretched full-screen: huge, high-contrast
            // silhouettes), plus two soft holographic glows. Low contrast behind the content; no extra camera.
            Image pattern = Image(root, "Pattern", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Shop/T_Shop_Pattern.png"), new Color(0.7f, 0.8f, 1f, 0.016f), false, false);
            Stretch(pattern.rectTransform);
            pattern.type = UnityEngine.UI.Image.Type.Tiled;
            pattern.pixelsPerUnitMultiplier = 1.5f; // smaller tiles (the source texture is a full-screen pattern)
            Image glowTop = Image(root, "HoloGlowTop", Kit("Kit_Glow"), new Color(0.35f, 0.85f, 1f, 0.10f), false, false);
            Place(glowTop.rectTransform, new Vector2(0.5f, 1f), new Vector2(-260f, -520f), new Vector2(1300f, 1100f));
            Image glowBottom = Image(root, "HoloGlowBottom", Kit("Kit_Glow"), new Color(0.65f, 0.4f, 1f, 0.10f), false, false);
            Place(glowBottom.rectTransform, new Vector2(0.5f, 0f), new Vector2(300f, 520f), new Vector2(1300f, 1100f));
            RectTransform safe = Stretch(Node(root, "Safe"));
            safe.gameObject.AddComponent<SafeAreaFitter>();
            RectTransform window = Stretch(Node(safe, "Window"));
            var view = root.gameObject.AddComponent<MailCenterView>();
            view.RootGroup = group;
            view.Window = window;

            BuildHeader(view, window, art);
            BuildInbox(view, window, art);
            BuildDetail(view, window, art);
            BuildDialogs(view, root, art);
            view.CoinIcon = SpriteAt("Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png");
            view.GemIcon = SpriteAt("Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png");
            view.XpIcon = SpriteAt("Assets/_Game/Art/Sprite/MainMenu/Avatar/strong.png");
            view.EnergyIcon = SpriteAt("Assets/_Game/Art/Sprite/MainMenu/Avatar/lightningicon.png");
            view.UnknownIcon = art.Envelope;
            root.gameObject.SetActive(false);

            // ---- shortcut on the Play panel (bottom right, above the bottom navigation)
            Transform playPanel = canvas.Find("SafeArea/MenuContentRoot/PlayPanel");
            MailShortcutView shortcut = BuildShortcut(playPanel != null ? playPanel : canvas.Find("SafeArea"), art);

            // ---- presenter next to MainMenuPresenter
            var presenter = menuPresenter.GetComponent<MailCenterPresenter>();
            if (presenter == null) presenter = menuPresenter.gameObject.AddComponent<MailCenterPresenter>();
            SetSerialized(presenter, "_view", view);
            SetSerialized(presenter, "_shortcut", shortcut);
            SetSerialized(presenter, "_menuShell", shell);
            SetSerialized(presenter, "_rewardFly", Object.FindFirstObjectByType<MainMenuRewardFlyPresenter>(FindObjectsInactive.Include));
            SetSerialized(menuPresenter, "_mailPresenter", presenter);
            EditorUtility.SetDirty(view);
            SettleScrollViews(root);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            return "ui: " + PanelName + " (sorting " + SortingOrder + ") + " + ShortcutName + " on " + (playPanel != null ? "PlayPanel" : "SafeArea") + ", presenter wired";
        }

        private static void BuildHeader(MailCenterView view, RectTransform window, MailArtBuilder.Art art)
        {
            Image bar = Image(window, "Header", Kit("Kit_Header_Blue"), new Color(0.75f, 0.85f, 1f, 1f), true, false);
            Top(bar.rectTransform, 0f, 190f, 0f);
            Image icon = Image(bar.transform, "Icon", art.MailHolo, Color.white, false, false);
            Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(110f, 4f), new Vector2(150f, 150f));
            TextMeshProUGUI title = Text(bar.transform, "Title", "GALACTIC MAIL", 66f, Color.white, TextAlignmentOptions.Left, "Fredoka_Title");
            Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(480f, 22f), new Vector2(560f, 80f));
            view.UnreadCounter = Text(bar.transform, "Unread", "All read", 38f, new Color(0.7f, 0.98f, 1f, 1f), TextAlignmentOptions.Left, "Fredoka_HUD", false);
            Place(view.UnreadCounter.rectTransform, new Vector2(0f, 0.5f), new Vector2(480f, -38f), new Vector2(560f, 46f));

            Image refresh = Image(bar.transform, "Refresh", Kit("Kit_Button_Blue"), Color.white, true, true);
            Place(refresh.rectTransform, new Vector2(1f, 0.5f), new Vector2(-250f, 0f), new Vector2(110f, 110f));
            Image refreshIcon = Image(refresh.transform, "Icon", art.Refresh, Color.white, false, false);
            Center(refreshIcon.rectTransform, new Vector2(0f, 6f), new Vector2(64f, 64f));
            view.RefreshButton = ButtonOn(refresh);
            Button close = CloseButton(bar.transform, Vector2.zero, 120f);
            Place((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(-100f, 0f), new Vector2(120f, 120f));
            view.CloseButton = close;

            Image status = Image(window, "StatusBar", Kit("Kit_Capsule"), new Color(0.02f, 0.05f, 0.15f, 0.85f), true, false);
            Top(status.rectTransform, 196f, 64f, 60f);
            view.StatusText = Text(status.transform, "Text", "Receiving transmissions...", 32f, Cyan, TextAlignmentOptions.Center, "Fredoka_HUD");
            Stretch(view.StatusText.rectTransform, 30f, 4f, 30f, 4f);
            view.StatusBar = status.gameObject;
            status.gameObject.SetActive(false);
        }

        private static void BuildInbox(MailCenterView view, RectTransform window, MailArtBuilder.Art art)
        {
            RectTransform inbox = Stretch(Node(window, "Inbox"));
            view.InboxPanel = inbox.gameObject;

            // tabs
            string[] tabs = { "All", "Unread", "Rewards" };
            view.TabSelected = Kit("Kit_Tab_Active");
            view.TabNormal = Kit("Kit_Tab_Idle");
            for (int i = 0; i < 3; i++)
            {
                Image tab = Image(inbox, "Tab_" + tabs[i], view.TabNormal, Color.white, true, true);
                Place(tab.rectTransform, new Vector2(0.5f, 1f), new Vector2(-330f + i * 330f, -322f), new Vector2(310f, 110f));
                view.TabButtons[i] = ButtonOn(tab);
                view.TabImages[i] = tab;
                view.TabLabels[i] = Text(tab.transform, "Label", tabs[i], 42f, Color.white, TextAlignmentOptions.Center, "Fredoka_Button");
                Stretch(view.TabLabels[i].rectTransform, 10f, 14f, 10f, 6f);
            }

            // list
            RectTransform scrollRt = Stretch(Node(inbox, "List"), 24f, 250f, 24f, 390f);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;
            RectTransform viewport = Stretch(Node(scrollRt, "Viewport"));
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            RectTransform content = Node(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var vl = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 20f;
            vl.padding = new RectOffset(10, 10, 14, 30);
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            view.ListScroll = scroll;
            view.ListContent = content;
            SlimScrollbar(scroll, 14f);
            view.CardTemplate = BuildCard(content, art);
            view.ShowMoreButton = Button(content, "ShowMore", "Kit_Button_Blue", "Show more", 40f, new Vector2(400f, 110f), out _);
            Fixed(view.ShowMoreButton.gameObject, 110f);
            view.ShowMoreButton.gameObject.SetActive(false);

            // empty state
            RectTransform empty = Node(inbox, "Empty");
            Center(empty, new Vector2(0f, 120f), new Vector2(900f, 700f));
            Image pedestalGlow = Image(empty, "PedestalGlow", Kit("Kit_Glow"), new Color(0.35f, 0.95f, 1f, 0.55f), false, false);
            Center(pedestalGlow.rectTransform, new Vector2(0f, -6f), new Vector2(470f, 150f));
            pedestalGlow.preserveAspect = false;
            view.EmptyGlow = pedestalGlow.rectTransform;
            Image courier = Image(empty, "Icon", art.MailHolo, Color.white, false, false);
            Center(courier.rectTransform, new Vector2(0f, 180f), new Vector2(400f, 400f));
            view.EmptyIcon = courier.rectTransform;
            view.EmptyTitle = Text(empty, "Title", "Your inbox is empty.", 54f, Color.white, TextAlignmentOptions.Center, "Fredoka_Title");
            Center(view.EmptyTitle.rectTransform, new Vector2(0f, -110f), new Vector2(880f, 80f));
            view.EmptyBody = Text(empty, "Body", "No new transmissions from Galactic Command.", 36f, Cyan, TextAlignmentOptions.Center, "Fredoka_HUD");
            Center(view.EmptyBody.rectTransform, new Vector2(0f, -190f), new Vector2(880f, 60f));
            view.EmptyState = empty.gameObject;
            empty.gameObject.SetActive(false);

            // footer
            Image footer = Image(inbox, "Footer", Kit("Kit_PanelInsetDark"), new Color(0.6f, 0.75f, 1f, 0.55f), true, false);
            Bottom(footer.rectTransform, 0f, 230f);
            // UI V2: the row spans -480..480 (fits the 1026-unit 20:9 canvas; MailRowFit still guards 21:9)
            view.BackButton = FooterButton(footer.transform, "Back", "Kit_Button_Blue", null, SpriteAt("Assets/_Game/Art/Shop/NavigationBar/Icon/7.png"), -390f, 180f, out _);
            view.DeleteAllReadButton = FooterButton(footer.transform, "DeleteAllRead", "Kit_Button_Blue", "Delete all read", art.Trash, -100f, 360f, out _);
            view.ClaimAllButton = FooterButton(footer.transform, "ReadClaimAll", "Kit_Button_Green", "Read & Claim all", art.EnvelopeOpen, 290f, 380f, out TextMeshProUGUI claimAllLabel);
            view.ClaimAllLabel = claimAllLabel;
            foreach (Button fb in new[] { view.BackButton, view.DeleteAllReadButton, view.ClaimAllButton }) fb.gameObject.AddComponent<CanvasGroup>(); // whole-button dim when disabled
            view.InboxScopeNote = Text(footer.transform, "ScopeNote", "Footer actions apply to the whole inbox.", 24f, Cyan, TextAlignmentOptions.Center, "Fredoka_HUD", false);
            Place(view.InboxScopeNote.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(900f, 30f));
            view.InboxScopeNote.gameObject.SetActive(false);
            inbox.gameObject.AddComponent<CanvasGroup>(); // tab / panel transitions
        }

        public static MailCardView BuildCard(RectTransform content, MailArtBuilder.Art art)
        {
            Image frame = Image(content, "MailCardTemplate", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Shop/T_Shop_PanelCyan.png"), Color.white, true, true);
            var le = frame.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = CardHeight;
            var cg = frame.gameObject.AddComponent<CanvasGroup>();
            var card = frame.gameObject.AddComponent<MailCardView>();
            Button b = ButtonOn(frame);
            var shadow = frame.gameObject.AddComponent<Shadow>(); // V3.1: soft drop shadow (one extra copy of the sliced mesh)
            shadow.effectColor = new Color(0.02f, 0.04f, 0.16f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -6f);

            Image tint = Image(frame.transform, "Fill", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Shop/T_Shop_PanelCyan.png"), Light, true, false);
            Stretch(tint.rectTransform, 8f, 8f, 8f, 8f);
            Image glow = Image(frame.transform, "UnreadGlow", Kit("Kit_Glow"), new Color(0.5f, 0.95f, 1f, 0.35f), false, false);
            Place(glow.rectTransform, new Vector2(0f, 0.5f), new Vector2(98f, 0f), new Vector2(240f, 240f));

            // UI V2 - three fixed zones built with anchors only (no runtime measuring):
            //   LEFT  icon zone (CardIconZone wide), CENTER flexible text column, RIGHT reserved indicator zone (CardRightZone wide).
            // The text column stretches with the card, so a reward / state indicator can never take the text width.
            Image accent = Image(frame.transform, "CategoryAccent", Kit("Kit_Dot"), Color.white, false, false);
            Place(accent.rectTransform, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(9f, 128f)); // category colour, left edge
            accent.preserveAspect = false;
            Image iconFrame = Image(frame.transform, "IconFrame", Kit("Kit_PanelInsetDark"), Color.white, true, false);
            Place(iconFrame.rectTransform, new Vector2(0f, 0.5f), new Vector2(98f, 0f), new Vector2(140f, 140f));
            Image icon = Image(iconFrame.transform, "Icon", art.Envelope, Color.white, false, false);
            Stretch(icon.rectTransform, 15f, 15f, 15f, 15f);
            icon.preserveAspect = true;

            RectTransform column = Node(frame.transform, "TextColumn");
            column.anchorMin = new Vector2(0f, 0f);
            column.anchorMax = new Vector2(1f, 1f);
            column.offsetMin = new Vector2(CardIconZone, 18f);
            column.offsetMax = new Vector2(-(CardRightZone + 8f), -18f); // 8-unit gap before the badge zone
            TextMeshProUGUI subject = CardText(column, "Subject", "Subject", 38f, Navy, 0f, 50f);
            subject.fontStyle = FontStyles.Bold;
            TextMeshProUGUI preview = CardText(column, "Preview", "Preview", 30f, new Color(0.14f, 0.24f, 0.44f), 56f, 42f);
            TextMeshProUGUI date = CardText(column, "Date", "2026-11-30 19:17", 28f, new Color(0.22f, 0.32f, 0.52f), 102f, 40f);

            RectTransform right = Node(frame.transform, "IndicatorZone");
            right.anchorMin = new Vector2(1f, 0f);
            right.anchorMax = new Vector2(1f, 1f);
            right.pivot = new Vector2(1f, 0.5f);
            right.sizeDelta = new Vector2(CardRightZone - 12f, 0f);
            right.anchoredPosition = new Vector2(-12f, 0f);
            // V3.1: one visual language for every state - a big icon over a coloured chip, same size and place for all four
            GameObject gift = StateChip(right, "Gift", SpriteAt(GiftSprite), Color.white, "Reward", "Kit_Button_Gold");
            GameObject check = StateChip(right, "Claimed", art.Check, Color.white, "Claimed", "Kit_Button_Green");
            GameObject expired = StateChip(right, "Expired", SpriteAt(ExpiredFallbackSprite), new Color(0.82f, 0.86f, 0.94f, 1f), "Expired", "Kit_Button_Gray");
            GameObject pending = StateChip(right, "Pending", art.Refresh, new Color(1f, 0.72f, 0.25f, 1f), "Processing", "Kit_Button_Purple");
            Image dot = Image(frame.transform, "UnreadDot", Kit("Kit_Badge"), new Color(0.95f, 0.18f, 0.2f, 1f), false, false);
            Place(dot.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(42f, 42f)); // inside the border
            TextMeshProUGUI bang = Text(dot.transform, "Mark", "!", 32f, Color.white, TextAlignmentOptions.Center, "Fredoka_Button", false);
            Stretch(bang.rectTransform);
            Image pin = Image(frame.transform, "Pinned", Kit("Kit_Capsule"), new Color(1f, 0.78f, 0.25f, 1f), true, false);
            Place(pin.rectTransform, new Vector2(0f, 1f), new Vector2(80f, -18f), new Vector2(130f, 40f));
            TextMeshProUGUI pinText = Text(pin.transform, "Text", "Pinned", 24f, Navy, TextAlignmentOptions.Center, "Plain", false);
            Stretch(pinText.rectTransform, 6f, 2f, 6f, 2f);

            var so = new SerializedObject(card);
            so.FindProperty("_button").objectReferenceValue = b;
            so.FindProperty("_group").objectReferenceValue = cg;
            so.FindProperty("_frame").objectReferenceValue = tint;
            so.FindProperty("_glow").objectReferenceValue = glow;
            so.FindProperty("_iconFrame").objectReferenceValue = iconFrame;
            so.FindProperty("_icon").objectReferenceValue = icon;
            so.FindProperty("_subject").objectReferenceValue = subject;
            so.FindProperty("_preview").objectReferenceValue = preview;
            so.FindProperty("_date").objectReferenceValue = date;
            so.FindProperty("_gift").objectReferenceValue = gift;
            so.FindProperty("_accent").objectReferenceValue = accent;
            so.FindProperty("_unreadDot").objectReferenceValue = dot.gameObject;
            so.FindProperty("_claimedCheck").objectReferenceValue = check;
            so.FindProperty("_expiredTag").objectReferenceValue = expired;
            so.FindProperty("_pendingTag").objectReferenceValue = pending;
            so.FindProperty("_pinnedTag").objectReferenceValue = pin.gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();
            frame.gameObject.SetActive(false);
            return card;
        }

        /// <summary>Mail Detail V2: banner -> subject / sender -> Contents -> Rewards (only with attachments) -> expiry ->
        /// Claim, all in one scroll; a separate mail navigation row (Previous / position / Next) and the Back / Delete footer
        /// stay fixed above the safe-area bottom.</summary>
        private static void BuildDetail(MailCenterView view, RectTransform window, MailArtBuilder.Art art)
        {
            RectTransform detail = Stretch(Node(window, "Detail"));
            view.DetailPanel = detail.gameObject;
            detail.gameObject.AddComponent<CanvasGroup>(); // open transition

            RectTransform scrollRt = Stretch(Node(detail, "Scroll"), 44f, DetailNavTop + DetailActionHeight + 14f, 44f, 210f);
            view.DetailScrollArea = scrollRt;
            view.DetailScrollBottom = DetailNavTop;
            view.ClaimAreaHeight = DetailClaimHeight;
            view.ExpiryAreaHeight = DetailExpiryHeight;
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 30f;
            RectTransform viewport = Stretch(Node(scrollRt, "Viewport"));
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            RectTransform content = Node(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var vl = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 20f;
            vl.padding = new RectOffset(0, 0, 10, 30);
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            view.DetailScroll = scroll;
            SlimScrollbar(scroll, 10f); // long mail: a visible cue that the panel scrolls

            // 1. category banner (4:1, cropped never stretched by MailArtworkBinder) + date capsule; nothing else covers the art
            Image bannerFrame = Image(content, "BannerFrame", Kit("Kit_PanelInsetDark"), new Color(0.55f, 0.85f, 1f, 1f), true, false);
            var frameLayout = bannerFrame.gameObject.AddComponent<MailBannerFrame>(); // height = width at 4:1 + border: the art is never cropped
            frameLayout.Aspect = 4f;
            frameLayout.Inset = 12f;
            RectTransform mask = Stretch(Node(bannerFrame.transform, "Mask"), 12f, 12f, 12f, 12f);
            mask.gameObject.AddComponent<RectMask2D>();
            Image banner = Image(mask, "Banner", art.Banners[MailCategory.Welcome] ?? art.Banners[MailCategory.System], Color.white, false, false);
            Stretch(banner.rectTransform);
            banner.preserveAspect = false;
            view.Banner = banner;
            Image dateCap = Image(bannerFrame.transform, "DateCapsule", Kit("Kit_Capsule"), new Color(0.02f, 0.05f, 0.18f, 0.6f), true, false);
            Place(dateCap.rectTransform, new Vector2(1f, 1f), new Vector2(-176f, -46f), new Vector2(316f, 56f));
            view.BannerDate = Text(dateCap.transform, "Date", "Nov 26, 2026", 32f, Color.white, TextAlignmentOptions.Center, "Fredoka_HUD", false);
            Stretch(view.BannerDate.rectTransform, 14f, 4f, 14f, 4f);

            // 2-3. category icon + subject (two lines max, fixed size) + sender
            RectTransform info = Node(content, "Info");
            Fixed(info.gameObject, 172f);
            Image iconFrame = Image(info, "IconFrame", Kit("Kit_PanelInsetDark"), Color.white, true, false);
            Place(iconFrame.rectTransform, new Vector2(0f, 1f), new Vector2(62f, -80f), new Vector2(124f, 124f));
            view.DetailIcon = Image(iconFrame.transform, "CategoryIcon", art.Envelope, Color.white, false, false);
            Stretch(view.DetailIcon.rectTransform, 14f, 14f, 14f, 14f);
            view.DetailIcon.preserveAspect = true;
            view.DetailSubject = Text(info, "Subject", "Subject", 42f, Color.white, TextAlignmentOptions.BottomLeft, "Fredoka_Title", false); // one line sits right above the sender; two lines fill the box
            StretchTop(view.DetailSubject.rectTransform, 146f, 0f, 2f, 116f); // two lines at 42
            view.DetailSubject.textWrappingMode = TextWrappingModes.Normal;
            view.DetailSubject.overflowMode = TextOverflowModes.Ellipsis;
            view.DetailSender = Text(info, "Sender", "From: Galactic Command", 34f, new Color(0.62f, 0.97f, 1f, 1f), TextAlignmentOptions.Left, "Fredoka_HUD", false);
            StretchTop(view.DetailSender.rectTransform, 146f, 0f, 120f, 50f); // a 34-pt line needs ~44 units

            // 4. contents
            SectionHeader(content, "ContentsHeader", "Contents");
            Image bodyBox = Image(content, "ContentsBox", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Shop/T_Shop_PanelCyan.png"), Light, true, false);
            var bodyLayout = bodyBox.gameObject.AddComponent<VerticalLayoutGroup>();
            bodyLayout.padding = new RectOffset(44, 44, 34, 40);
            bodyLayout.childControlWidth = bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandHeight = false;
            view.Body = Text(bodyBox.transform, "Body", "Body", 34f, Navy, TextAlignmentOptions.TopLeft, "Plain", false);
            view.Body.richText = true;
            view.Body.overflowMode = TextOverflowModes.Overflow;
            view.Body.lineSpacing = 14f;     // V3.1 readability
            view.Body.paragraphSpacing = 18f;
            view.BodyPanelColor = Light;    // rich-text colours are checked against this (MailRichTextContrast)

            // 5. rewards (hidden for mail without attachments); wraps into rows, never shrinks the tiles
            RectTransform rewards = Node(content, "RewardsSection");
            var rl = rewards.gameObject.AddComponent<VerticalLayoutGroup>();
            rl.spacing = 20f;
            rl.childControlWidth = rl.childControlHeight = true;
            rl.childForceExpandHeight = false;
            SectionHeader(rewards, "RewardsHeader", "Rewards");
            Image rewardBox = Image(rewards, "RewardsBox", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Shop/T_Shop_PanelCyan.png"), Light, true, false);
            var rbl = rewardBox.gameObject.AddComponent<VerticalLayoutGroup>();
            rbl.padding = new RectOffset(30, 30, 28, 28);
            rbl.childControlWidth = rbl.childControlHeight = true;
            RectTransform grid = Node(rewardBox.transform, "Grid");
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(150f, 150f);
            gl.spacing = new Vector2(20f, 20f);
            gl.childAlignment = TextAnchor.UpperCenter;
            view.RewardGrid = grid;
            view.RewardsSection = rewards.gameObject;
            view.RewardTemplate = RewardTemplate(view.transform);

            // 6-7. sticky action area just above the navigation row: expiry, then the primary Claim. The presenter sizes it to
            // what is shown (Claim only with rewards) and moves the scroll bottom with it, so the footer never covers content.
            RectTransform action = Node(detail, "ActionArea");
            action.anchorMin = new Vector2(0f, 0f);
            action.anchorMax = new Vector2(1f, 0f);
            action.pivot = new Vector2(0.5f, 0f);
            action.sizeDelta = new Vector2(0f, DetailActionHeight);
            action.anchoredPosition = new Vector2(0f, DetailNavTop);
            view.ActionArea = action;

            RectTransform expiry = Node(action, "ExpiryRow");
            expiry.anchorMin = new Vector2(0f, 1f);
            expiry.anchorMax = new Vector2(1f, 1f);
            expiry.pivot = new Vector2(0.5f, 1f);
            expiry.sizeDelta = new Vector2(0f, DetailExpiryHeight);
            expiry.anchoredPosition = Vector2.zero;
            view.ExpiryText = Text(expiry, "Text", "Expires in 6d 12h", 32f, Cyan, TextAlignmentOptions.Right, "Fredoka_HUD", false);
            Place(view.ExpiryText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-40f, 0f), new Vector2(640f, 56f));
            Image infoBtn = Image(expiry, "Info", Kit("Kit_Button_Blue"), Color.white, true, true);
            Place(infoBtn.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(330f, 0f), new Vector2(64f, 64f));
            TextMeshProUGUI glyph = Text(infoBtn.transform, "Glyph", "i", 40f, Color.white, TextAlignmentOptions.Center, "Fredoka_Button", false);
            Stretch(glyph.rectTransform, 0f, 4f, 0f, 0f);
            view.ExpiryInfoButton = ButtonOn(infoBtn);
            view.ExpiryRow = expiry.gameObject;

            view.ClaimButton = Button(action, "ClaimButton", "Kit_Button_Green", "Claim", 58f, new Vector2(560f, 146f), out TextMeshProUGUI claimLabel);
            Place((RectTransform)view.ClaimButton.transform, new Vector2(0.5f, 0f), new Vector2(0f, 73f), new Vector2(560f, 146f));
            view.ClaimLabel = claimLabel;
            view.ClaimImage = view.ClaimButton.GetComponent<Image>();
            view.ClaimSprite = Kit("Kit_Button_Green");
            view.ClaimedSprite = Kit("Kit_Button_Gray");

            // 8. mail navigation: its own fixed row (never next to the rewards), disabled at the ends of the current filter
            RectTransform nav = Node(detail, "MailNav");
            nav.anchorMin = new Vector2(0f, 0f);
            nav.anchorMax = new Vector2(1f, 0f);
            nav.pivot = new Vector2(0.5f, 0f);
            nav.sizeDelta = new Vector2(0f, DetailNavTop - 236f);
            nav.anchoredPosition = new Vector2(0f, 236f);
            view.PrevButton = NavButton(nav, "Prev", art.Arrow, -300f, true);
            view.NextButton = NavButton(nav, "Next", art.Arrow, 300f, false);
            view.NavPosition = Text(nav, "Position", "1 / 1", 42f, new Color(0.75f, 0.98f, 1f, 1f), TextAlignmentOptions.Center, "Fredoka_HUD", false);
            Center(view.NavPosition.rectTransform, Vector2.zero, new Vector2(360f, 60f));

            // 9. footer
            Image footer = Image(detail, "Footer", Kit("Kit_PanelInsetDark"), new Color(0.6f, 0.75f, 1f, 0.55f), true, false);
            Bottom(footer.rectTransform, 0f, 230f);
            view.DetailBackButton = FooterButton(footer.transform, "Back", "Kit_Button_Blue", null, SpriteAt("Assets/_Game/Art/Shop/NavigationBar/Icon/7.png"), -390f, 180f, out _);
            view.DeleteButton = FooterButton(footer.transform, "Delete", "Kit_Button_Blue", "Delete", art.Trash, -90f, 360f, out _);
            detail.gameObject.SetActive(false);
        }

        public const float DetailNavTop = 370f; // footer 230 + navigation row 140
        public const float DetailClaimHeight = 150f;
        public const float DetailExpiryHeight = 60f;
        public const float DetailActionHeight = DetailClaimHeight + DetailExpiryHeight;
        private const string GiftSprite = "Assets/_Game/Art/Shop/SpecialOffer/2.png";
        private const string ExpiredFallbackSprite = "Assets/_Game/Art/UI/ShopV2/Icons/Refill_Clock.png"; // until T_Mail_Expired exists

        /// <summary>V3.2 inbox state badge: ONE compact glossy pill (kit button colours) holding the state icon and its text
        /// (the text is always kept; owner glyph artwork replaces only the icon). Centred in the reserved right zone.</summary>
        private static GameObject StateChip(RectTransform zone, string name, Sprite icon, Color iconTint, string label, string chipKit)
        {
            RectTransform g = Stretch(Node(zone, name));
            Image cap = Image(g, "Chip", Kit(chipKit), Color.white, true, false);
            cap.pixelsPerUnitMultiplier = 2.2f; // the 54-px button borders fit a 60-unit pill
            Place(cap.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(202f, 58f));
            Image ic = Image(cap.transform, "Icon", icon, iconTint, false, false);
            Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(29f, 2f), new Vector2(40f, 40f));
            ic.preserveAspect = true;
            TextMeshProUGUI t = Text(cap.transform, "Text", label, 27f, Color.white, TextAlignmentOptions.Center, "Fredoka_SmallLabel", false);
            t.enableAutoSizing = true; // guard only: "Processing" never ellipsises, never below 23
            t.fontSizeMax = 27f;
            t.fontSizeMin = 23f;
            Stretch(t.rectTransform, 48f, 6f, 6f, 2f);
            return g.gameObject;
        }

        /// <summary>Slim cyan scrollbar on the right edge of a scroll view; hidden while the content fits.</summary>
        private static void SlimScrollbar(ScrollRect scroll, float outside)
        {
            var area = (RectTransform)scroll.transform;
            Image track = Image(area, "Scrollbar", Kit("Kit_Dot"), new Color(0.35f, 0.55f, 0.9f, 0.25f), false, true);
            RectTransform r = track.rectTransform;
            r.anchorMin = new Vector2(1f, 0f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(1f, 0.5f);
            r.sizeDelta = new Vector2(14f, -24f);
            r.anchoredPosition = new Vector2(outside, 0f);
            RectTransform sliding = Stretch(Node(track.transform, "SlidingArea"), 2f, 2f, 2f, 2f);
            Image handle = Image(sliding, "Handle", Kit("Kit_Dot"), new Color(0.45f, 0.92f, 1f, 0.95f), false, false);
            Stretch(handle.rectTransform);
            track.preserveAspect = handle.preserveAspect = false; // stretched dot = rounded bar
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            scroll.verticalScrollbarSpacing = 0f;
        }

        /// <summary>Blue kit button with an arrow glyph ("Icon"; the previous arrow is mirrored until T_Mail_ArrowLeft exists).</summary>
        private static Button NavButton(RectTransform row, string name, Sprite arrow, float x, bool mirrored)
        {
            Image bg = Image(row, name, Kit("Kit_Button_Blue"), Color.white, true, true);
            Center(bg.rectTransform, new Vector2(x, 0f), new Vector2(170f, 116f));
            Image icon = Image(bg.transform, "Icon", arrow, Color.white, false, false);
            Center(icon.rectTransform, new Vector2(0f, 6f), new Vector2(46f, 80f));
            icon.preserveAspect = true;
            if (mirrored) icon.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            Button b = ButtonOn(bg);
            ColorBlock colors = b.colors;
            colors.disabledColor = new Color(0.55f, 0.58f, 0.66f, 0.55f);
            b.colors = colors;
            return b;
        }

        /// <summary>ScrollRect runs in edit mode ([ExecuteAlways]) and sets its scrollbars (visibility, size, value) on the next
        /// editor frame; doing that once BEFORE saving keeps the saved scene equal to what it computes (no dirty scene afterwards).</summary>
        private static void SettleScrollViews(Transform root)
        {
            Canvas.ForceUpdateCanvases();
            System.Reflection.MethodInfo late = typeof(ScrollRect).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            foreach (ScrollRect sr in root.GetComponentsInChildren<ScrollRect>(true))
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)sr.transform);
                sr.Rebuild(CanvasUpdate.PostLayout);
                late?.Invoke(sr, null);
            }
        }

        private static Transform FindChildDeep(Transform root, string name)
        {
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }

            return null;
        }

        private static void StretchTop(RectTransform r, float left, float right, float top, float height)
        {
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.offsetMin = new Vector2(left, -top - height);
            r.offsetMax = new Vector2(-right, -top);
        }

        private static void BuildDialogs(MailCenterView view, RectTransform root, MailArtBuilder.Art art)
        {
            // confirm
            RectTransform confirm = Stretch(Node(root, "ConfirmDialog"));
            Image dim = Image(confirm, "Dim", null, new Color(0f, 0f, 0.05f, 0.7f), false, true);
            Stretch(dim.rectTransform);
            Image win = Image(confirm, "Window", Kit("Kit_Panel"), Color.white, true, true);
            Center(win.rectTransform, Vector2.zero, new Vector2(880f, 600f));
            view.ConfirmTitle = Text(win.transform, "Title", "Delete Read Mail?", 54f, Color.white, TextAlignmentOptions.Center, "Fredoka_Title");
            Place(view.ConfirmTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(780f, 80f));
            view.ConfirmMessage = Text(win.transform, "Message", "", 36f, Color.white, TextAlignmentOptions.Center, "Fredoka_HUD");
            Place(view.ConfirmMessage.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(760f, 200f));
            view.ConfirmCancel = Button(win.transform, "Cancel", "Kit_Button_Gray", "Cancel", 44f, new Vector2(330f, 130f), out _);
            Place((RectTransform)view.ConfirmCancel.transform, new Vector2(0.5f, 0f), new Vector2(-190f, 110f), new Vector2(330f, 130f));
            view.ConfirmOk = Button(win.transform, "Ok", "Kit_Button_Red", "Delete", 44f, new Vector2(330f, 130f), out TextMeshProUGUI okLabel);
            view.ConfirmOkLabel = okLabel;
            Place((RectTransform)view.ConfirmOk.transform, new Vector2(0.5f, 0f), new Vector2(190f, 110f), new Vector2(330f, 130f));
            view.ConfirmDialog = confirm.gameObject;
            confirm.gameObject.SetActive(false);

            // reward summary
            RectTransform summary = Stretch(Node(root, "SummaryDialog"));
            Image sdim = Image(summary, "Dim", null, new Color(0f, 0f, 0.05f, 0.7f), false, true);
            Stretch(sdim.rectTransform);
            Image glow = Image(summary, "Rays", Kit("Kit_Rays"), new Color(1f, 0.9f, 0.5f, 0.35f), false, false);
            Center(glow.rectTransform, new Vector2(0f, 80f), new Vector2(1100f, 1100f));
            Image swin = Image(summary, "Window", Kit("Kit_PanelPurple"), Color.white, true, true);
            Center(swin.rectTransform, Vector2.zero, new Vector2(900f, 820f));
            Image plate = Image(swin.transform, "TitlePlate", Kit("Kit_Header_Blue"), new Color(0.8f, 0.88f, 1f, 1f), true, false);
            Place(plate.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(760f, 130f));
            view.SummaryTitle = Text(swin.transform, "Title", "Rewards Claimed!", 60f, Color.white, TextAlignmentOptions.Center, "Fredoka_Title", false);
            Place(view.SummaryTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(720f, 100f));
            view.SummaryMessage = Text(swin.transform, "Message", "", 34f, Color.white, TextAlignmentOptions.Center, "Fredoka_HUD");
            Place(view.SummaryMessage.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 260f), new Vector2(780f, 110f));
            RectTransform sgrid = Node(swin.transform, "Grid");
            Center(sgrid, new Vector2(0f, 60f), new Vector2(780f, 340f));
            var sgl = sgrid.gameObject.AddComponent<GridLayoutGroup>();
            sgl.cellSize = new Vector2(150f, 150f);
            sgl.spacing = new Vector2(24f, 24f);
            sgl.childAlignment = TextAnchor.MiddleCenter;
            view.SummaryGrid = sgrid;
            view.SummaryOk = Button(swin.transform, "Ok", "Kit_Button_Green", "OK", 60f, new Vector2(460f, 156f), out _);
            Place((RectTransform)view.SummaryOk.transform, new Vector2(0.5f, 0f), new Vector2(0f, 104f), new Vector2(460f, 156f));
            view.SummaryDialog = summary.gameObject;
            summary.gameObject.SetActive(false);

            // toast
            Image toast = Image(root, "Toast", Kit("Kit_Capsule"), new Color(0.03f, 0.07f, 0.2f, 0.92f), true, false);
            Place(toast.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 330f), new Vector2(940f, 110f));
            toast.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            view.ToastText = Text(toast.transform, "Text", "", 34f, Color.white, TextAlignmentOptions.Center, "Fredoka_HUD");
            Stretch(view.ToastText.rectTransform, 40f, 8f, 40f, 8f);
            view.Toast = toast.gameObject;
            toast.gameObject.SetActive(false);
        }

        private static MailShortcutView BuildShortcut(Transform parent, MailArtBuilder.Art art)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t.name == ShortcutName) Object.DestroyImmediate(t.gameObject); // one shortcut, wherever an older run put it
            }

            // UI V2: same visual language as the rail shortcuts (icon + outlined "RailLabel"), placed to the RIGHT of the
            // Start button with the Start button's own anchors, so it follows Start on every aspect ratio and never covers it,
            // the Daily Alien Directive below or the bottom navigation.
            const float w = 150f, h = 184f, gap = 18f;
            Transform play = FindChildDeep(parent, "PlayButton");
            Transform host = play != null ? play.parent : parent;
            Image hit = Image(host, ShortcutName, null, new Color(0f, 0f, 0f, 0f), false, true);
            if (play is RectTransform p)
            {
                // anchor on the Start button RIGHT edge (works for point and stretched anchors): x = offsetMax.x is that edge
                // relative to anchorMax.x; y = the button centre relative to the middle of its vertical anchors
                var anchor = new Vector2(p.anchorMax.x, (p.anchorMin.y + p.anchorMax.y) * 0.5f);
                float x = p.offsetMax.x + gap + w * 0.5f;
                float y = p.anchoredPosition.y + (0.5f - p.pivot.y) * p.sizeDelta.y - 50f; // below the objectives panel rect, above the directive
                Place(hit.rectTransform, anchor, new Vector2(x, y), new Vector2(w, h));
                hit.transform.SetSiblingIndex(p.GetSiblingIndex() + 1);
            }
            else
            {
                Place(hit.rectTransform, new Vector2(1f, 0f), new Vector2(-110f, 520f), new Vector2(w, h)); // fallback: above the directive
            }

            hit.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Button b = ButtonOn(hit);
            Image glow = Glow(hit.transform, "Glow", "Kit_Glow", new Vector2(0f, 18f), 190f, false);
            glow.color = new Color(0.45f, 0.95f, 1f, 0.4f);
            Image icon = Image(hit.transform, "Icon", art.MailHolo, Color.white, false, false);
            Center(icon.rectTransform, new Vector2(0f, 18f), new Vector2(136f, 136f));
            icon.preserveAspect = true;
            TextMeshProUGUI label = Text(hit.transform, "RailLabel", "Mail", 26f, Color.white, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(150f, 34f));

            Image badge = Image(hit.transform, "Badge", Kit("Kit_Badge"), new Color(0.95f, 0.18f, 0.2f, 1f), false, false);
            Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(-18f, -22f), new Vector2(58f, 58f));
            TextMeshProUGUI count = Text(badge.transform, "Count", "1", 36f, Color.white, TextAlignmentOptions.Center, "Fredoka_Button");
            Stretch(count.rectTransform, 2f, 4f, 2f, 0f);
            var badgeView = badge.gameObject.AddComponent<NotificationBadgeView>();
            var bso = new SerializedObject(badgeView);
            bso.FindProperty("_root").objectReferenceValue = badge.gameObject;
            bso.FindProperty("_countText").objectReferenceValue = count;
            bso.ApplyModifiedPropertiesWithoutUndo();
            badge.gameObject.SetActive(false);

            Image offline = Image(hit.transform, "Offline", Kit("Kit_Capsule"), new Color(0.35f, 0.38f, 0.45f, 0.95f), true, false);
            Place(offline.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(140f, 38f));
            TextMeshProUGUI offText = Text(offline.transform, "Text", "Offline", 24f, Color.white, TextAlignmentOptions.Center, "Fredoka_SmallLabel");
            Stretch(offText.rectTransform, 4f, 2f, 4f, 2f);
            offline.gameObject.SetActive(false);

            var view = hit.gameObject.AddComponent<MailShortcutView>();
            var so = new SerializedObject(view);
            so.FindProperty("_button").objectReferenceValue = b;
            so.FindProperty("_icon").objectReferenceValue = icon.rectTransform;
            so.FindProperty("_badge").objectReferenceValue = badgeView;
            so.FindProperty("_offlineMark").objectReferenceValue = offline.gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        // ================================================================== admin export

        /// <summary>Writes Backend/UGS/MailAdmin/item_catalog.json (id, name, rarity - no secrets) so the admin layer offers
        /// only real MetaItemCatalog ids, and reports ids the server allow-list (galactic_mail.js) does not grant yet.</summary>
        public static string ExportItemCatalog()
        {
            var items = AssetDatabase.LoadAssetAtPath<MetaItemCatalog>("Assets/_Game/Data/Meta/MetaItemCatalog.asset");
            if (items == null) return "item export: MetaItemCatalog missing";
            var sb = new System.Text.StringBuilder("[\n");
            int n = 0;
            foreach (MetaItemDefinition d in items.Items)
            {
                if (d == null || string.IsNullOrEmpty(d.Id)) continue;
                if (n++ > 0) sb.Append(",\n");
                // icon: the project-relative PNG path, only when the sprite is the whole texture (a sheet would show every
                // sprite). The local admin portal serves it read-only for the reward picker (Mail 3.0).
                string icon = string.Empty;
                if (d.Icon != null && d.Icon.texture != null)
                {
                    string iconPath = AssetDatabase.GetAssetPath(d.Icon.texture);
                    bool whole = Mathf.Approximately(d.Icon.rect.width, d.Icon.texture.width) && Mathf.Approximately(d.Icon.rect.height, d.Icon.texture.height);
                    if (whole && iconPath.StartsWith("Assets/_Game/", System.StringComparison.Ordinal) && iconPath.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
                    {
                        icon = iconPath.Replace("\"", string.Empty);
                    }
                }

                sb.Append("  {\"id\": \"").Append(d.Id).Append("\", \"name\": \"").Append((d.DisplayName ?? d.Id).Replace("\"", "'"))
                  .Append("\", \"rarity\": ").Append((int)d.Rarity).Append(", \"icon\": \"").Append(icon).Append("\"}");
            }

            sb.Append("\n]\n");
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Backend", "UGS", "MailAdmin", "item_catalog.json"));
            File.WriteAllText(path, sb.ToString());
            string script = File.ReadAllText(Path.Combine(Application.dataPath, "_Game", "UGS", "CloudCode", "galactic_mail.js"));
            int missing = 0;
            foreach (MetaItemDefinition d in items.Items)
            {
                if (d != null && !string.IsNullOrEmpty(d.Id) && !script.Contains("\"" + d.Id + "\"")) missing++;
            }

            return "item export: " + n + " items -> Backend/UGS/MailAdmin/item_catalog.json (" + missing + " not on the galactic_mail.js allow-list yet)";
        }

        // ================================================================== helpers

        private static ShopRewardIconView RewardTemplate(Transform holder)
        {
            GameObject source = PrefabUtility.LoadPrefabContents("Assets/_Game/Prefabs/UI/Shop/ShopHorizontalPackCard.prefab");
            try
            {
                ShopRewardIconView tile = source.GetComponentInChildren<ShopRewardIconView>(true);
                GameObject copy = Object.Instantiate(tile.gameObject, holder, false);
                copy.name = "RewardTileTemplate";
                ((RectTransform)copy.transform).sizeDelta = new Vector2(150f, 150f);
                copy.SetActive(false);
                return copy.GetComponent<ShopRewardIconView>();
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(source);
            }
        }

        /// <summary>Card text line: full width of the text column, fixed font size (no auto-size), one line, ellipsis only
        /// when the text really runs out of room.</summary>
        private static TextMeshProUGUI CardText(RectTransform column, string name, string text, float size, Color color, float top, float height)
        {
            TextMeshProUGUI t = Text(column, name, text, size, color, TextAlignmentOptions.Left, "Plain", false);
            RectTransform r = t.rectTransform;
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.offsetMin = new Vector2(0f, -top - height);
            r.offsetMax = new Vector2(0f, -top);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        private static void SectionHeader(Transform parent, string name, string title)
        {
            Image bar = Image(parent, name, Kit("Kit_Header_Blue"), new Color(0.55f, 0.75f, 0.95f, 1f), true, false);
            Fixed(bar.gameObject, 84f);
            TextMeshProUGUI t = Text(bar.transform, "Title", title, 42f, Color.white, TextAlignmentOptions.Center, "Fredoka_Title");
            Stretch(t.rectTransform, 20f, 8f, 20f, 4f);
        }

        private static Button FooterButton(Transform footer, string name, string sprite, string label, Sprite icon, float x, float width, out TextMeshProUGUI labelText)
        {
            Button b = Button(footer, name, sprite, label ?? string.Empty, 40f, new Vector2(width, 150f), out labelText);
            Place((RectTransform)b.transform, new Vector2(0.5f, 0.5f), new Vector2(x, 6f), new Vector2(width, 150f));
            if (icon != null)
            {
                Image ic = Image(b.transform, "Icon", icon, Color.white, false, false);
                bool iconOnly = string.IsNullOrEmpty(label);
                Place(ic.rectTransform, new Vector2(iconOnly ? 0.5f : 0f, 0.5f), new Vector2(iconOnly ? 0f : 70f, 8f), new Vector2(84f, 84f));
                if (!iconOnly && labelText != null) Stretch(labelText.rectTransform, 120f, 26f, 18f, 6f);
            }

            return b;
        }

        private static Button ButtonOn(Image img)
        {
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            img.gameObject.AddComponent<AlienDefense.UI.Kit.UiPressScale>();
            return b;
        }

        private static void Fixed(GameObject go, float h)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = h;
        }

        private static void Top(RectTransform rt, float top, float height, float side)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(side, -top - height);
            rt.offsetMax = new Vector2(-side, -top);
        }

        private static void Bottom(RectTransform rt, float bottom, float height)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(0f, bottom);
            rt.offsetMax = new Vector2(0f, bottom + height);
        }

        private static Sprite SpriteAt(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter imp && imp.textureType != TextureImporterType.Sprite)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Color Hex(string h) => ColorUtility.TryParseHtmlString("#" + h, out Color c) ? c : Color.white;
    }
}
