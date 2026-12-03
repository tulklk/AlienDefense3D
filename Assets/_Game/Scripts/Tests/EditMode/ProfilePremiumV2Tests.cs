using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using AlienDefense.EditorTools.Profile;
using AlienDefense.UI.Profile;
using AlienDefense.UI.Social;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>Player Profile V2.0 premium pass (menu Setup/44c): built MainMenu bindings + presentation-only view logic.
    /// Nothing here touches the save, the wallet, prices or the catalog.</summary>
    public sealed class ProfilePremiumV2Tests
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string RuntimeUi = "Assets/_Game/Scripts/Runtime/UI/";
        private Scene _scene;
        private bool _openedHere;
        private readonly List<Object> _temp = new List<Object>();

        [OneTimeSetUp]
        public void Open()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            if (_scene.isLoaded) return;
            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            _openedHere = true;
        }

        [OneTimeTearDown]
        public void Close()
        {
            if (_openedHere && _scene.isLoaded) EditorSceneManager.CloseScene(_scene, true);
        }

        [TearDown]
        public void Clean()
        {
            foreach (Object o in _temp)
            {
                if (o != null) Object.DestroyImmediate(o);
            }

            _temp.Clear();
        }

        private T One<T>() where T : Component
        {
            var all = new List<T>();
            foreach (GameObject root in _scene.GetRootGameObjects()) all.AddRange(root.GetComponentsInChildren<T>(true));
            Assert.AreEqual(1, all.Count, "exactly one " + typeof(T).Name);
            return all[0];
        }

        private static Object Ref(Object o, string field) => new SerializedObject(o).FindProperty(field).objectReferenceValue;

        private GameObject Temp(string name, params System.Type[] components)
        {
            var go = new GameObject(name, components);
            _temp.Add(go);
            return go;
        }

        private static void Wire(Object target, params (string field, Object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in refs) so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Sprite Dummy(string name)
        {
            var s = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            s.name = name;
            return s;
        }

        // ------------------------------------------------------------------ built scene (Edit Profile)

        [Test]
        public void EditProfile_V2Fields_AreWired_WithOfficialStateIcons()
        {
            EditProfileView v = One<EditProfileView>();
            Assert.IsNotNull(Ref(v, "_rarityBadge"), "rarity badge");
            Assert.IsNotNull(Ref(v, "_rarityGlow"), "rarity glow");
            Assert.IsNotNull(Ref(v, "_collectionTitle"), "collection title");
            Assert.IsNotNull(Ref(v, "_stateIcon"), "state icon");
            Assert.AreEqual("Assets/_Game/Art/GalacticRankings/StatusIcons/T_Ranking_Completed.png", AssetDatabase.GetAssetPath(Ref(v, "_stateEquippedIcon")));
            Assert.AreEqual("Assets/_Game/Art/GalacticRankings/StatusIcons/T_Ranking_Locked.png", AssetDatabase.GetAssetPath(Ref(v, "_stateLockedIcon")));

            SerializedProperty titles = new SerializedObject(v).FindProperty("_collectionTitles");
            Assert.AreEqual(2, titles.arraySize);
            Assert.AreEqual("AVATAR COLLECTION", titles.GetArrayElementAtIndex(0).stringValue);
            Assert.AreEqual("FRAME COLLECTION", titles.GetArrayElementAtIndex(1).stringValue);
        }

        [Test]
        public void EditProfile_CloseButton_SitsInsideTheBlueHeader_AndActionUsesKitButtons()
        {
            EditProfileView v = One<EditProfileView>();
            var close = (Button)Ref(v, "_close");
            Assert.AreEqual("Header", close.transform.parent.name, "close is integrated into the header (no floating orange header)");
            Assert.AreEqual("Kit_Header_Blue", close.transform.parent.GetComponent<Image>().sprite.name);
            Assert.AreEqual("Kit_Button_Green", ((Sprite)Ref(v, "_actionActive")).name);
            Assert.AreEqual("Kit_Button_Gray", ((Sprite)Ref(v, "_actionIdle")).name);
        }

        [Test]
        public void EditProfile_Grid_IsFourColumnsOfLargerTiles()
        {
            EditProfileView v = One<EditProfileView>();
            var content = (RectTransform)Ref(v, "_content");
            var grid = content.GetComponent<GridLayoutGroup>();
            Assert.IsNotNull(grid);
            Assert.AreEqual(206f, grid.cellSize.x, 0.01f);
            RectTransform viewport = (RectTransform)content.parent;
            RectTransform scroll = (RectTransform)viewport.parent;
            float usable = scroll.rect.width - 24f - grid.padding.left - grid.padding.right; // Viewport inset 12 per side
            int columns = Mathf.FloorToInt((usable + grid.spacing.x) / (grid.cellSize.x + grid.spacing.x));
            Assert.AreEqual(4, columns, "4 columns fit the grid width");
        }

        [Test]
        public void EditProfile_LockedTiles_AreBrighterThanTheLegacyDim()
        {
            EditProfileView v = One<EditProfileView>();
            var template = (CosmeticTileView)Ref(v, "_tileTemplate");
            var display = (CosmeticAvatarView)Ref(template, "_display");
            Color dim = new SerializedObject(display).FindProperty("_dimColor").colorValue;
            Assert.Greater(dim.grayscale, new Color(0.55f, 0.58f, 0.66f).grayscale, "locked art stays recognisable");
            Assert.Less(dim.grayscale, 1f, "locked is still visibly dimmer than owned");
        }

        [Test]
        public void ConfirmAndReveal_Backdrops_AreDarkEnough()
        {
            EditProfileView v = One<EditProfileView>();
            var confirm = (GameObject)Ref(v, "_confirmRoot");
            var reveal = (GameObject)Ref(v, "_revealRoot");
            Assert.GreaterOrEqual(confirm.transform.Find("Dim").GetComponent<Image>().color.a, 0.9f);
            Assert.GreaterOrEqual(reveal.transform.Find("Dim").GetComponent<Image>().color.a, 0.95f);
            Assert.AreEqual("Kit_Header_Blue", confirm.transform.Find("Window/Header").GetComponent<Image>().sprite.name);
        }

        // ------------------------------------------------------------------ built scene (Profile screen)

        [Test]
        public void ProfileHeader_IsGlossyBlue_UppercaseTitle()
        {
            ProfileView pv = One<ProfileView>();
            Transform header = pv.transform.Find("Header");
            Assert.IsNotNull(header);
            Assert.IsNotNull(header.Find("Glossy"), "glossy blue inset");
            // V2.2: the square cut of the Kit_Header_Blue gradient (user asked for no rounded header)
            Assert.AreEqual("T_Prof_HeaderSquare", header.Find("Glossy").GetComponent<Image>().sprite.name);
            var title = header.Find("Title").GetComponent<TMP_Text>();
            Assert.IsTrue((title.fontStyle & FontStyles.UpperCase) != 0 || title.text == title.text.ToUpperInvariant(), "PLAYER PROFILE in capitals");
            Assert.AreEqual(header.childCount - 1, title.transform.GetSiblingIndex(), "title drawn last (stable order)");
        }

        [Test]
        public void ProfileStatRows_HaveCardBackgrounds_PersistedOnThePrefabInstances()
        {
            ProfileView pv = One<ProfileView>();
            ProfileStatRowView[] rows = pv.GetComponentsInChildren<ProfileStatRowView>(true);
            Assert.GreaterOrEqual(rows.Length, 5, "Power, Central Building, Campaign Mission, Tower Damage, Zombies Killed");
            foreach (ProfileStatRowView row in rows)
            {
                Transform bg = row.transform.Find("CardBg");
                Assert.IsNotNull(bg, row.name + " card background");
                Assert.AreEqual(0, bg.GetSiblingIndex(), row.name + " card behind the content");
                Assert.AreEqual("Kit_Panel", bg.GetComponent<Image>().sprite.name);
                Color value = row.transform.Find("Value").GetComponent<TMP_Text>().color;
                Assert.Greater(value.r, 0.9f, row.name + " gold value (saved as a prefab override)");
                Assert.Less(value.b, 0.5f, row.name + " gold value");
            }
        }

        [Test]
        public void BottomNav_SharesTheWidth_AndBackHasALabel()
        {
            ProfileView pv = One<ProfileView>();
            Transform bottom = pv.transform.Find("BottomBar");
            Assert.IsNotNull(bottom);
            var h = bottom.GetComponent<HorizontalLayoutGroup>();
            Assert.IsNotNull(h, "tiles are laid out, the Friends tile is no longer cut");
            Assert.IsTrue(h.childControlWidth && h.childForceExpandWidth);
            foreach (string ignore in new[] { "Bar", "TopLine" })
            {
                if (bottom.Find(ignore) is Transform t) Assert.IsTrue(t.GetComponent<LayoutElement>().ignoreLayout, ignore + " outside the layout");
            }

            var label = bottom.Find("BackButton/Label")?.GetComponent<TMP_Text>();
            Assert.IsNotNull(label);
            Assert.AreEqual("Back", label.text);
            Assert.AreEqual(1, bottom.Find("BackButton").GetComponentsInChildren<TMP_Text>(true).Length, "one label, not duplicated by re-runs");
        }

        [Test]
        public void Builder_IsIdempotent_OnTheBuiltScene()
        {
            if (!_openedHere) Assert.Ignore("MainMenu is open in the Editor; run with another scene active so the test never dirties it");
            string before = Snapshot();
            string log = ProfilePremiumV2.Apply(_scene);
            StringAssert.DoesNotContain("ABORT", log);
            Assert.AreEqual(before, Snapshot(), "a re-run changes nothing");
        }

        private string Snapshot()
        {
            var sb = new StringBuilder();
            foreach (Transform root in new[] { One<ProfileView>().transform, One<EditProfileView>().transform })
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    sb.Append(AnimationUtility.CalculateTransformPath(t, root)).Append('#').Append(t.GetSiblingIndex()).Append(t.gameObject.activeSelf ? '+' : '-');
                    if (t is RectTransform r) sb.Append(r.anchoredPosition).Append(r.sizeDelta).Append(r.anchorMin).Append(r.anchorMax);
                    if (t.TryGetComponent(out Image i)) sb.Append(i.sprite != null ? i.sprite.name : "-").Append(i.color);
                    if (t.TryGetComponent(out TMP_Text x)) sb.Append(x.text).Append(x.fontSize).Append(x.color);
                    sb.Append('\n');
                }
            }

            return sb.ToString();
        }

        // ------------------------------------------------------------------ view logic (presentation only)

        private EditProfileView NewView(out Image badge, out Image glow, out TextMeshProUGUI rarity, out TextMeshProUGUI title, out Image stateIcon)
        {
            GameObject go = Temp("EditProfileViewTest", typeof(RectTransform));
            go.SetActive(false); // no Awake side effects
            var v = go.AddComponent<EditProfileView>();
            badge = Temp("Badge", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            glow = Temp("Glow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            rarity = Temp("Rarity", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            title = Temp("Title", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            stateIcon = Temp("StateIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Wire(v, ("_rarityBadge", badge), ("_rarityGlow", glow), ("_rarity", rarity), ("_collectionTitle", title), ("_stateIcon", stateIcon),
                ("_stateEquippedIcon", Dummy("check")), ("_stateLockedIcon", Dummy("lock")));
            var so = new SerializedObject(v);
            SerializedProperty titles = so.FindProperty("_collectionTitles");
            titles.arraySize = 2;
            titles.GetArrayElementAtIndex(0).stringValue = "AVATAR COLLECTION";
            titles.GetArrayElementAtIndex(1).stringValue = "FRAME COLLECTION";
            so.ApplyModifiedPropertiesWithoutUndo();
            return v;
        }

        [Test]
        public void StateIcon_Check_Padlock_OrNothing()
        {
            EditProfileView v = NewView(out _, out _, out _, out _, out Image icon);
            v.SetStateIcon(EditProfileView.StateIcon.Equipped);
            Assert.IsTrue(icon.gameObject.activeSelf);
            Assert.AreEqual("check", icon.sprite.name);
            v.SetStateIcon(EditProfileView.StateIcon.Locked);
            Assert.AreEqual("lock", icon.sprite.name);
            v.SetStateIcon(EditProfileView.StateIcon.None);
            Assert.IsFalse(icon.gameObject.activeSelf, "owned-not-equipped shows no icon");
        }

        [Test]
        public void SetTab_SwitchesTheCollectionTitle()
        {
            EditProfileView v = NewView(out _, out _, out _, out TextMeshProUGUI title, out _);
            v.SetTab(0);
            Assert.AreEqual("AVATAR COLLECTION", title.text);
            v.SetTab(1);
            Assert.AreEqual("FRAME COLLECTION", title.text);
            v.SetTab(5);
            Assert.AreEqual("FRAME COLLECTION", title.text, "out of range keeps the last title");
        }

        [Test]
        public void SetInfo_TintsBadgeAndGlow_WithTheRarityColour_TextWhite()
        {
            EditProfileView v = NewView(out Image badge, out Image glow, out TextMeshProUGUI rarity, out _, out _);
            var epic = new Color(0.7f, 0.3f, 1f, 1f);
            v.SetInfo("Nebula", "EPIC", epic, "", "", -1f);
            Assert.AreEqual(Color.white, rarity.color);
            Assert.IsTrue(badge.gameObject.activeSelf);
            Assert.AreEqual(epic.r * 0.78f, badge.color.r, 0.001f);
            Assert.AreEqual(epic.b * 0.78f, badge.color.b, 0.001f);
            Assert.AreEqual(0.32f, glow.color.a, 0.001f);
            Assert.AreEqual(epic.g, glow.color.g, 0.001f);
            v.SetInfo("", "", Color.white, "", "", -1f);
            Assert.IsFalse(badge.gameObject.activeSelf, "no rarity, no badge");
        }

        [Test]
        public void ActionLabel_StaysClearOfTheCurrencyIcon_OnlyWhileItIsShown()
        {
            EditProfileView v = NewView(out _, out _, out _, out _, out _);
            var label = Temp("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            var icon = Temp("Currency", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            RectTransform r = icon.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(70f, 6f);
            r.sizeDelta = new Vector2(70f, 70f);
            Wire(v, ("_actionLabel", label), ("_actionIcon", icon));

            v.SetAction("NOT ENOUGH DIAMOND", false, false, Dummy("gem"));
            Assert.GreaterOrEqual(label.margin.x, 105f, "text starts right of the icon (70 + 35)");
            v.SetAction("EQUIP", true, false);
            Assert.AreEqual(0f, label.margin.x, 0.01f, "no icon, original margin back");
        }

        [Test]
        public void Tile_States_Owned_Locked_Equipped_Price_AndReuse()
        {
            GameObject go = Temp("Tile", typeof(RectTransform));
            var tile = go.AddComponent<CosmeticTileView>();
            GameObject locked = Temp("Locked"), equipped = Temp("Equipped"), selected = Temp("Selected"), price = Temp("Price");
            var priceText = Temp("PriceText", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            var priceIcon = Temp("PriceIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Wire(tile, ("_locked", locked), ("_equipped", equipped), ("_selected", selected), ("_priceRoot", price), ("_priceText", priceText), ("_priceIcon", priceIcon));
            Sprite gem = Dummy("gem");

            tile.Bind(0, null, null, Color.white, owned: false, equipped: false, selected: false, "", gem, "390");
            Assert.IsTrue(locked.activeSelf && price.activeSelf && !equipped.activeSelf);
            Assert.AreEqual("390", priceText.text);

            tile.Bind(1, null, null, Color.white, owned: true, equipped: true, selected: true, "EQUIPPED", gem, "390");
            Assert.IsFalse(locked.activeSelf, "pooled tile reused for an owned item: no padlock");
            Assert.IsFalse(price.activeSelf, "owned items never show a price");
            Assert.IsTrue(equipped.activeSelf && selected.activeSelf);

            tile.Bind(2, null, null, Color.white, owned: true, equipped: false, selected: false, "");
            Assert.IsFalse(locked.activeSelf || equipped.activeSelf || selected.activeSelf || price.activeSelf, "owned, not equipped");

            tile.Bind(3, null, null, Color.white, owned: false, equipped: false, selected: false, "");
            Assert.IsTrue(locked.activeSelf);
            Assert.IsFalse(price.activeSelf, "requirement-locked items (no price) show only the padlock");
        }

        // ------------------------------------------------------------------ V2.1 final polish

        [Test]
        public void V21_TileTemplate_HasExclusiveStateIndicators_Wired()
        {
            EditProfileView v = One<EditProfileView>();
            var template = (CosmeticTileView)Ref(v, "_tileTemplate");
            var ring = (GameObject)Ref(template, "_equippedRing");
            var owned = (GameObject)Ref(template, "_ownedMark");
            var preview = (GameObject)Ref(template, "_previewTag");
            Assert.IsNotNull(ring);
            Assert.IsNotNull(owned);
            Assert.IsNotNull(preview);
            Assert.AreEqual("T_Prof_TileRing", ring.GetComponent<Image>().sprite.name);
            Assert.AreEqual("T_Prof_TileRing", ((GameObject)Ref(template, "_selected")).GetComponent<Image>().sprite.name, "selection = full cyan ring");
            Assert.AreEqual("PREVIEW", preview.GetComponentInChildren<TMP_Text>(true).text);
            Assert.IsNull(((GameObject)Ref(template, "_equipped")).transform.Find("Check"), "equipped = gold ring + chip, no extra icon");
            Assert.IsNotNull(Ref(v, "_previewTag"), "PREVIEW chip under the large preview");
        }

        [Test]
        public void V21_Tile_ShowsOneBorderOneCornerOneChip()
        {
            GameObject go = Temp("Tile", typeof(RectTransform));
            var tile = go.AddComponent<CosmeticTileView>();
            GameObject locked = Temp("Locked"), equipped = Temp("Equipped"), selected = Temp("Selected"), price = Temp("Price");
            GameObject ring = Temp("EquippedRing"), owned = Temp("OwnedMark"), preview = Temp("PreviewTag");
            var priceText = Temp("PriceText", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            Wire(tile, ("_locked", locked), ("_equipped", equipped), ("_selected", selected), ("_priceRoot", price), ("_priceText", priceText),
                ("_equippedRing", ring), ("_ownedMark", owned), ("_previewTag", preview));
            Sprite gem = Dummy("gem");

            int Borders() => (selected.activeSelf ? 1 : 0) + (ring.activeSelf ? 1 : 0);
            int Corners() => (locked.activeSelf ? 1 : 0) + (owned.activeSelf ? 1 : 0);
            int Chips() => (price.activeSelf ? 1 : 0) + (equipped.activeSelf ? 1 : 0) + (preview.activeSelf ? 1 : 0);

            // owned, not selected: check only
            tile.Bind(0, null, null, Color.white, owned: true, equipped: false, selected: false, "");
            Assert.IsTrue(owned.activeSelf);
            Assert.AreEqual((0, 1, 0), (Borders(), Corners(), Chips()));
            // owned + selected: cyan ring + check + PREVIEW
            tile.Bind(0, null, null, Color.white, owned: true, equipped: false, selected: true, "");
            Assert.IsTrue(selected.activeSelf && preview.activeSelf);
            Assert.AreEqual((1, 1, 1), (Borders(), Corners(), Chips()));
            // equipped + selected: ONLY the gold ring and the EQUIPPED chip
            tile.Bind(0, null, null, Color.white, owned: true, equipped: true, selected: true, "EQUIPPED");
            Assert.IsTrue(ring.activeSelf && equipped.activeSelf);
            Assert.IsFalse(selected.activeSelf || preview.activeSelf || owned.activeSelf);
            Assert.AreEqual((1, 0, 1), (Borders(), Corners(), Chips()));
            // locked + selected: cyan ring + padlock + price (no PREVIEW chip on the price slot)
            tile.Bind(0, null, null, Color.white, owned: false, equipped: false, selected: true, "", gem, "950");
            Assert.IsTrue(selected.activeSelf && locked.activeSelf && price.activeSelf);
            Assert.AreEqual((1, 1, 1), (Borders(), Corners(), Chips()));
        }

        [Test]
        public void V21_PreviewTag_And_StateIconHugsTheText()
        {
            EditProfileView v = NewView(out _, out _, out _, out _, out Image icon);
            GameObject tag = Temp("PreviewTag");
            var requirement = Temp("Requirement", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            foreach (RectTransform r in new[] { requirement.rectTransform, icon.rectTransform })
            {
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
                r.pivot = new Vector2(0.5f, 0.5f);
            }

            requirement.rectTransform.anchoredPosition = new Vector2(30f, 218f);
            requirement.rectTransform.sizeDelta = new Vector2(820f, 58f);
            requirement.fontSize = 30f;
            requirement.text = "Cosmetic purchases are coming soon.";
            icon.rectTransform.anchoredPosition = new Vector2(-418f, 218f);
            icon.rectTransform.sizeDelta = new Vector2(50f, 50f);
            Wire(v, ("_previewTag", tag), ("_requirement", requirement));

            v.SetPreviewTag(true);
            Assert.IsTrue(tag.activeSelf);
            v.SetPreviewTag(false);
            Assert.IsFalse(tag.activeSelf);

            v.SetStateIcon(EditProfileView.StateIcon.Locked);
            float textWidth = requirement.GetPreferredValues(requirement.text, 820f, 0f).x;
            float expected = 30f - textWidth * 0.5f - 25f - 12f;
            Assert.AreEqual(expected, icon.rectTransform.anchoredPosition.x, 0.5f, "icon right before the centred text");
            Assert.Greater(icon.rectTransform.anchoredPosition.x, -418f, "no longer stuck at the window edge");
        }

        [Test]
        public void V21_ProfileHeader_ThinOutline_NoEdgeGaps()
        {
            ProfileView pv = One<ProfileView>();
            var bar = (RectTransform)pv.transform.Find("Header/Bar");
            var glossy = (RectTransform)pv.transform.Find("Header/Glossy");
            Assert.LessOrEqual(bar.offsetMin.x, -20f, "dark bar runs past the left screen edge (no cyan strip)");
            Assert.GreaterOrEqual(bar.offsetMax.x, 20f, "and past the right edge");
            // V2.2 (user request): square edge-to-edge glossy band, no rounded ends and no dark rim inside the safe area
            Assert.AreEqual(Vector2.zero, glossy.offsetMin, "glossy band fills the header (left / bottom)");
            Assert.AreEqual(Vector2.zero, glossy.offsetMax, "glossy band fills the header (right / top)");
            var img = glossy.GetComponent<Image>();
            Assert.AreEqual(Image.Type.Simple, img.type, "not a 9-slice: no rounded corners");
            Assert.AreEqual("Assets/_Game/Art/UI/Profile/T_Prof_HeaderSquare.png", AssetDatabase.GetAssetPath(img.sprite));
            Assert.AreEqual(Vector4.zero, img.sprite.border, "square strip, no slice borders");
        }

        [Test]
        public void V21_FriendsTile_UsesOfficialArt_AndEqualIcons_AndFriendCodeCaption()
        {
            ProfileView pv = One<ProfileView>();
            Transform bottom = pv.transform.Find("BottomBar");
            Transform friends = bottom.Find("FriendsTile/Icon");
            Assert.IsNotNull(friends, "Friends tile (built by Social UI)");
            Assert.AreEqual("Assets/_Game/Art/Sprite/MainMenu/Event/friend.png", AssetDatabase.GetAssetPath(friends.GetComponent<Image>().sprite));
            foreach (string tile in new[] { "BackButton", "ProfileButton", "SettingsButton", "FriendsTile" })
                Assert.AreEqual(new Vector2(112f, 112f), ((RectTransform)bottom.Find(tile + "/Icon")).sizeDelta, tile + " icon size");

            var caption = pv.transform.Find("ProfilePage/PlayerInfoCard/LeftColumn/FriendCodePill/Caption")?.GetComponent<TMP_Text>();
            Assert.IsNotNull(caption, "the ALN code is labelled so it is not read as the Player ID");
            Assert.AreEqual("FRIEND CODE", caption.text);
            RectTransform pill = (RectTransform)caption.transform.parent;
            Assert.GreaterOrEqual(pill.anchoredPosition.y - pill.sizeDelta.y * 0.5f, 0f, "pill inside the left column (it overflowed by 5 px before)");
            Assert.Greater(caption.rectTransform.anchoredPosition.y, 0f, "caption above the pill");

            // the identity block no longer crowds: level / energy / account entry each start below the previous one
            Transform left = pv.transform.Find("ProfilePage/PlayerInfoCard/LeftColumn");
            float Bottom(string n) { var r = (RectTransform)left.Find(n); return -r.anchoredPosition.y + r.sizeDelta.y; }
            float Top(string n) => -((RectTransform)left.Find(n)).anchoredPosition.y;
            Assert.GreaterOrEqual(Top("Level") - Bottom("AvatarFrame"), 10f);
            Assert.GreaterOrEqual(Top("Energy") - Bottom("Level"), 14f);
            Assert.GreaterOrEqual(Top("GalacticIdentityEntry") - Bottom("Energy"), 20f);
        }

        [Test]
        public void V21_PlayerFacingWording_AndFriendsLabel()
        {
            string edit = File.ReadAllText(RuntimeUi + "Social/EditProfilePresenter.cs");
            StringAssert.Contains("\"Cosmetic purchases are coming soon.\"", edit);
            StringAssert.DoesNotContain("trusted online wallet - coming soon", edit);
            StringAssert.Contains("_view.SetAction(T(\"cos.unavailable\", \"PURCHASE UNAVAILABLE\"), false, false);", edit, "button stays disabled");

            string social = File.ReadAllText(RuntimeUi + "Social/SocialMenuPresenter.cs");
            StringAssert.DoesNotContain("\"Friends {0}\"", social, "the tile no longer shows the total friend count");
            StringAssert.Contains("_profileScreen.Set(", social);
            StringAssert.Contains("PendingRequests", social, "the badge still comes from the real pending requests");
        }

        // ------------------------------------------------------------------ guard rails (source)

        [Test]
        public void TileTap_IsPreviewOnly_NeverEquipsOrBuys()
        {
            string src = File.ReadAllText(RuntimeUi + "Social/EditProfilePresenter.cs");
            Match m = Regex.Match(src, @"private void Select\(int index\)\s*\{(?<body>[^}]*)\}");
            Assert.IsTrue(m.Success, "Select(int) found");
            string body = m.Groups["body"].Value;
            StringAssert.DoesNotContain("Equip", body);
            StringAssert.DoesNotContain("Purchase", body);
            StringAssert.DoesNotContain("Buy", body);
            StringAssert.Contains("_view.SetStateIcon(", src, "state icon follows the presenter state");
        }

        [Test]
        public void CopyPlayerId_CopiesTheFullAuthId()
        {
            string src = File.ReadAllText(RuntimeUi + "Profile/ProfilePresenter.cs");
            Match m = Regex.Match(src, @"private void HandleCopyIdClicked\(\)\s*\{(?<body>[\s\S]*?)\n        \}");
            Assert.IsTrue(m.Success);
            string body = m.Groups["body"].Value;
            StringAssert.Contains("string id = AuthPlayerId();", body);
            StringAssert.Contains("GUIUtility.systemCopyBuffer = id;", body);
            StringAssert.DoesNotContain("Substring", body, "never a shortened id");
        }
    }
}
