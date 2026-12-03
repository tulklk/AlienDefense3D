using System.Collections.Generic;
using System.Linq;
using AlienDefense.UI.Missions;
using AlienDefense.UI.Social;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Social
{
    /// <summary>FRIENDS PREMIUM UI V2.0 (2026-12-03): restyles the existing social screens IN PLACE with the kit the Player Profile
    /// and Edit Profile use (navy rounded window, glossy blue header with the red close inside, green selected / blue idle
    /// buttons, gold values): Friends Center + its row prefab, the public Player Profile, Social Privacy and the Hall of Honor.
    ///
    /// Objects, bindings, listeners, the five tabs and every rule (limits, rewards, privacy, ownership) stay as they are - only
    /// sprites, colours, sizes and positions change, plus a few presentation holders created once by name (row stat line and
    /// Energy reward, gift progress bar, Honor label). Absolute values: re-running gives the same result. Run by menu
    /// Social/UI 2 at its end; menu Social/UI 5 applies it alone.</summary>
    public static class SocialPremiumV2
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string RowPrefabPath = "Assets/_Game/Prefabs/UI/Social/SocialRow.prefab";
        private const string FriendsIcon = "Assets/_Game/Art/Sprite/MainMenu/Event/friend.png";
        private const string EnergyIcon = "Assets/_Game/Art/Sprite/MainMenu/Avatar/lightningicon.png";
        private const string TrophyIcon = "Assets/_Game/Art/GalacticRankings/CommonIcons/T_Ranking_Trophy.png";
        private const string WhiteCapsule = "Assets/_Game/Art/UI/Shop/T_Shop_Panel.png"; // white, tinted at runtime (Edit Profile rarity badge)
        private const string HonorArtworkPath = "Assets/_Game/Data/Meta/Missions/MissionArtworkCatalog.asset";

        private static readonly Color Navy = new Color(0.20f, 0.27f, 0.58f, 1f);
        private static readonly Color CardTint = new Color(0.55f, 0.68f, 1f, 1f);
        private static readonly Color RowTint = new Color(0.30f, 0.43f, 0.88f, 1f);
        private static readonly Color WellTint = new Color(0.06f, 0.11f, 0.30f, 0.9f);
        private static readonly Color ListWell = new Color(0.15f, 0.21f, 0.50f, 1f); // V2.1: lighter than the near-black inset
        private static readonly Color SoftButton = new Color(0.86f, 0.9f, 0.98f, 1f); // V2.1: secondary buttons a little less glossy
        private const string CoinIcon = "Assets/_Game/Art/Sprite/MainMenu/Avatar/coinicon.png";
        private const string ArtLibraryPath = "Assets/_Game/Data/Social/CosmeticArt.asset";
        private const string MissionIcons = "Assets/_Game/Art/GalacticMissions/MissionIcons/";

        /// <summary>Cosmetic frame overlay size for a portrait of this size (same rule as the Social / Cosmetics builders).</summary>
        private static float OverlayFor(float portrait) =>
            AssetDatabase.LoadAssetAtPath<CosmeticArtLibrary>(ArtLibraryPath) is CosmeticArtLibrary l && l.FrameGeometry >= 2
                ? AlienDefense.EditorTools.Cosmetics.CosmeticsUiBuilder.OverlayFor(portrait) : portrait * 256f / 156f;

        /// <summary>V2.2: the portrait sits INSIDE its cosmetic frame (it used to stick out above it once the box grew).</summary>
        private static void FitPortrait(Transform box, float inset, float boxSize)
        {
            if (Rt(box, "Portrait") is RectTransform p) Stretch(p, inset, inset, inset, inset);
            if (Rt(box, "CosmeticFrame") is RectTransform cf)
            {
                float o = OverlayFor(boxSize - inset * 2f);
                Center(cf, Vector2.zero, new Vector2(o, o));
            }
        }
        private const string GemIcon = "Assets/_Game/Art/Sprite/MainMenu/Avatar/diamondicon.png";
        private static readonly Color HeaderTint = new Color(0.8f, 0.88f, 1f, 1f);
        private static readonly Color Gold = new Color(1f, 0.84f, 0.36f, 1f);
        private static readonly Color Soft = new Color(0.86f, 0.93f, 1f, 1f);

        [MenuItem("AlienDefense/Social/UI 5. Friends Premium V2 (in place)", false, 205)]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[SocialPremiumV2] exit Play mode first");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("[SocialPremiumV2] " + Apply(scene));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static string Apply(Scene scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: Play mode";
            var notes = new List<string> { RowPrefab() };
            T Find<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(v => v.gameObject.scene == scene);

            FriendsCenterView center = Find<FriendsCenterView>();
            if (center != null) notes.Add(Restyle(center, FriendsCenter));
            PublicProfileView profile = Find<PublicProfileView>();
            if (profile != null) notes.Add(Restyle(profile, Profile));
            SocialPrivacyView privacy = Find<SocialPrivacyView>();
            if (privacy != null) notes.Add(Restyle(privacy, Privacy));
            AchievementCenterView honor = Find<AchievementCenterView>();
            if (honor != null) notes.Add(Restyle(honor, Honor));
            SocialMenuPresenter presenter = Find<SocialMenuPresenter>();
            if (presenter != null)
            {
                W(presenter, ("_honorArtwork", AssetDatabase.LoadAssetAtPath<MissionArtworkCatalog>(HonorArtworkPath)));
                // V2.1: one Friends sprite everywhere - rail, Profile tile, header and the social banners (was Soc_Friends)
                W(presenter, ("_friendsIcon", Art(FriendsIcon)));
                notes.Add("presenter: honor artwork wired");
            }

            if (presenter != null) RecordPrefabOverrides(presenter.transform);

            return "Friends Premium V2: " + string.Join("; ", notes);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>The panels are saved as prefabs (Social/UI 2) and a prefab instance cannot re-parent its children (the close
        /// button moves into the header): restyle the prefab asset itself, the scene instance follows. A plain scene object is
        /// restyled where it is.</summary>
        private static string Restyle<T>(T sceneView, System.Func<T, string> restyle) where T : Component
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(sceneView)) return restyle(sceneView);
            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(sceneView);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                T view = root.GetComponentInChildren<T>(true);
                string note = view != null ? restyle(view) : typeof(T).Name + " not in " + path;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return note + " (prefab)";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void RecordPrefabOverrides(Transform root)
        {
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
            {
                if (c != null && PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            }
        }

        /// <summary>Puts a right in front of b (same parent) only when it is behind it: stable on every re-run.</summary>
        private static void Before(Transform a, Transform b)
        {
            if (a.parent == b.parent && a.GetSiblingIndex() > b.GetSiblingIndex()) a.SetSiblingIndex(b.GetSiblingIndex());
        }

        private static void Skin(Image img, string kit, Color color, float ppu = 1f)
        {
            if (img == null) return;
            img.sprite = Kit(kit);
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppu;
            img.color = color;
        }

        private static Image Ensure(Transform parent, string name, Sprite sprite, Color color, bool sliced = true)
        {
            Image img = parent.Find(name) is Transform t ? t.GetComponent<Image>() : Image(parent, name, sprite, color, sliced);
            img.sprite = sprite;
            img.color = color;
            img.type = sliced && sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.preserveAspect = !sliced;
            img.raycastTarget = false;
            return img;
        }

        private static TMP_Text EnsureText(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align)
        {
            TMP_Text t = parent.Find(name) is Transform x ? x.GetComponent<TMP_Text>() : Text(parent, name, text, size, color, align, "Fredoka_HUD", false);
            t.text = text;
            Font(t, size, size * 0.6f, color);
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        private static void Font(TMP_Text t, float max, float min, Color color)
        {
            if (t == null) return;
            t.enableAutoSizing = true;
            t.fontSizeMax = max;
            t.fontSizeMin = min;
            t.color = color;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
        }

        private static TMP_Text Txt(Transform t, string path) => t != null && t.Find(path) is Transform x ? x.GetComponent<TMP_Text>() : null;

        private static Image Img(Transform t, string path) => t != null && t.Find(path) is Transform x ? x.GetComponent<Image>() : null;

        private static RectTransform Rt(Transform t, string path) => t != null ? t.Find(path) as RectTransform : null;

        /// <summary>y = distance of the centre from the parent's top edge.</summary>
        private static void Top(Transform parent, string path, float x, float y, float w, float h)
        {
            if (Rt(parent, path) is RectTransform r) Place(r, new Vector2(0.5f, 1f), new Vector2(x, -y), new Vector2(w, h));
        }

        private static Transform WindowOf(Component view, string closeField)
        {
            var close = new SerializedObject(view).FindProperty(closeField)?.objectReferenceValue as Component;
            Transform t = close != null ? close.transform : null;
            while (t != null && t.name != "Window") t = t.parent;
            return t;
        }

        /// <summary>Navy rounded window + glossy blue header across the top with the title centred, red close inside the header
        /// on the right and an optional back button / icon on the left.</summary>
        private static RectTransform Chrome(Transform window, Vector2 size, Button close, Button back, Sprite icon, float iconSize)
        {
            var w = (RectTransform)window;
            Skin(w.GetComponent<Image>(), "Kit_Panel", Navy, 0.6f);
            w.sizeDelta = size;
            foreach (string off in new[] { "Scanlines", "HeaderGlow", "Inner" })
            {
                if (w.Find(off) is Transform o) o.gameObject.SetActive(false);
            }

            var header = Rt(w, "Header");
            if (header == null) return null;
            Skin(header.GetComponent<Image>(), "Kit_Header_Blue", HeaderTint, 0.9f);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.offsetMin = new Vector2(16f, -156f);
            header.offsetMax = new Vector2(-16f, -16f);
            if (Txt(header, "Title") is TMP_Text title)
            {
                Font(title, 56f, 40f, Color.white);
                title.alignment = TextAlignmentOptions.Center;
                Stretch(title.rectTransform, 170f, 16f, 170f, 12f);
            }

            if (close != null)
            {
                close.transform.SetParent(header, false);
                Place((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(-74f, 2f), new Vector2(108f, 108f));
                close.transform.SetAsLastSibling();
            }

            if (back != null)
            {
                back.transform.SetParent(header, false);
                Place((RectTransform)back.transform, new Vector2(0f, 0.5f), new Vector2(74f, 2f), new Vector2(104f, 96f));
                Skin(back.GetComponent<Image>(), "Kit_Button_Blue", Color.white, 1f);
            }

            if (icon != null)
            {
                Image ic = w.Find("HeaderIcon") is Transform hi ? hi.GetComponent<Image>() : Ensure(header, "HeaderIcon", icon, Color.white, false);
                ic.sprite = icon;
                ic.preserveAspect = true;
                ic.raycastTarget = false;
                ic.transform.SetParent(header, false);
                Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(back != null ? 190f : 96f, 4f), new Vector2(iconSize, iconSize));
                if (Txt(header, "Title") is TMP_Text t2) Before(ic.transform, t2.transform);
            }

            return header;
        }

        private static void Card(Transform parent, string path, Color tint)
        {
            if (Img(parent, path) is Image i) Skin(i, "Kit_Panel", tint, 1.1f);
        }

        private static void KitButton(Transform parent, string path, string kit)
        {
            if (Img(parent, path) is Image i) Skin(i, kit, Color.white, 1f);
        }

        // ------------------------------------------------------------------ Friends Center

        private static string FriendsCenter(FriendsCenterView view)
        {
            var so = new SerializedObject(view);
            Transform w = WindowOf(view, "_close");
            if (w == null) return "center: window not found";
            Chrome(w, new Vector2(990f, 1980f), so.FindProperty("_close").objectReferenceValue as Button, null, Art(FriendsIcon), 150f);

            // status row: REFRESH (blue) - ONLINE pill - HONOR (gold) - PRIVACY (purple)
            Top(w, "Refresh", -360f, 200f, 180f, 72f);
            KitButton(w, "Refresh", "Kit_Button_Blue");
            Top(w, "Status", -86f, 200f, 346f, 66f);
            if (Img(w, "Status") is Image pill) Skin(pill, "Kit_PanelInsetDark", new Color(0.05f, 0.1f, 0.28f, 1f), 1.2f);
            if (Rt(w, "Honors") is RectTransform honors)
            {
                Top(w, "Honors", 186f, 200f, 182f, 72f);
                KitButton(w, "Honors", "Kit_Button_Gold");
                if (Img(honors, "Icon") is Image hi) Place(hi.rectTransform, new Vector2(0f, 0.5f), new Vector2(34f, 2f), new Vector2(44f, 44f));
                TMP_Text label = EnsureText(honors, "Label", "HONOR", 26f, new Color(0.33f, 0.16f, 0.02f, 1f), TextAlignmentOptions.Center);
                Stretch(label.rectTransform, 56f, 8f, 12f, 6f);
            }

            Top(w, "Privacy", 374f, 200f, 182f, 72f);
            KitButton(w, "Privacy", "Kit_Button_Purple");

            // identity card
            Top(w, "IdentityCard", 0f, 342f, 930f, 184f);
            Card(w, "IdentityCard", CardTint);
            if (Rt(w, "IdentityCard/Frame") is RectTransform idFrame)
            {
                if (Img(idFrame, "Back") is Image back) Stretch(back.rectTransform, 16f, 16f, 16f, 16f);
                Image cosmetic = Ensure(idFrame, "CosmeticFrame", null, Color.white, false);
                cosmetic.enabled = false;
                cosmetic.transform.SetAsLastSibling();
                FitPortrait(idFrame, 16f, 148f);
                W(view, ("_identityFrame", cosmetic), ("_identityPlainFrame", idFrame.GetComponent<Image>()));
            }

            // five tabs: green selected, blue idle, white labels (the green bar under the label is not needed any more)
            var tabs = so.FindProperty("_tabImages");
            for (int i = 0; i < tabs.arraySize; i++)
            {
                if (!(tabs.GetArrayElementAtIndex(i).objectReferenceValue is Image tab)) continue;
                Place(tab.rectTransform, new Vector2(0.5f, 1f), new Vector2(-370f + i * 185f, -494f), new Vector2(178f, 90f));
                tab.type = UnityEngine.UI.Image.Type.Sliced;
                tab.pixelsPerUnitMultiplier = 1f;
                tab.sprite = Kit(i == 0 ? "Kit_Button_Green" : "Kit_Button_Blue");
                if (tab.transform.Find("Mark") is Transform mark && mark.GetComponent<Image>() is Image mi) mi.enabled = false;
                if (Txt(tab.transform, "Label") is TMP_Text l)
                {
                    Font(l, 26f, 16f, Color.white);
                    Stretch(l.rectTransform, 8f, 14f, 8f, 10f);
                }
            }

            W(view, ("_tabActive", Kit("Kit_Button_Green")), ("_tabIdle", Kit("Kit_Button_Blue")), ("_friendsStateIcon", Art(FriendsIcon)));
            so.Update();
            so.FindProperty("_idleLabel").colorValue = Color.white;
            so.ApplyModifiedPropertiesWithoutUndo();

            // tools: larger search / filter, page buttons on the same kit sprites
            foreach (string tools in new[] { "FriendsTools", "AddTools", "RequestTools", "BlockedTools", "GiftTools" }) Top(w, tools, 0f, 600f, 930f, 92f);
            Transform ft = w.Find("FriendsTools"), at = w.Find("AddTools"), rt = w.Find("RequestTools"), gt = w.Find("GiftTools");
            if (Rt(ft, "Filter") is RectTransform filter) Center(filter, new Vector2(-140f, 0f), new Vector2(640f, 90f));
            if (Rt(ft, "Sort") is RectTransform sort) Center(sort, new Vector2(330f, 0f), new Vector2(262f, 90f));
            if (Rt(at, "Search") is RectTransform search) Center(search, new Vector2(-120f, 0f), new Vector2(682f, 92f));
            if (Rt(at, "SearchButton") is RectTransform go) Center(go, new Vector2(352f, 0f), new Vector2(222f, 92f));
            foreach (string page in new[] { "Received", "Sent" })
            {
                if (Img(rt, page) is Image p)
                {
                    Center(p.rectTransform, new Vector2(page == "Received" ? -232f : 232f, 0f), new Vector2(446f, 88f));
                    p.pixelsPerUnitMultiplier = 1f;
                }
            }

            foreach (var (page, x, width) in new[] { ("Send", -322f, 278f), ("Receive", -32f, 290f) })
            {
                if (Img(gt, page) is Image p)
                {
                    Center(p.rectTransform, new Vector2(x, 0f), new Vector2(width, 88f));
                    p.pixelsPerUnitMultiplier = 1f;
                }
            }

            if (Rt(gt, "Bulk") is RectTransform bulk) Center(bulk, new Vector2(320f, 0f), new Vector2(286f, 88f));
            foreach (Transform tl in new[] { ft, at, rt, gt })
            {
                if (tl == null) continue;
                foreach (TMP_InputField input in tl.GetComponentsInChildren<TMP_InputField>(true))
                {
                    if (input.GetComponent<Image>() is Image ib) Skin(ib, "Kit_PanelInsetDark", new Color(0.04f, 0.09f, 0.26f, 1f), 1.2f);
                    input.pointSize = 32f;
                }
            }

            // header line + daily gift bar
            Top(w, "HeaderLeft", -120f, 668f, 670f, 46f);
            Top(w, "HeaderRight", 306f, 668f, 300f, 46f);
            Font(Txt(w, "HeaderLeft"), 31f, 22f, Color.white);
            Image track = Ensure(w, "HeaderBar", Kit("Kit_PanelInsetDark"), new Color(0.03f, 0.07f, 0.2f, 1f));
            Place(track.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -700f), new Vector2(910f, 16f));
            Image fill = Ensure(track.transform, "Fill", Kit("Kit_Capsule") ?? Kit("Kit_Dot"), SocialText.Online);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0.4f, 1f);
            fill.rectTransform.offsetMin = new Vector2(2f, 2f);
            fill.rectTransform.offsetMax = new Vector2(-2f, -2f);
            track.gameObject.SetActive(false);
            W(view, ("_headerBar", track.gameObject), ("_headerBarFill", fill.rectTransform));
            if (Rt(w, "HeaderLeft") is RectTransform hl) Before(track.transform, hl);

            // body: navy well under the list
            if (Rt(w, "Body") is RectTransform body)
            {
                body.offsetMin = new Vector2(30f, 70f);
                body.offsetMax = new Vector2(-30f, -716f);
                if (Img(body, "Well") is Image well) Skin(well, "Kit_Panel", ListWell, 1.2f);
                if (body.GetComponentInChildren<SocialRecycledList>(true) is SocialRecycledList list)
                {
                    var lso = new SerializedObject(list);
                    lso.FindProperty("_rowHeight").floatValue = 176f; // the row prefab height
                    lso.FindProperty("_spacing").floatValue = 18f;    // V2.1: a little more air between cards
                    lso.ApplyModifiedPropertiesWithoutUndo();
                }

                if (Img(body, "State/Icon") is Image stateIcon)
                {
                    stateIcon.sprite = Art(FriendsIcon);
                    stateIcon.preserveAspect = true;
                    Center(stateIcon.rectTransform, new Vector2(0f, 150f), new Vector2(260f, 260f));
                }
            }

            if (Img(w, "OfflineStrip") is Image strip) Skin(strip, "Kit_PanelInsetDark", new Color(0.3f, 0.12f, 0.05f, 0.95f), 1.2f);
            return "center restyled (chrome, status row, 5 tabs, tools, gift bar, well)";
        }

        // ------------------------------------------------------------------ row prefab (Friends / Add / Requests / Blocked / Gifts)

        private static string RowPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(RowPrefabPath) == null) return "row prefab missing";
            GameObject root = PrefabUtility.LoadPrefabContents(RowPrefabPath);
            try
            {
                var rt = (RectTransform)root.transform;
                rt.sizeDelta = new Vector2(0f, 176f);
                Skin(root.GetComponent<Image>(), "Kit_Panel", RowTint, 1.2f);
                if (root.GetComponent<HorizontalLayoutGroup>() is HorizontalLayoutGroup row)
                {
                    row.padding = new RectOffset(18, 18, 0, 0);
                    row.spacing = 16f;
                }

                // bigger avatar
                if (rt.Find("Avatar") is RectTransform avatar && avatar.GetComponent<LayoutElement>() is LayoutElement ale)
                {
                    ale.preferredWidth = ale.minWidth = 140f;
                    ale.preferredHeight = ale.minHeight = 140f;
                    FitPortrait(avatar, 10f, 140f); // portrait 120, frame overlay sized for it
                    if (Rt(avatar, "Presence") is RectTransform dot) Place(dot, new Vector2(1f, 0f), new Vector2(-8f, 10f), new Vector2(42f, 42f));
                    if (Rt(avatar, "Presence/Dot") is RectTransform d2) Center(d2, Vector2.zero, new Vector2(30f, 30f));
                }

                // texts: name (white, large) / "Lv. 35 · Power 15.2K" (gold) / status
                Transform texts = rt.Find("Texts");
                if (texts != null)
                {
                    if (texts.GetComponent<LayoutElement>() is LayoutElement tle) tle.preferredHeight = tle.minHeight = 146f;
                    Top(texts, "NameLine", 0f, 28f, 0f, 52f);
                    if (Rt(texts, "NameLine") is RectTransform nl)
                    {
                        nl.anchorMin = new Vector2(0f, 1f);
                        nl.anchorMax = new Vector2(1f, 1f);
                        nl.sizeDelta = new Vector2(0f, 52f);
                        nl.anchoredPosition = new Vector2(0f, -2f);
                        nl.pivot = new Vector2(0.5f, 1f);
                    }

                    Font(Txt(texts, "NameLine/Name"), 38f, 24f, Color.white);
                    if (Txt(texts, "NameLine/Name") is TMP_Text name) name.fontStyle = FontStyles.Bold;
                    Font(Txt(texts, "NameLine/Tag"), 22f, 16f, new Color(0.72f, 0.82f, 0.96f, 1f));
                    if (Rt(texts, "StatLine") is RectTransform old) old.gameObject.SetActive(false);
                    TMP_Text stats = EnsureText(texts, "Stats", "Lv. 1  ·  Power 0", 32f, Gold, TextAlignmentOptions.Left);
                    stats.rectTransform.anchorMin = new Vector2(0f, 1f);
                    stats.rectTransform.anchorMax = new Vector2(1f, 1f);
                    stats.rectTransform.pivot = new Vector2(0.5f, 1f);
                    stats.rectTransform.sizeDelta = new Vector2(0f, 44f);
                    stats.rectTransform.anchoredPosition = new Vector2(0f, -55f);
                    if (Txt(texts, "Status") is TMP_Text status)
                    {
                        Font(status, 30f, 20f, status.color);
                        status.rectTransform.sizeDelta = new Vector2(0f, 40f);
                        status.rectTransform.anchoredPosition = new Vector2(0f, 4f);
                    }

                    W(root.GetComponent<SocialRowView>(), ("_statLine", stats));
                }

                // official Energy reward (+2) in front of the buttons (gift rows only)
                Transform reward = rt.Find("Reward");
                if (reward == null)
                {
                    reward = Node(rt, "Reward");
                    reward.gameObject.AddComponent<LayoutElement>();
                }

                var rle = reward.GetComponent<LayoutElement>();
                rle.preferredWidth = rle.minWidth = 132f;
                rle.preferredHeight = rle.minHeight = 90f;
                Image bolt = Ensure(reward, "Icon", Art(EnergyIcon), Color.white, false);
                Place(bolt.rectTransform, new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(68f, 68f));
                TMP_Text amount = EnsureText(reward, "Amount", "+2", 44f, Gold, TextAlignmentOptions.Left);
                amount.fontStyle = FontStyles.Bold;
                Place(amount.rectTransform, new Vector2(0f, 0.5f), new Vector2(100f, 0f), new Vector2(66f, 60f));
                if (rt.Find("Secondary") is Transform sec) Before(reward, sec);
                reward.gameObject.SetActive(false);
                W(root.GetComponent<SocialRowView>(), ("_rewardRoot", reward.gameObject), ("_rewardText", amount));

                // buttons
                foreach (var (path, wdt) in new[] { ("Secondary", 182f), ("Primary", 182f) })
                {
                    if (rt.Find(path) is Transform b && b.GetComponent<LayoutElement>() is LayoutElement ble)
                    {
                        ble.preferredWidth = ble.minWidth = wdt;
                        ble.preferredHeight = ble.minHeight = 88f;
                        if (Txt(b, "Label") is TMP_Text bl) Font(bl, 28f, 17f, Color.white);
                    }
                }

                if (Img(rt, "Secondary") is Image secImg) secImg.color = SoftButton; // the primary action keeps the full gloss
                if (Img(rt, "Menu") is Image menuImg) menuImg.color = SoftButton;
                if (rt.Find("Menu") is Transform menu && menu.GetComponent<LayoutElement>() is LayoutElement mle)
                {
                    mle.preferredWidth = mle.minWidth = 84f;
                    mle.preferredHeight = mle.minHeight = 88f;
                }

                PrefabUtility.SaveAsPrefabAsset(root, RowPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return "row prefab restyled (avatar 140, stat line, Energy reward)";
        }

        // ------------------------------------------------------------------ public Player Profile

        private static string Profile(PublicProfileView view)
        {
            var so = new SerializedObject(view);
            Transform w = WindowOf(view, "_close");
            if (w == null) return "profile: window not found";
            Chrome(w, new Vector2(960f, 1640f), so.FindProperty("_close").objectReferenceValue as Button, so.FindProperty("_back").objectReferenceValue as Button, null, 0f);
            if (Rt(w, "Content") is RectTransform content)
            {
                content.offsetMin = Vector2.zero;
                content.offsetMax = new Vector2(0f, -42f); // below the taller header
                Card(content, "Hero", CardTint);
                if (Img(content, "Hero/Rays") is Image rays) rays.color = new Color(0.4f, 0.8f, 1f, 0.16f);
                Card(content, "Details/CampaignBar", RowTint);
                for (int i = 0; i < 6; i++)
                {
                    Card(content, "Details/Stat_" + i, RowTint);
                    Font(Txt(content, "Details/Stat_" + i + "/Caption"), 25f, 18f, Soft);
                }

                if (Rt(content, "Hero/Frame") is RectTransform heroFrame) FitPortrait(heroFrame, 16f, 254f);
                string[] icons = { MissionIcons + "T_Mission_CampaignDefender.png", MissionIcons + "T_Mission_Ranking.png", MissionIcons + "T_Mission_ZombieHunter.png",
                    MissionIcons + "T_Mission_PerfectClear.png", "Assets/_Game/Art/GalacticRankings/Medals/T_Ranking_Medal_Gold.png", FriendsIcon };
                for (int i = 0; i < icons.Length; i++)
                {
                    if (Img(content, "Details/Stat_" + i + "/Icon") is Image ic && Art(icons[i]) is Sprite sp)
                    {
                        ic.sprite = sp;
                        ic.preserveAspect = true;
                        Center(ic.rectTransform, new Vector2(-158f, 0f), new Vector2(84f, 84f));
                    }
                }

                // combat power: icon on the left, caption + value as one left-aligned block beside it, vertically centred
                if (Rt(content, "Details/PowerCard") is RectTransform power)
                {
                    if (Rt(power, "Glow") is RectTransform pg) Center(pg, new Vector2(-330f, 0f), new Vector2(210f, 210f));
                    if (Rt(power, "Icon") is RectTransform pi) Center(pi, new Vector2(-330f, 0f), new Vector2(108f, 108f));
                    if (Txt(power, "Caption") is TMP_Text cap)
                    {
                        Font(cap, 26f, 18f, new Color(1f, 0.93f, 0.7f, 1f));
                        cap.alignment = TextAlignmentOptions.Left;
                        Center(cap.rectTransform, new Vector2(-34f, 34f), new Vector2(440f, 36f));
                    }

                    if (Txt(power, "Value") is TMP_Text val)
                    {
                        Font(val, 68f, 36f, Gold);
                        val.alignment = TextAlignmentOptions.Left;
                        Center(val.rectTransform, new Vector2(-34f, -20f), new Vector2(440f, 76f));
                    }
                }

                Font(Txt(content, "Hero/Name"), 50f, 28f, Color.white);
                Font(Txt(content, "Hero/Strap"), 24f, 16f, new Color(0.62f, 0.95f, 1f, 1f));
                if (Img(content, "Hero/TitlePlate") is Image plate)
                {
                    plate.sprite = Art(WhiteCapsule) ?? plate.sprite; // tinted with the title rarity at runtime
                    plate.type = UnityEngine.UI.Image.Type.Sliced;
                    plate.pixelsPerUnitMultiplier = 1f;
                    if (Txt(plate.transform, "Text") is TMP_Text pt)
                    {
                        Font(pt, 24f, 15f, Color.white);
                        pt.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
                    }
                }

                KitButton(content, "Hero/Honors", "Kit_Button_Purple");
                KitButton(content, "Hero/CodeLine/Copy", "Kit_Button_Blue");
                KitButton(content, "Block", "Kit_Button_Gray");
                Font(Txt(content, "Relation"), 29f, 20f, SocialText.Online);
            }

            return "profile restyled (chrome, hero, stat cards)";
        }

        // ------------------------------------------------------------------ Social Privacy

        private static string Privacy(SocialPrivacyView view)
        {
            var so = new SerializedObject(view);
            Transform w = WindowOf(view, "_close");
            if (w == null) return "privacy: window not found";
            Chrome(w, new Vector2(940f, 1360f), so.FindProperty("_close").objectReferenceValue as Button, null, null, 0f);
            Transform controls = w.Find("Controls");
            if (controls is RectTransform cr)
            {
                cr.offsetMin = Vector2.zero;
                cr.offsetMax = new Vector2(0f, -40f); // below the taller header
            }

            Top(w, "PublicName", 0f, 1002f, 860f, 196f);
            Top(w, "Spinner", -380f, 1158f, 70f, 70f);
            Top(w, "Status", 0f, 1158f, 660f, 84f);
            Top(w, "Retry", 0f, 1266f, 300f, 92f);
            for (int i = 0; i < 3; i++)
            {
                Card(controls, "Setting_" + i, RowTint);
                Font(Txt(controls, "Setting_" + i + "/Title"), 34f, 24f, Color.white);
                if (Txt(controls, "Setting_" + i + "/Desc") is TMP_Text d) d.color = Soft;
            }

            Card(controls, "Visibility", RowTint);
            Font(Txt(controls, "Visibility/Title"), 34f, 24f, Color.white);
            if (Txt(controls, "Visibility/Desc") is TMP_Text vd) vd.color = Soft;
            var vis = so.FindProperty("_visibilityImages");
            for (int i = 0; i < vis.arraySize; i++)
            {
                if (vis.GetArrayElementAtIndex(i).objectReferenceValue is Image img)
                {
                    img.type = UnityEngine.UI.Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = 1f;
                }
            }

            // EVERYONE / FRIENDS / PRIVATE use the Commander Profile buttons: green selected, blue idle
            W(view, ("_selected", Kit("Kit_Button_Green")), ("_idle", Kit("Kit_Button_Blue")));
            Card(w, "PublicName", RowTint);
            Font(Txt(w, "PublicName/Title"), 34f, 24f, Color.white);
            if (Txt(w, "PublicName/Desc") is TMP_Text nd) nd.color = Soft;
            KitButton(w, "PublicName/EditName", "Kit_Button_Blue");
            return "privacy restyled (chrome, cards, visibility buttons)";
        }

        // ------------------------------------------------------------------ Hall of Honor card V2.1

        /// <summary>Taller card (210 -> 244) with padding under the reward, larger requirement / progress text, the reward as
        /// official Coin / Gem icons with amounts, and a larger title preview plate.</summary>
        private static void HonorCard(Transform c)
        {
            if (c.GetComponent<LayoutElement>() is LayoutElement le) le.preferredHeight = le.minHeight = 244f;
            const float left = 220f; // text column left edge
            void FromLeft(string path, float y, bool top, float w, float h)
            {
                if (Rt(c, path) is RectTransform r) Place(r, new Vector2(0f, top ? 1f : 0f), new Vector2(left + w * 0.5f, top ? -y : y), new Vector2(w, h));
            }

            FromLeft("Title", 80f, true, 440f, 46f);
            Font(Txt(c, "Title"), 34f, 20f, Color.white);
            FromLeft("Description", 124f, true, 440f, 40f);
            Font(Txt(c, "Description"), 26f, 18f, Soft);
            FromLeft("Progress", 96f, false, 330f, 30f);
            if (Rt(c, "ProgressText") is RectTransform pt) Place(pt, new Vector2(0f, 0f), new Vector2(left + 340f + 70f, 96f), new Vector2(140f, 36f));
            Font(Txt(c, "ProgressText"), 27f, 18f, Gold);
            FromLeft("Reward", 40f, false, 560f, 32f);

            // reward row: [coin] 500  [gem] 5  Title: Zombie Hunter
            Transform row = c.Find("RewardRow");
            if (row == null)
            {
                row = Node(c, "RewardRow");
                row.gameObject.AddComponent<HorizontalLayoutGroup>();
            }

            Row(row.GetComponent<HorizontalLayoutGroup>(), 18f);
            FromLeft("RewardRow", 44f, false, 580f, 44f);
            GameObject Amount(string name, string icon)
            {
                Transform g = row.Find(name);
                if (g == null)
                {
                    g = Node(row, name);
                    g.gameObject.AddComponent<HorizontalLayoutGroup>();
                }

                Row(g.GetComponent<HorizontalLayoutGroup>(), 6f);
                Image ic = Ensure(g, "Icon", Art(icon), Color.white, false);
                LayoutElement ile = ic.GetComponent<LayoutElement>() != null ? ic.GetComponent<LayoutElement>() : ic.gameObject.AddComponent<LayoutElement>();
                ile.preferredWidth = ile.minWidth = 38f;
                ile.preferredHeight = ile.minHeight = 38f;
                TMP_Text t = EnsureText(g, "Amount", "500", 28f, Gold, TextAlignmentOptions.Left);
                t.fontStyle = FontStyles.Bold;
                t.enableAutoSizing = false;
                t.fontSize = 28f;
                LayoutElement tle = t.GetComponent<LayoutElement>() != null ? t.GetComponent<LayoutElement>() : t.gameObject.AddComponent<LayoutElement>();
                tle.preferredHeight = 38f;
                return g.gameObject;
            }

            GameObject coin = Amount("Coins", CoinIcon), gem = Amount("Gems", GemIcon);
            TMP_Text extra = EnsureText(row, "Extra", "Title: Zombie Hunter", 23f, new Color(1f, 0.9f, 0.6f, 1f), TextAlignmentOptions.Left);
            LayoutElement ele = extra.GetComponent<LayoutElement>() != null ? extra.GetComponent<LayoutElement>() : extra.gameObject.AddComponent<LayoutElement>();
            ele.flexibleWidth = 1f;
            ele.preferredHeight = 38f;
            W(c.GetComponent<AchievementCardView>(), ("_rewardRow", row.gameObject), ("_coinRoot", coin), ("_coinText", coin.transform.Find("Amount").GetComponent<TMP_Text>()),
                ("_gemRoot", gem), ("_gemText", gem.transform.Find("Amount").GetComponent<TMP_Text>()), ("_rewardExtra", extra));

            // larger title preview plate
            if (Rt(c, "IconBox/Plate") is RectTransform plate) Center(plate, Vector2.zero, new Vector2(200f, 70f)); // taller than 196 x 60, clear of the text column
            Font(Txt(c, "IconBox/Plate/Image/Text"), 27f, 15f, new Color(0.12f, 0.1f, 0.18f, 1f));
            if (Rt(c, "Action") is RectTransform act) Place(act, new Vector2(1f, 0.5f), new Vector2(-112f, 18f), new Vector2(186f, 82f));
        }

        private static void Row(HorizontalLayoutGroup h, float spacing)
        {
            h.spacing = spacing;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            h.childAlignment = TextAnchor.MiddleLeft;
        }

        // ------------------------------------------------------------------ Hall of Honor

        private static string Honor(AchievementCenterView view)
        {
            var so = new SerializedObject(view);
            Transform w = WindowOf(view, "_close");
            if (w == null) return "honor: window not found";
            Chrome(w, new Vector2(960f, 1780f), so.FindProperty("_close").objectReferenceValue as Button, null, Art(TrophyIcon), 132f);
            Top(w, "Commander", 0f, 276f, 890f, 176f);
            Card(w, "Commander", CardTint);
            Top(w, "Categories", 0f, 518f, 900f, 60f);
            Top(w, "Hint", 0f, 580f, 860f, 40f);
            Font(Txt(w, "Commander/Name"), 40f, 24f, Color.white);
            if (Txt(w, "Commander/Summary") is TMP_Text sum) sum.color = Soft;
            var tabs = so.FindProperty("_tabImages");
            for (int i = 0; i < tabs.arraySize; i++)
            {
                if (!(tabs.GetArrayElementAtIndex(i).objectReferenceValue is Image tab)) continue;
                tab.type = UnityEngine.UI.Image.Type.Sliced;
                tab.pixelsPerUnitMultiplier = 1f;
                tab.sprite = Kit(i == 0 ? "Kit_Button_Green" : "Kit_Button_Blue");
                Place(tab.rectTransform, new Vector2(0.5f, 1f), new Vector2(-298f + i * 298f, -420f), new Vector2(290f, 90f));
            }

            W(view, ("_tabActive", Kit("Kit_Button_Green")), ("_tabIdle", Kit("Kit_Button_Blue")));
            so.Update();
            so.FindProperty("_idleLabel").colorValue = Color.white;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (Rt(w, "Body") is RectTransform body)
            {
                body.offsetMin = new Vector2(34f, 44f);
                body.offsetMax = new Vector2(-34f, -612f);
                if (Img(body, "Well") is Image well) Skin(well, "Kit_Panel", ListWell, 1.2f);
                W(view, ("_body", body));
                so.Update();
                so.FindProperty("_bodyTop").floatValue = 612f;
                so.FindProperty("_hintY").floatValue = 580f;
                so.FindProperty("_chipsHeight").floatValue = 62f; // Titles / Frames: the list moves up where the chips were
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // cards: lighter blue card, rarity / tier capsule, larger badge
            if (so.FindProperty("_template").objectReferenceValue is AchievementCardView card)
            {
                Transform c = card.transform;
                Skin(c.GetComponent<Image>(), "Kit_Panel", RowTint, 1.2f);
                if (Img(c, "Ribbon") is Image ribbon)
                {
                    ribbon.sprite = Art(WhiteCapsule) ?? ribbon.sprite; // tinted with the rarity / tier colour at runtime
                    ribbon.type = UnityEngine.UI.Image.Type.Sliced;
                    ribbon.pixelsPerUnitMultiplier = 1f;
                    Place(ribbon.rectTransform, new Vector2(0f, 1f), new Vector2(300f, -32f), new Vector2(170f, 38f));
                    if (Txt(ribbon.transform, "Text") is TMP_Text rtx)
                    {
                        Font(rtx, 20f, 13f, Color.white);
                        rtx.fontStyle = FontStyles.Bold;
                    }
                }

                if (Rt(c, "IconBox/Icon") is RectTransform icon) Center(icon, Vector2.zero, new Vector2(164f, 164f));
                HonorCard(c);
                if (Img(c, "Accent") is Image accent) accent.enabled = false; // the capsule carries the rarity / tier colour
            }

            return "honor restyled (chrome, trophy, tabs, cards)";
        }
    }
}
