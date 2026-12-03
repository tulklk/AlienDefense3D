using System.Collections.Generic;
using System.Linq;
using AlienDefense.UI.Profile;
using AlienDefense.UI.Social;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Profile
{
    /// <summary>PLAYER PROFILE PREMIUM V2.0 (2026-12-02): restyles the existing Player Profile screen and the Edit Profile popup IN
    /// PLACE with the shared kit (glossy blue header, navy rounded panels, green / blue tabs, gold values, red close inside the
    /// header). Objects, bindings, listeners, the UFO showcase, avatar / frame art and every price / ownership rule stay as they
    /// are - only sprites, colours, sizes and positions change, plus a few presentation holders created once by name. Absolute
    /// values: re-running gives the same scene. Called by menus 44, Social UI 2 and Cosmetics 4; menu 44c applies it alone.</summary>
    public static class ProfilePremiumV2
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private static readonly Color Navy = new Color(0.20f, 0.27f, 0.58f, 1f);
        private static readonly Color CardTint = new Color(0.55f, 0.68f, 1f, 1f);
        private static readonly Color RowTint = new Color(0.30f, 0.43f, 0.88f, 1f);
        private static readonly Color Dark = new Color(0.03f, 0.07f, 0.2f, 0.82f);
        private static readonly Color Gold = new Color(1f, 0.84f, 0.36f, 1f);
        private static readonly Color Soft = new Color(0.86f, 0.93f, 1f, 1f);
        private const string RankArt = "Assets/_Game/Art/GalacticRankings/";

        [MenuItem("AlienDefense/Setup/44c. Player Profile Premium V2 (in place)", false, 445)]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ProfilePremiumV2] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("[ProfilePremiumV2] " + Apply(scene));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static string Apply(Scene scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: Play mode";
            var notes = new List<string>();
            ProfileView pv = Object.FindObjectsByType<ProfileView>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(v => v.gameObject.scene == scene);
            if (pv != null)
            {
                notes.Add(ProfileScreen(pv.transform));
                RecordPrefabOverrides(pv.transform);
            }

            EditProfileView ev = Object.FindObjectsByType<EditProfileView>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(v => v.gameObject.scene == scene);
            if (ev != null)
            {
                notes.Add(EditPopup(ev));
                RecordPrefabOverrides(ev.transform);
            }
            return "Profile Premium V2: " + string.Join("; ", notes);
        }

        /// <summary>Script changes on prefab instances (the stat rows, tiles) are only saved once recorded as overrides.</summary>
        private static void RecordPrefabOverrides(Transform root)
        {
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
            {
                if (c != null && PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            }
        }

        // ------------------------------------------------------------------ helpers

        private static Sprite RA(string path) => Art(RankArt + path);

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

        private static void Skin(Image img, string kit, Color color, float ppu = 1.2f)
        {
            if (img == null) return;
            img.sprite = Kit(kit);
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppu;
            img.color = color;
        }

        private static void Font(TMP_Text t, float max, float min, Color color, bool wrap = false)
        {
            if (t == null) return;
            t.enableAutoSizing = true;
            t.fontSizeMax = max;
            t.fontSizeMin = min;
            t.color = color;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
        }

        private static TMP_Text Txt(Transform t, string path) => t.Find(path) is Transform x ? x.GetComponent<TMP_Text>() : null;

        private static Image Img(Transform t, string path) => t.Find(path) is Transform x ? x.GetComponent<Image>() : null;

        /// <summary>Glossy kit header bar (inset in its parent) with the title on top; returns the bar.</summary>
        private static Image GlossyBar(RectTransform parent, string name, float left, float bottom, float right, float top)
        {
            Image bar = Ensure(parent, name, Kit("Kit_Header_Blue"), new Color(0.8f, 0.88f, 1f, 1f));
            bar.pixelsPerUnitMultiplier = 0.9f;
            Stretch(bar.rectTransform, left, bottom, right, top);
            return bar;
        }

        // ------------------------------------------------------------------ Player Profile screen

        /// <summary>V2.1: even gaps down the left column (avatar, level, energy, account status, Google, Friend Code) and a caption on
        /// the Friend Code pill so it is not read as the Player ID. Column height 744; values from its top edge.</summary>
        private static void LeftColumnSpacing(Transform card)
        {
            if (!(card.Find("LeftColumn") is RectTransform left)) return;
            void Top(string path, float top, Vector2 size)
            {
                if (left.Find(path) is RectTransform r)
                {
                    r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
                    r.anchoredPosition = new Vector2(0f, -top);
                    r.sizeDelta = size;
                }
            }

            Top("AvatarFrame", 0f, new Vector2(280f, 280f));
            Top("Level", 292f, new Vector2(330f, 70f));                   // 292..362
            Top("Energy", 378f, new Vector2(320f, 70f));                  // 378..448
            Top("GalacticIdentityEntry", 470f, new Vector2(330f, 132f));  // 470..602: status 476..508, Google 520..596
            if (left.Find("GalacticIdentityEntry") is RectTransform entry)
            {
                if (entry.Find("Status") is RectTransform st) st.anchoredPosition = new Vector2(0f, 42f);
                if (entry.Find("ContinueWithGoogle") is RectTransform g) g.anchoredPosition = new Vector2(0f, -24f);
            }

            if (left.Find("FriendCodePill") is RectTransform pill) // 642..714, caption 612..638
            {
                Place(pill, new Vector2(0.5f, 0f), new Vector2(0f, 66f), new Vector2(316f, 72f));
                TMP_Text caption = pill.Find("Caption") is Transform c ? c.GetComponent<TMP_Text>() : Text(pill, "Caption", "FRIEND CODE", 24f, Soft);
                caption.text = "FRIEND CODE";
                Font(caption, 24f, 18f, new Color(0.62f, 0.95f, 1f, 1f));
                caption.alignment = TextAlignmentOptions.Center;
                caption.raycastTarget = false;
                Place(caption.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 19f), new Vector2(316f, 28f));
                var loc = caption.GetComponent<AlienDefense.UI.Localization.LocalizedLabel>();
                if (loc != null) loc.Configure("social.code.caption", "FRIEND CODE");
            }
        }

        private static string ProfileScreen(Transform root)
        {
            int n = 0;
            // header: navy backing over the notch + glossy rounded bar, centred white title (UFO area untouched)
            if (root.Find("Header") is RectTransform header)
            {
                if (Img(header, "Bar") is Image backing)
                {
                    backing.sprite = Kit("Kit_PanelInsetDark") ?? backing.sprite;
                    backing.type = UnityEngine.UI.Image.Type.Sliced;
                    backing.color = new Color(0.05f, 0.11f, 0.32f, 1f);
                    // V2.1: wider than the screen so its rounded ends never show the background (cyan edge strips)
                    RectTransform br = backing.rectTransform;
                    br.anchorMin = Vector2.zero;
                    br.anchorMax = Vector2.one;
                    br.offsetMin = new Vector2(-40f, 0f);
                    br.offsetMax = new Vector2(40f, 320f); // still covers the notch above the safe area
                }

                // V2.2 (user request): square, edge-to-edge glossy band - no rounded ends and no dark rim inside the safe area.
                // The navy backing only shows above the safe area (behind the status bar / notch).
                Image glossy = Ensure(header, "Glossy", HeaderSquare() ?? Kit("Kit_Header_Blue"), new Color(0.8f, 0.88f, 1f, 1f), false); // same tint as the kit bar
                glossy.type = UnityEngine.UI.Image.Type.Simple;
                glossy.preserveAspect = false;
                glossy.pixelsPerUnitMultiplier = 1f;
                glossy.raycastTarget = false;
                Stretch(glossy.rectTransform, 0f, 0f, 0f, 0f);
                glossy.transform.SetSiblingIndex(header.Find("Bar").GetSiblingIndex() + 1);
                foreach (string off in new[] { "Shade", "Separator" })
                {
                    if (header.Find(off) is Transform o) o.gameObject.SetActive(false);
                }

                if (Txt(header, "Title") is TMP_Text title)
                {
                    title.transform.SetAsLastSibling();
                    title.alignment = TextAlignmentOptions.Center;
                    title.fontStyle = FontStyles.UpperCase;
                    Font(title, 60f, 44f, Color.white);
                    Stretch(title.rectTransform, 150f, 14f, 150f, 16f);
                }

                Image icon = Ensure(header, "Icon", RA("CommonIcons/T_Ranking_Players.png"), Color.white, false);
                Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(100f, -1f), new Vector2(104f, 104f));
                if (header.Find("Title") is Transform tt) tt.SetAsLastSibling(); // fixed order: ..., Icon, Title
                n++;
            }

            Transform card = root.Find("ProfilePage/PlayerInfoCard");
            if (card != null)
            {
                Skin(Img(card, "Body"), "Kit_Panel", CardTint, 1.1f);
                if (Img(card, "Shadow") is Image sh) sh.color = new Color(0f, 0.04f, 0.15f, 0.35f);

                // identity: name pill, ID capsule
                if (card.Find("RightColumn/NameRow") is Transform nameRow)
                {
                    Skin(Img(nameRow, "Pill"), "Kit_PanelInsetDark", new Color(0.09f, 0.17f, 0.45f, 0.95f), 1.4f);
                    Font(Txt(nameRow, "Name"), 52f, 34f, Color.white);
                }

                if (card.Find("RightColumn/PlayerIdRow") is Transform idRow)
                {
                    Skin(Img(idRow, "Pill"), "Kit_Capsule", Dark, 1f);
                    Font(Txt(idRow, "Id"), 34f, 24f, Color.white); // V2.1: the full id, larger and white
                    if (Txt(idRow, "Id") is TMP_Text idText) idText.fontStyle = FontStyles.Bold;
                }

                LeftColumnSpacing(card);

                // statistics: rounded navy cards, white label, gold value (values / icons stay bound at runtime)
                if (card.Find("RightColumn/Stats") is Transform stats)
                {
                    if (stats.TryGetComponent(out VerticalLayoutGroup v)) v.spacing = 12f;
                    foreach (ProfileStatRowView row in stats.GetComponentsInChildren<ProfileStatRowView>(true))
                    {
                        Image bg = Ensure(row.transform, "CardBg", Kit("Kit_Panel"), RowTint);
                        bg.pixelsPerUnitMultiplier = 1.6f;
                        Stretch(bg.rectTransform, 0f, 2f, 0f, 2f);
                        bg.transform.SetAsFirstSibling();
                        if (row.TryGetComponent(out LayoutElement le)) le.preferredHeight = le.minHeight = 98f;
                        Font(Txt(row.transform, "Label"), 36f, 24f, Soft);
                        Font(Txt(row.transform, "Value"), 46f, 28f, Gold);
                        if (Img(row.transform, "Separator") is Image sep) sep.color = new Color(1f, 1f, 1f, 0f); // runtime toggles it; keep it invisible
                        if (row.transform.Find("Icon") is RectTransform ic) Place(ic, new Vector2(0f, 0.5f), new Vector2(50f, 0f), new Vector2(76f, 76f));
                    }
                }

                // level (gold), account status text
                Font(Txt(card, "LeftColumn/Level"), 56f, 38f, Gold);
                if (Txt(card, "LeftColumn/GalacticIdentityEntry/Status") is TMP_Text status)
                {
                    Font(status, 28f, 20f, new Color(1f, 0.88f, 0.45f, 1f));
                    status.fontStyle = FontStyles.Bold;
                }

                n++;
            }

            // bottom navigation: every visible tile shares the width (Friends tile no longer cut at the right edge), labels on all
            if (root.Find("BottomBar") is RectTransform bottom)
            {
                foreach (string ignore in new[] { "Bar", "TopLine" })
                {
                    if (bottom.Find(ignore) is Transform t)
                    {
                        LayoutElement le = t.GetComponent<LayoutElement>() ?? t.gameObject.AddComponent<LayoutElement>();
                        le.ignoreLayout = true;
                    }
                }

                HorizontalLayoutGroup h = bottom.GetComponent<HorizontalLayoutGroup>() ?? bottom.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.padding = new RectOffset(18, 18, 0, 8);
                h.spacing = 14f;
                h.childAlignment = TextAnchor.MiddleCenter;
                h.childControlWidth = true;
                h.childControlHeight = false;
                h.childForceExpandWidth = true;
                h.childForceExpandHeight = false;
                foreach (string tile in new[] { "BackButton", "ProfileButton", "SettingsButton", "FriendsTile" })
                {
                    if (bottom.Find(tile) is RectTransform t) t.sizeDelta = new Vector2(t.sizeDelta.x, 200f);
                }

                // V2.1: the official two-alien Friends art on the Friends tile, and the same icon box on all four tiles
                if (bottom.Find("FriendsTile/Icon") is Transform fi && fi.TryGetComponent(out Image friendsIcon))
                {
                    Sprite owner = Art(AlienDefense.EditorTools.Social.SocialUiBuilder.FriendsRailIconPath);
                    if (owner != null) friendsIcon.sprite = owner;
                    friendsIcon.preserveAspect = true;
                }

                foreach (string tile in new[] { "BackButton", "ProfileButton", "SettingsButton", "FriendsTile" })
                {
                    if (bottom.Find(tile + "/Icon") is RectTransform ti) Place(ti, new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(112f, 112f));
                }

                if (bottom.Find("BackButton") is RectTransform back && bottom.Find("ProfileButton/Label") is RectTransform model)
                {
                    TMP_Text label = back.Find("Label") is Transform l ? l.GetComponent<TMP_Text>() : Object.Instantiate(model.gameObject, back).GetComponent<TMP_Text>();
                    label.name = "Label";
                    var loc = label.GetComponent<AlienDefense.UI.Localization.LocalizedLabel>();
                    if (loc != null) loc.Configure("profile.nav.back", "Back");
                    label.text = "Back";
                }

                n++;
            }

            // small popups of the screen (Edit Name / Info): shared navy panel + kit buttons
            foreach (string popup in new[] { "EditNamePopup/Panel", "InfoPopup/Panel" })
            {
                if (!(root.Find(popup) is Transform panel)) continue;
                Skin(panel.GetComponent<Image>(), "Kit_Panel", Navy, 0.6f);
                if (Txt(panel, "Title") is TMP_Text t) t.color = Color.white;
                if (Txt(panel, "Body") is TMP_Text b) b.color = Soft;
                foreach (Transform c in panel)
                {
                    if (!c.TryGetComponent(out Button _) || !c.TryGetComponent(out Image bi)) continue;
                    string kit = c.name.Contains("Confirm") ? "Kit_Button_Green" : c.name.Contains("Cancel") || c.name.Contains("Close") ? "Kit_Button_Gray" : "Kit_Button_Blue";
                    Skin(bi, kit, Color.white, 1f);
                    if (Txt(c, "Label") is TMP_Text lt) lt.color = Color.white;
                }
            }

            return "profile screen: " + n + " areas";
        }

        // ------------------------------------------------------------------ Edit Profile popup

        private static string EditPopup(EditProfileView ev)
        {
            var so = new SerializedObject(ev);
            var close = so.FindProperty("_close").objectReferenceValue as Button;
            Transform window = close != null ? FindWindow(close.transform) : null;
            if (window == null) return "edit popup: window not found";
            var w = (RectTransform)window;
            Skin(w.GetComponent<Image>(), "Kit_Panel", Navy, 0.6f);
            if (Img(w, "Inner") is Image inner) inner.gameObject.SetActive(false);
            w.sizeDelta = new Vector2(1000f, 1840f);

            // integrated glossy header + red close inside it
            if (w.Find("Header") is RectTransform header)
            {
                Skin(header.GetComponent<Image>(), "Kit_Header_Blue", new Color(0.8f, 0.88f, 1f, 1f), 0.9f);
                header.anchorMin = new Vector2(0f, 1f);
                header.anchorMax = new Vector2(1f, 1f);
                header.pivot = new Vector2(0.5f, 1f);
                header.offsetMin = new Vector2(16f, -156f);
                header.offsetMax = new Vector2(-16f, -16f);
                if (Txt(header, "Title") is TMP_Text t)
                {
                    Font(t, 52f, 40f, Color.white);
                    t.alignment = TextAlignmentOptions.Center;
                    Stretch(t.rectTransform, 150f, 14f, 150f, 12f);
                }

                if (close != null)
                {
                    close.transform.SetParent(header, false);
                    Place((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(-70f, 2f), new Vector2(104f, 104f));
                }
            }

            // preview + rarity glow / badge
            void Top(string path, float y, Vector2 size)
            {
                if (w.Find(path) is RectTransform r) Place(r, new Vector2(0.5f, 1f), new Vector2(0f, y), size);
            }

            Top("Preview", -340f, new Vector2(330f, 330f));
            Image glow = Ensure(w, "RarityGlow", Kit("Kit_Glow"), new Color(1f, 1f, 1f, 0.3f), false);
            Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -340f), new Vector2(470f, 470f));
            BehindOf(glow.transform, w.Find("Preview"));
            // V2.1: PREVIEW chip on the lower edge of the large preview while the shown item is not the equipped one
            Image previewTag = Chip(w, "PreviewTag", "PREVIEW", new Vector2(168f, 40f));
            Place(previewTag.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -488f), new Vector2(168f, 40f));
            if (w.Find("Preview") is Transform pvT && previewTag.transform.GetSiblingIndex() < pvT.GetSiblingIndex()) previewTag.transform.SetSiblingIndex(pvT.GetSiblingIndex());
            previewTag.gameObject.SetActive(false);
            Top("Name", -540f, new Vector2(880f, 62f));
            Font(Txt(w, "Name"), 50f, 34f, Color.white);
            Image badge = Ensure(w, "RarityBadge", Art("Assets/_Game/Art/UI/Shop/T_Shop_Panel.png") ?? Kit("Kit_Capsule"), Color.white); // white, tinted by rarity at runtime
            Place(badge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -596f), new Vector2(380f, 46f));
            BehindOf(badge.transform, w.Find("Rarity"));
            Top("Rarity", -596f, new Vector2(360f, 42f));
            Font(Txt(w, "Rarity"), 26f, 18f, Color.white);
            Top("Lore", -646f, new Vector2(880f, 44f));
            Font(Txt(w, "Lore"), 26f, 20f, Soft);

            // tabs + collection header row
            foreach (var (tab, x) in new[] { ("Tab0", -218f), ("Tab1", 218f) })
            {
                if (w.Find(tab) is RectTransform t) Place(t, new Vector2(0.5f, 1f), new Vector2(x, -728f), new Vector2(430f, 96f));
            }

            TextMeshProUGUI collection = w.Find("CollectionTitle") is Transform ct ? ct.GetComponent<TextMeshProUGUI>() : Text(w, "CollectionTitle", "AVATAR COLLECTION", 28f, new Color(0.62f, 0.95f, 1f, 1f), TextAlignmentOptions.Left);
            Font(collection, 28f, 20f, new Color(0.62f, 0.95f, 1f, 1f));
            collection.alignment = TextAlignmentOptions.Left;
            Place(collection.rectTransform, new Vector2(0.5f, 1f), new Vector2(-215f, -806f), new Vector2(430f, 40f));
            Top("Counter", -806f, new Vector2(430f, 40f));
            if (w.Find("Counter") is RectTransform counter) counter.anchoredPosition = new Vector2(215f, -806f);
            if (Txt(w, "Counter") is TMP_Text ctr)
            {
                Font(ctr, 28f, 20f, Gold);
                ctr.alignment = TextAlignmentOptions.Right;
            }

            // grid: taller (uses the old empty band), roomier tiles
            if (w.Find("Grid") is RectTransform grid)
            {
                grid.anchorMin = grid.anchorMax = new Vector2(0.5f, 1f);
                grid.pivot = new Vector2(0.5f, 1f);
                grid.anchoredPosition = new Vector2(0f, -832f);
                grid.sizeDelta = new Vector2(920f, 756f); // bottom edge stays above the state line
                if (grid.Find("Viewport") is RectTransform vp) Stretch(vp, 12f, 12f, 12f, 12f);
                GridLayoutGroup gl = grid.GetComponentInChildren<GridLayoutGroup>(true);
                if (gl != null)
                {
                    gl.cellSize = new Vector2(206f, 206f);
                    gl.spacing = new Vector2(16f, 16f);
                    gl.padding = new RectOffset(6, 6, 10, 24); // V2.1: room under the last row (scroll end)
                }
            }

            var tile = so.FindProperty("_tileTemplate").objectReferenceValue as CosmeticTileView;
            if (tile != null) Tile(tile);

            // state line (+ icon) and the action button
            if (w.Find("Requirement") is RectTransform req)
            {
                Place(req, new Vector2(0.5f, 0f), new Vector2(30f, 218f), new Vector2(820f, 58f));
                Font(req.GetComponent<TMP_Text>(), 30f, 22f, Soft, true);
            }

            Image stateIcon = Ensure(w, "StateIcon", null, Color.white, false);
            Place(stateIcon.rectTransform, new Vector2(0.5f, 0f), new Vector2(-418f, 218f), new Vector2(50f, 50f));
            stateIcon.gameObject.SetActive(false);
            if (w.Find("Progress") is RectTransform prog) Place(prog, new Vector2(0.5f, 0f), new Vector2(0f, 178f), new Vector2(560f, 20f));
            if (w.Find("Action") is RectTransform action)
            {
                Place(action, new Vector2(0.5f, 0f), new Vector2(0f, 94f), new Vector2(560f, 124f));
                TMP_Text label = Txt(action, "Label");
                Font(label, 44f, 26f, Color.white);
                if (label != null) label.alignment = TextAlignmentOptions.Center;
            }

            W(ev, ("_previewTag", previewTag.gameObject));
            W(ev, ("_rarityBadge", badge), ("_rarityGlow", glow), ("_collectionTitle", collection), ("_stateIcon", stateIcon),
                ("_stateEquippedIcon", RA("StatusIcons/T_Ranking_Completed.png")), ("_stateLockedIcon", RA("StatusIcons/T_Ranking_Locked.png")),
                ("_tabActive", Kit("Kit_Tab_Active")), ("_tabIdle", Kit("Kit_Tab_Idle")),
                ("_actionActive", Kit("Kit_Button_Green")), ("_actionIdle", Kit("Kit_Button_Gray")));
            var titles = so.FindProperty("_collectionTitles");
            so.Update();
            titles = so.FindProperty("_collectionTitles");
            titles.arraySize = 2;
            titles.GetArrayElementAtIndex(0).stringValue = "AVATAR COLLECTION";
            titles.GetArrayElementAtIndex(1).stringValue = "FRAME COLLECTION";
            so.ApplyModifiedPropertiesWithoutUndo();

            // purchase confirmation: same chrome (navy window, glossy blue header inside)
            if (so.FindProperty("_confirmRoot").objectReferenceValue is GameObject confirm && confirm.transform.Find("Window") is RectTransform cw)
            {
                Skin(cw.GetComponent<Image>(), "Kit_Panel", Navy, 0.6f);
                if (cw.Find("Header") is RectTransform ch)
                {
                    Skin(ch.GetComponent<Image>(), "Kit_Header_Blue", new Color(0.8f, 0.88f, 1f, 1f), 0.9f);
                    ch.anchorMin = new Vector2(0f, 1f);
                    ch.anchorMax = new Vector2(1f, 1f);
                    ch.pivot = new Vector2(0.5f, 1f);
                    ch.offsetMin = new Vector2(16f, -140f);
                    ch.offsetMax = new Vector2(-16f, -16f);
                    if (Txt(ch, "Title") is TMP_Text t)
                    {
                        Font(t, 44f, 32f, Color.white);
                        Stretch(t.rectTransform, 40f, 12f, 40f, 10f);
                    }
                }

                // content below the (taller) integrated header
                foreach (var (path, y) in new[] { ("Preview", -340f), ("Name", -566f), ("Rarity", -616f), ("PriceIcon", -694f), ("Price", -694f), ("Balance", -772f) })
                {
                    if (cw.Find(path) is RectTransform r) r.anchoredPosition = new Vector2(r.anchoredPosition.x, y);
                }

                Font(Txt(cw, "Balance"), 28f, 20f, Soft);
                cw.sizeDelta = new Vector2(cw.sizeDelta.x, 1000f); // no empty band between the balance line and the buttons
                if (Img(confirm.transform, "Dim") is Image cd) cd.color = new Color(0f, 0.01f, 0.05f, 0.9f);
            }

            // unlock reveal: a darker backdrop (UI blends in linear space, 0.88 still let the popup show through)
            if (so.FindProperty("_revealRoot").objectReferenceValue is GameObject reveal && Img(reveal.transform, "Dim") is Image rd)
                rd.color = new Color(0f, 0.01f, 0.05f, 0.95f);

            return "edit popup restyled (header, preview badge / glow, collection row, grid 206, state icon, action)";
        }

        /// <summary>Puts <paramref name="t"/> directly behind <paramref name="front"/>, only when it is not already behind it (stable order).</summary>
        private static void BehindOf(Transform t, Transform front)
        {
            if (front == null || t.GetSiblingIndex() < front.GetSiblingIndex()) return;
            t.SetSiblingIndex(front.GetSiblingIndex());
        }

        private static Transform FindWindow(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                if (t.name == "Window") return t;
            }

            return null;
        }

        /// <summary>Grid cell: brighter locked art, larger lock / price, equipped badge with a check, same for both tabs.</summary>
        private static void Tile(CosmeticTileView tile)
        {
            var t = (RectTransform)tile.transform;
            t.sizeDelta = new Vector2(206f, 206f);
            var so = new SerializedObject(tile);
            if (so.FindProperty("_display").objectReferenceValue is CosmeticAvatarView display)
            {
                ((RectTransform)display.transform).sizeDelta = new Vector2(196f, 196f);
                var dso = new SerializedObject(display);
                dso.FindProperty("_dimColor").colorValue = new Color(0.74f, 0.77f, 0.86f, 1f);
                dso.ApplyModifiedPropertiesWithoutUndo();
            }

            if (so.FindProperty("_locked").objectReferenceValue is GameObject locked)
            {
                if (locked.TryGetComponent(out Image li)) li.color = new Color(0.02f, 0.04f, 0.12f, 0.18f);
                if (locked.transform.Find("LockIcon") is RectTransform lockIcon) Place(lockIcon, new Vector2(1f, 1f), new Vector2(-34f, -34f), new Vector2(48f, 48f)); // inside the ring corner
            }

            if (so.FindProperty("_priceRoot").objectReferenceValue is GameObject price)
            {
                Place((RectTransform)price.transform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(178f, 48f));
                if (price.transform.Find("Icon") is RectTransform pi) Place(pi, new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(40f, 40f));
                if (Txt(price.transform, "Text") is TMP_Text pt)
                {
                    Font(pt, 30f, 20f, new Color(1f, 0.86f, 0.4f, 1f));
                    Place(pt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), new Vector2(118f, 44f));
                }
            }

            if (so.FindProperty("_equipped").objectReferenceValue is GameObject equipped)
            {
                Place((RectTransform)equipped.transform, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(178f, 44f));
                Font(Txt(equipped.transform, "Label"), 22f, 16f, new Color(0.25f, 0.12f, 0.02f, 1f));
                if (equipped.transform.Find("Check") is Transform oldCheck) Object.DestroyImmediate(oldCheck.gameObject); // V2.1: gold ring + chip, no extra icon
            }

            // V2.1 state indicators: one border, one corner mark, one bottom chip (CosmeticTileView.Bind keeps them exclusive)
            Sprite ring = TileRing();
            if (so.FindProperty("_selected").objectReferenceValue is GameObject sel && sel.TryGetComponent(out Image selImg))
            {
                selImg.sprite = ring;
                selImg.type = UnityEngine.UI.Image.Type.Sliced;
                selImg.pixelsPerUnitMultiplier = 1f;
                selImg.color = new Color(0.35f, 0.92f, 1f, 1f);
                selImg.raycastTarget = false;
                Stretch(selImg.rectTransform, -4f, -4f, -4f, -4f);
            }

            Image equippedRing = Ensure(t, "EquippedRing", ring, new Color(1f, 0.78f, 0.22f, 1f));
            equippedRing.pixelsPerUnitMultiplier = 1f;
            Stretch(equippedRing.rectTransform, -4f, -4f, -4f, -4f);
            equippedRing.gameObject.SetActive(false);

            Image owned = Ensure(t, "OwnedMark", RA("StatusIcons/T_Ranking_Completed.png"), Color.white, false);
            Place(owned.rectTransform, new Vector2(1f, 1f), new Vector2(-34f, -34f), new Vector2(46f, 46f)); // the padlock corner, inside the ring
            owned.gameObject.SetActive(false);

            Image preview = Chip(t, "PreviewTag", "PREVIEW", new Vector2(160f, 42f));
            Place(preview.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 9f), new Vector2(160f, 42f)); // the EQUIPPED / price slot
            preview.gameObject.SetActive(false);

            // fixed draw order (stable across re-runs)
            string[] order = { "Display", "Rarity", "Selected", "EquippedRing", "Locked", "OwnedMark", "Price", "Equipped", "PreviewTag" };
            int at = 0;
            foreach (string n in order)
            {
                if (t.Find(n) is Transform x) x.SetSiblingIndex(at++);
            }

            W(tile, ("_equippedRing", equippedRing.gameObject), ("_ownedMark", owned.gameObject), ("_previewTag", preview.gameObject));
        }

        /// <summary>Compact blue chip with a white label (PREVIEW), created once by name.</summary>
        private static Image Chip(Transform parent, string name, string label, Vector2 size)
        {
            Image chip = Ensure(parent, name, Kit("Kit_Button_Blue"), Color.white);
            chip.pixelsPerUnitMultiplier = 2.2f;
            chip.rectTransform.sizeDelta = size;
            TMP_Text text = chip.transform.Find("Label") is Transform l ? l.GetComponent<TMP_Text>() : Text(chip.transform, "Label", label, 22f, Color.white);
            text.text = label;
            Font(text, 22f, 14f, Color.white);
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            Stretch(text.rectTransform, 8f, 3f, 8f, 3f);
            return chip;
        }

        private const string TileRingPath = "Assets/_Game/Art/UI/Profile/T_Prof_TileRing.png";

        /// <summary>White rounded outline (tinted cyan = selected, gold = equipped). Generated once by code (no AI, no purchase);
        /// an existing file is never overwritten.</summary>
        private static Sprite TileRing()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(TileRingPath);
            if (existing != null) return existing;
            const int n = 128;
            const float radius = 34f, thickness = 8f, inset = 2f;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            float half = n * 0.5f - inset;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float px = Mathf.Abs(x + 0.5f - n * 0.5f) - (half - radius), py = Mathf.Abs(y + 0.5f - n * 0.5f) - (half - radius);
                    float d = new Vector2(Mathf.Max(px, 0f), Mathf.Max(py, 0f)).magnitude + Mathf.Min(Mathf.Max(px, py), 0f) - radius; // <0 inside
                    float a = Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + thickness + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }

            System.IO.File.WriteAllBytes(TileRingPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(TileRingPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(TileRingPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(44f, 44f, 44f, 44f);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(TileRingPath);
        }

        public const string HeaderSquarePath = "Assets/_Game/Art/UI/Profile/T_Prof_HeaderSquare.png";

        /// <summary>V2.2: the Kit_Header_Blue glossy gradient as a square-cornered, edge-to-edge strip (user request: no rounded
        /// header, no dark rim). Copies the kit sprite's centre column without its 3 px dark outline rows (rows 4..123 of 128) into
        /// a 4 x 120 texture; stretched by a Simple image it keeps the same colours and top highlight. Made once; the kit art is
        /// only read.</summary>
        private static Sprite HeaderSquare()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(HeaderSquarePath);
            if (existing != null) return existing;
            const string kitPath = "Assets/_Game/Art/UI/Kit/Kit_Header_Blue.png";
            if (!System.IO.File.Exists(kitPath)) return null;
            var src = new Texture2D(2, 2);
            src.LoadImage(System.IO.File.ReadAllBytes(kitPath));
            const int top = 4, bottom = 123; // body rows, counted from the image top
            int h = bottom - top + 1, cx = src.width / 2;
            var tex = new Texture2D(4, h, TextureFormat.RGBA32, false);
            for (int row = 0; row < h; row++)
            {
                Color c = src.GetPixel(cx, src.height - 1 - (top + row));
                c.a = 1f;
                for (int x = 0; x < 4; x++) tex.SetPixel(x, h - 1 - row, c);
            }

            System.IO.File.WriteAllBytes(HeaderSquarePath, tex.EncodeToPNG());
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(HeaderSquarePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(HeaderSquarePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(HeaderSquarePath);
        }
    }
}
