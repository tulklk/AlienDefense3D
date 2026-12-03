using System.Collections.Generic;
using System.IO;
using System.Text;
using AlienDefense.Towers;
using AlienDefense.UI;
using AlienDefense.UI.Defense;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.EditorTools
{
    /// <summary>Builds the in-level Choose Tower card template - one prefab bound from any TowerDefinition - in the look
    /// of the painted Mortar card, and installs three instances of it in Level_01/02/03. Re-runnable:
    /// 1. paints the empty card frame from the Mortar card artwork (title, tower, tagline and badge painted out);
    /// 2. gives every tower a card tagline (only where empty) and a transparent picture rendered from its model (only
    ///    where it has none);
    /// 3. (re)writes Prefabs/UI/Play/TowerChoiceCard.prefab;
    /// 4. swaps the cards of each level's TowerChoiceView for prefab instances (Card0/1/2) and saves the scene.</summary>
    internal static partial class TowerChoiceCardBuilder
    {
        private const string MortarCardPath = "Assets/_Game/Art/Sprite/Play/TowerUpdate/mortaltowerupdatecard.png";
        private const string SpriteFolder = "Assets/_Game/Art/Sprite/Play/TowerChoice";
        private const string FramePath = SpriteFolder + "/choicecard_frame.png";
        private const string RingPath = SpriteFolder + "/choicecard_rarity_ring.png";
        private const string PrefabFolder = "Assets/_Game/Prefabs/UI/Play";
        internal const string PrefabPath = PrefabFolder + "/TowerChoiceCard.prefab";
        private const string TowerDataFolder = "Assets/_Game/Data/Towers";
        private const string LookPath = "Assets/_Game/Data/UI/TowerCardVisualConfig.asset";
        private const string CardSprites = "Assets/_Game/Art/Sprite/MainMenu/Defense/card/";
        private const string ArrowPath = "Assets/_Game/Art/Sprite/Play/HUD/icon-arrow-up-green.png";
        internal const string EnergyIconPath = "Assets/_Game/Art/Sprite/Play/HUD/enegry-ball.png";
        private const string FontAssetPath = "Assets/_Game/Font/Fredoka-Bold SDF.asset";
        private const string TitleMaterialPath = "Assets/_Game/Font/Materials/Fredoka_Title.mat";
        private const string ButtonMaterialPath = "Assets/_Game/Font/Materials/Fredoka_Button.mat";

        private static readonly string[] LevelScenes =
        {
            "Assets/_Game/Scenes/Levels/Level_01.unity",
            "Assets/_Game/Scenes/Levels/Level_02.unity",
            "Assets/_Game/Scenes/Levels/Level_03.unity",
        };

        /// <summary>The user's taglines, by tower id. Only written into an empty Card Tagline.</summary>
        private static readonly Dictionary<string, string> Taglines = new Dictionary<string, string>
        {
            { "tower_blaster", "Rapid single-target fire" },
            { "tower_frost", "Freeze and slow enemies" },
            { "tower_mortar", "Powerful splash damage" },
            { "tower_pumpkin", "Cursed splash & crowd control" },
            { "tower_gatling", "Extreme rapid-fire damage" },
            { "tower_bloom", "Spore damage over time" },
            { "tower_storm_coil", "Chain lightning specialist" },
            { "tower_cryo", "Heavy freeze control" },
            { "tower_singularity", "Gravity crowd control" },
            { "tower_arc_tesla", "High-voltage elite killer" },
            { "tower_plasma_reactor", "Constant energy damage" },
            { "tower_quantum_missile", "Long-range boss destroyer" },
            { "tower_omega", "Adaptive endgame weapon" },
        };

        // Layout inside the card, in the frame artwork's own proportions (1024 x 1536, measured on the Mortar card).
        // Title may wrap to two lines (Omega Annihilator, Pumpkin Soul Cannon); the rarity capsule sits right under it.
        private static readonly Rect TitleArea = Anchors(104, 112, 920, 292);
        private const float PillCentreY = 322f;
        private static readonly Rect PreviewArea = Anchors(127, 348, 897, 1100);
        private static readonly Rect CostPillArea = Anchors(150, 1100, 874, 1180);
        private static readonly Rect PreviewGlowArea = Anchors(190, 420, 834, 1064);
        private static readonly Rect TaglineArea = Anchors(140, 1180, 884, 1296);
        private static readonly Rect BadgeArea = Anchors(48, 1347, 184, 1483);
        private static readonly Rect LevelArea = Anchors(225, 1370, 820, 1458);
        private static readonly Rect ArrowArea = Anchors(816, 1356, 888, 1450);

        [MenuItem("AlienDefense/Setup/HUD/Build Tower Choice Cards")]
        private static void BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[TowerChoiceCardBuilder] Leave Play mode first.");
                return;
            }

            var report = new StringBuilder("[TowerChoiceCardBuilder]\n");
            Sprite frame = PaintFrame(report);
            PrepareTowers(report);
            RenderPreviews(AllTowerPaths(), report);
            GameObject prefab = BuildPrefab(frame, report);
            InstallInLevels(prefab, report);
            Debug.Log(report.ToString());
        }

        // ============================================================================================ frame

        /// <summary>The Mortar card's frame, border, badge ring and level bar, with a new inside: the old content is
        /// painted out and the field becomes a radial "spotlight" (navy edges -> royal blue -> cyan heart behind the
        /// tower) with soft light rays, a faint sci-fi grid and a dark strip that keeps the tagline readable. The field
        /// blends into a patch interpolated from the original edges, so it meets the painted inner shadow seamlessly.
        /// Also writes the rarity ring (the frame's light border band only, white) that cards tint by rarity.
        /// Written at half size (512 x 768) - plenty for a third of a phone.</summary>
        private static Sprite PaintFrame(StringBuilder report)
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            source.LoadImage(File.ReadAllBytes(MortarCardPath));
            int w = source.width;
            int h = source.height;
            Color32[] px = source.GetPixels32();
            Object.DestroyImmediate(source);

            // Field to refill (top-left origin, inclusive edges sampled from the original).
            const int x0 = 100, x1 = 926, y0 = 110, y1 = 1322;
            const float discX = 116f, discY = 1415f, discR = 79f;

            PaintRarityRing(px, w, h, discX, discY, report);

            Color[] left = EdgeColumn(px, w, h, x0, y0, y1, discX, discY, discR);
            Color[] right = EdgeColumn(px, w, h, x1, y0, y1, discX, discY, discR);
            Color[] top = EdgeRow(px, w, h, y0, x0, x1, discX, discY, discR);
            Color[] bottom = EdgeRow(px, w, h, y1, x0, x1, discX, discY, discR);
            Color c00 = (top[0] + left[0]) * 0.5f;
            Color c10 = (top[x1 - x0] + right[0]) * 0.5f;
            Color c01 = (bottom[0] + left[y1 - y0]) * 0.5f;
            Color c11 = (bottom[x1 - x0] + right[y1 - y0]) * 0.5f;

            var centre = new Vector2(512f, 735f);
            var heart = new Color(0.42f, 0.86f, 1f);
            var royal = new Color(0.04f, 0.45f, 0.95f);
            var navy = new Color(0.01f, 0.17f, 0.52f);
            var rays = new Color(0.55f, 0.9f, 1f);

            for (int y = y0 + 1; y < y1; y++)
            {
                float v = (y - y0) / (float)(y1 - y0);
                for (int x = x0 + 1; x < x1; x++)
                {
                    if (InCircle(x, y, discX, discY, discR + 14f))
                    {
                        continue; // the badge ring stays as painted
                    }

                    float u = (x - x0) / (float)(x1 - x0);
                    Color patch = (1f - u) * left[y - y0] + u * right[y - y0] + (1f - v) * top[x - x0] + v * bottom[x - x0]
                        - ((1f - u) * (1f - v) * c00 + u * (1f - v) * c10 + (1f - u) * v * c01 + u * v * c11);

                    // Elliptical spotlight.
                    float dx = (x - centre.x) / 520f;
                    float dy = (y - centre.y) / 690f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = d < 0.5f
                        ? Color.Lerp(heart, royal, Mathf.SmoothStep(0f, 1f, d / 0.5f))
                        : Color.Lerp(royal, navy, Mathf.SmoothStep(0f, 1f, (d - 0.5f) / 0.65f));

                    // Soft light burst behind the tower.
                    float angle = Mathf.Atan2(y - centre.y, x - centre.x);
                    float ray = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(angle * 11f + 0.7f), 7f);
                    float rayFade = Mathf.Clamp01(1f - d / 0.95f);
                    c = Color.Lerp(c, rays, ray * rayFade * rayFade * 0.2f);

                    // Faint grid, weaker where the tower stands.
                    float gx = Mathf.Abs(Mathf.Repeat(x - 512f + 22f, 44f) - 22f);
                    float gy = Mathf.Abs(Mathf.Repeat(y - 735f + 22f, 44f) - 22f);
                    float line = Mathf.Max(1f - Mathf.Clamp01(gx - 0.6f), 1f - Mathf.Clamp01(gy - 0.6f));
                    c = Color.Lerp(c, rays, line * 0.075f * Mathf.Clamp01(0.35f + d));

                    // Tagline strip: a soft dark band so the line reads on any tower colour.
                    float sx = Mathf.Clamp01(Mathf.Min(x - 130f, 894f - x) / 60f);
                    float sy = Mathf.Clamp01(Mathf.Min(y - 1176f, 1300f - y) / 22f);
                    c = Color.Lerp(c, new Color(0.01f, 0.07f, 0.24f), 0.32f * sx * sy);

                    // Seam: within 70 px of the field edge, fade to the patch taken from the original edges.
                    float edge = Mathf.Min(Mathf.Min(x - x0, x1 - x), Mathf.Min(y - y0, y1 - y));
                    c = Color.Lerp(patch, c, Mathf.SmoothStep(0f, 1f, edge / 70f));
                    c.a = 1f;
                    Set(px, w, h, x, y, c);
                }
            }

            // Empty badge face: a radial blue disc, feathered into the ring.
            var inner = new Color(0.16f, 0.66f, 0.98f);
            var outer = new Color(0.0f, 0.33f, 0.78f);
            for (int y = (int)(discY - discR - 2); y <= (int)(discY + discR + 2); y++)
            {
                for (int x = (int)(discX - discR - 2); x <= (int)(discX + discR + 2); x++)
                {
                    float d = Mathf.Sqrt((x - discX) * (x - discX) + (y - discY) * (y - discY));
                    float a = Mathf.Clamp01(discR + 1f - d);
                    if (a <= 0f)
                    {
                        continue;
                    }

                    Color face = Color.Lerp(inner, outer, Mathf.SmoothStep(0f, 1f, d / discR));
                    Color old = Get(px, w, h, x, y);
                    Set(px, w, h, x, y, Color.Lerp(old, face, a));
                }
            }

            // Level bar: a soft gloss on the upper half of its inside.
            for (int y = 1368; y < 1412; y++)
            {
                float k = 0.16f * (1f - (y - 1368) / 44f);
                for (int x = 222; x < 872; x++)
                {
                    float ends = Mathf.Clamp01(Mathf.Min(x - 222, 872 - x) / 24f);
                    Color old = Get(px, w, h, x, y);
                    Set(px, w, h, x, y, Color.Lerp(old, Color.white, k * ends));
                }
            }

            Sprite sprite = WriteHalfSize(px, w, h, FramePath);
            report.AppendLine("Frame: " + FramePath);
            return sprite;
        }

        /// <summary>White copy of the frame's light border band (top and sides, fading out above the level bar). A card
        /// tints it with its rarity colour, so Epic reads purple and Legendary gold while the card stays the Mortar blue.</summary>
        private static void PaintRarityRing(Color32[] px, int w, int h, float discX, float discY, StringBuilder report)
        {
            var ring = new Color32[px.Length];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool insideField = x >= 88 && x <= 936 && y >= 96 && y <= 1332;
                    if (insideField || y > 1340 || InCircle(x, y, discX, discY, 112f))
                    {
                        continue;
                    }

                    Color32 c = px[(h - 1 - y) * w + x];
                    if (c.b < 200 || c.g < 140)
                    {
                        continue;
                    }

                    float lum = Mathf.Clamp01((c.r + c.g + c.b) / 765f * 1.35f);
                    float fade = 1f - Mathf.SmoothStep(0f, 1f, (y - 1240f) / 100f);
                    byte l = (byte)(lum * 255f);
                    ring[(h - 1 - y) * w + x] = new Color32(l, l, l, (byte)(255f * fade));
                }
            }

            WriteHalfSize(ring, w, h, RingPath);
            report.AppendLine("Rarity ring: " + RingPath);
        }

        /// <summary>2x2 box filter to half size, saved and imported as a sprite.</summary>
        private static Sprite WriteHalfSize(Color32[] px, int w, int h, string path)
        {
            int ow = w / 2, oh = h / 2;
            var output = new Color32[ow * oh];
            for (int y = 0; y < oh; y++)
            {
                for (int x = 0; x < ow; x++)
                {
                    int i = y * 2 * w + x * 2;
                    Color sum = (Color)px[i] + px[i + 1] + px[i + w] + px[i + w + 1];
                    output[y * ow + x] = sum * 0.25f;
                }
            }

            var texture = new Texture2D(ow, oh, TextureFormat.RGBA32, false);
            texture.SetPixels32(output);
            texture.Apply();
            EnsureFolder(SpriteFolder);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            ImportSprite(path, 1024);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Plain card background: blue, no cyan border / outline / text / tower.</summary>
        private static bool IsBackground(Color32 c)
        {
            return c.r < 40 && c.b > 150 && c.g < 170;
        }

        private static Color[] EdgeColumn(Color32[] px, int w, int h, int x, int y0, int y1, float cx, float cy, float cr)
        {
            var values = new Color[y1 - y0 + 1];
            var valid = new bool[values.Length];
            for (int y = y0; y <= y1; y++)
            {
                valid[y - y0] = Average(px, w, h, x - 3, x + 3, y - 2, y + 2, cx, cy, cr, out values[y - y0]);
            }

            return Smooth(Fill(values, valid), 16);
        }

        private static Color[] EdgeRow(Color32[] px, int w, int h, int y, int x0, int x1, float cx, float cy, float cr)
        {
            var values = new Color[x1 - x0 + 1];
            var valid = new bool[values.Length];
            for (int x = x0; x <= x1; x++)
            {
                valid[x - x0] = Average(px, w, h, x - 2, x + 2, y - 3, y + 3, cx, cy, cr, out values[x - x0]);
            }

            return Smooth(Fill(values, valid), 16);
        }

        private static bool Average(Color32[] px, int w, int h, int xa, int xb, int ya, int yb, float cx, float cy, float cr, out Color result)
        {
            Color sum = Color.clear;
            int n = 0;
            for (int y = ya; y <= yb; y++)
            {
                for (int x = xa; x <= xb; x++)
                {
                    if (InCircle(x, y, cx, cy, cr + 18f))
                    {
                        continue;
                    }

                    Color32 c = px[(h - 1 - y) * w + x];
                    if (IsBackground(c))
                    {
                        sum += c;
                        n++;
                    }
                }
            }

            result = n > 0 ? sum / n : Color.clear;
            return n > 0;
        }

        /// <summary>Gaps (text, tower, badge) take the linear blend of the nearest valid samples either side.</summary>
        private static Color[] Fill(Color[] values, bool[] valid)
        {
            int last = -1;
            for (int i = 0; i < values.Length; i++)
            {
                if (!valid[i])
                {
                    continue;
                }

                if (last < 0)
                {
                    for (int j = 0; j < i; j++)
                    {
                        values[j] = values[i];
                    }
                }
                else
                {
                    for (int j = last + 1; j < i; j++)
                    {
                        values[j] = Color.Lerp(values[last], values[i], (j - last) / (float)(i - last));
                    }
                }

                last = i;
            }

            for (int j = last + 1; j < values.Length && last >= 0; j++)
            {
                values[j] = values[last];
            }

            return values;
        }

        private static Color[] Smooth(Color[] values, int radius)
        {
            var result = new Color[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                Color sum = Color.clear;
                int n = 0;
                for (int j = Mathf.Max(0, i - radius); j <= Mathf.Min(values.Length - 1, i + radius); j++)
                {
                    sum += values[j];
                    n++;
                }

                result[i] = sum / n;
            }

            return result;
        }

        private static bool InCircle(float x, float y, float cx, float cy, float r)
        {
            return (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;
        }

        private static Color Get(Color32[] px, int w, int h, int x, int y)
        {
            return px[(h - 1 - y) * w + x];
        }

        private static void Set(Color32[] px, int w, int h, int x, int y, Color c)
        {
            px[(h - 1 - y) * w + x] = c;
        }

        // ============================================================================================ tower data

        /// <summary>Card taglines, written only where empty (the Inspector value always wins).</summary>
        private static void PrepareTowers(StringBuilder report)
        {
            foreach (string path in AllTowerPaths())
            {
                var tower = AssetDatabase.LoadAssetAtPath<TowerDefinition>(path);
                if (tower == null)
                {
                    continue;
                }

                var so = new SerializedObject(tower);
                SerializedProperty tagline = so.FindProperty("_cardTagline");
                if (string.IsNullOrEmpty(tagline.stringValue) && Taglines.TryGetValue(tower.Id, out string line))
                {
                    tagline.stringValue = line;
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(tower);
                report.AppendLine(tower.Id + ": \"" + tower.CardTagline + "\"");
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>What the card photographs: Preview Prefab, else the Phase 1 model, else the source of the gameplay
        /// prefab's "Model..." child.</summary>
        internal static GameObject ModelSource(TowerDefinition tower)
        {
            if (tower.PreviewPrefab != null)
            {
                return tower.PreviewPrefab;
            }

            // The card shows what the player builds: Phase 1.
            GameObject phase1 = tower.GetPhaseModel(1);
            if (phase1 != null)
            {
                return phase1;
            }

            if (tower.Prefab == null)
            {
                return null;
            }

            foreach (Transform child in tower.Prefab.transform)
            {
                if (child.name.StartsWith("Model"))
                {
                    var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(child.gameObject);
                    return source != null && source != tower.Prefab.gameObject ? source : null;
                }
            }

            return null;
        }

        // ============================================================================================ prefab

        private static GameObject BuildPrefab(Sprite frame, StringBuilder report)
        {
            EnsureFolder(PrefabFolder);
            var look = AssetDatabase.LoadAssetAtPath<TowerCardVisualConfig>(LookPath);
            Sprite glowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardSprites + "card_outer_glow.png");
            Sprite radial = AssetDatabase.LoadAssetAtPath<Sprite>(CardSprites + "radial_glow.png");
            Sprite pill = AssetDatabase.LoadAssetAtPath<Sprite>(CardSprites + "pill_badge.png");
            Sprite lockIcon = AssetDatabase.LoadAssetAtPath<Sprite>(CardSprites + "icon_lock.png");
            Sprite arrow = AssetDatabase.LoadAssetAtPath<Sprite>(ArrowPath);

            var root = new GameObject("TowerChoiceCard", typeof(RectTransform));
            try
            {
                var hit = root.AddComponent<Image>();
                hit.color = new Color(1f, 1f, 1f, 0f); // invisible; it is what receives the tap
                hit.raycastTarget = true;
                var button = root.AddComponent<Button>();
                button.targetGraphic = hit;
                button.transition = Selectable.Transition.None; // the card animates itself

                RectTransform visual = NewRect("Visual", root.transform);
                Stretch(visual);
                var fitter = visual.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fitter.aspectRatio = 1024f / 1536f;
                var group = visual.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;

                // Behind the card: a thin rarity glow (kept inside the gap between cards) and the stronger pick glow.
                Image rarityGlow = NewImage("RarityGlow", visual, glowSprite, Image.Type.Sliced);
                Outset(rarityGlow.rectTransform, 0.028f, 0.019f);
                rarityGlow.pixelsPerUnitMultiplier = 1.6f;
                Image selectedGlow = NewImage("SelectedGlow", visual, glowSprite, Image.Type.Sliced);
                Outset(selectedGlow.rectTransform, 0.045f, 0.03f);
                selectedGlow.pixelsPerUnitMultiplier = 1.3f;
                selectedGlow.enabled = false;

                Image frameImage = NewImage("Frame", visual, frame, Image.Type.Simple);
                Stretch(frameImage.rectTransform);
                Image ring = NewImage("RarityRing", visual, AssetDatabase.LoadAssetAtPath<Sprite>(RingPath), Image.Type.Simple);
                Stretch(ring.rectTransform);

                Image previewGlow = NewImage("PreviewGlow", visual, radial, Image.Type.Simple);
                Place(previewGlow.rectTransform, PreviewGlowArea);
                Image preview = NewImage("Preview", visual, null, Image.Type.Simple);
                preview.preserveAspect = true;
                Place(preview.rectTransform, PreviewArea);

                TMP_Text title = NewText("Name", visual, "Mortar Tower", 34f, TitleMaterialPath);
                Place(title.rectTransform, TitleArea);
                title.enableAutoSizing = true;
                title.fontSizeMin = 19f;
                title.fontSizeMax = 34f;
                title.lineSpacing = -18f;
                title.textWrappingMode = TextWrappingModes.Normal;
                title.overflowMode = TextOverflowModes.Ellipsis;

                // Rarity capsule: hugs its label (layout group + size fitter), small, under the title.
                Image pillImage = NewImage("RarityPill", visual, pill, Image.Type.Sliced);
                RectTransform pillRect = pillImage.rectTransform;
                pillRect.anchorMin = pillRect.anchorMax = new Vector2(0.5f, 1f - PillCentreY / 1536f);
                pillRect.pivot = new Vector2(0.5f, 0.5f);
                pillRect.sizeDelta = new Vector2(70f, 20f);
                pillImage.pixelsPerUnitMultiplier = 3.1f;
                var pillLayout = pillImage.gameObject.AddComponent<HorizontalLayoutGroup>();
                pillLayout.padding = new RectOffset(10, 10, 0, 0);
                pillLayout.childAlignment = TextAnchor.MiddleCenter;
                pillLayout.childControlWidth = true;
                pillLayout.childControlHeight = true;
                pillLayout.childForceExpandWidth = false;
                pillLayout.childForceExpandHeight = true;
                var pillFit = pillImage.gameObject.AddComponent<ContentSizeFitter>();
                pillFit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                TMP_Text rarity = NewText("RarityLabel", pillRect, "EPIC", 13f, ButtonMaterialPath);
                rarity.characterSpacing = 5f;
                rarity.textWrappingMode = TextWrappingModes.NoWrap;

                TMP_Text tagline = NewText("Tagline", visual, "Powerful splash damage", 19f, ButtonMaterialPath);
                Place(tagline.rectTransform, TaglineArea);
                tagline.enableAutoSizing = true;
                tagline.fontSizeMin = 12f;
                tagline.fontSizeMax = 19f;
                tagline.textWrappingMode = TextWrappingModes.NoWrap; // one line
                tagline.color = new Color(0.88f, 0.97f, 1f);

                Image badge = NewImage("ElementIcon", visual, null, Image.Type.Simple);
                badge.preserveAspect = true;
                Place(badge.rectTransform, BadgeArea);

                TMP_Text level = NewText("LevelText", visual, "Lvl. 1", 28f, ButtonMaterialPath);
                Place(level.rectTransform, LevelArea);
                level.enableAutoSizing = true;
                level.fontSizeMin = 14f;
                level.fontSizeMax = 28f;

                Image upgrade = NewImage("UpgradeIndicator", visual, arrow, Image.Type.Simple);
                upgrade.preserveAspect = true;
                Place(upgrade.rectTransform, ArrowArea);
                upgrade.gameObject.SetActive(false);

                // Energy price: a dim cover for cards that cannot be built yet (frame-shaped, the rarity colour shows
                // through), then the cost pill above it so the price always reads at full strength.
                Image dim = NewImage("DimOverlay", visual, frame, Image.Type.Simple);
                Stretch(dim.rectTransform);
                dim.color = new Color(0f, 0.02f, 0.08f, 0.3f);
                dim.enabled = false;

                Image costPill = NewImage("CostPill", visual, pill, Image.Type.Sliced);
                Place(costPill.rectTransform, CostPillArea);
                costPill.pixelsPerUnitMultiplier = 2.4f;
                costPill.color = new Color(0.02f, 0.06f, 0.18f, 0.88f);
                Image costIcon = NewImage("EnergyIcon", costPill.rectTransform, AssetDatabase.LoadAssetAtPath<Sprite>(EnergyIconPath), Image.Type.Simple);
                costIcon.preserveAspect = true;
                Place(costIcon.rectTransform, Rect.MinMaxRect(0.03f, 0.08f, 0.15f, 0.92f));
                TMP_Text costText = NewText("CostText", costPill.rectTransform, "10", 24f, TitleMaterialPath);
                Place(costText.rectTransform, Rect.MinMaxRect(0.16f, 0f, 0.56f, 1f));
                costText.alignment = TextAlignmentOptions.MidlineLeft;
                costText.enableAutoSizing = true;
                costText.fontSizeMin = 14f;
                costText.fontSizeMax = 24f;
                costText.textWrappingMode = TextWrappingModes.NoWrap;
                TMP_Text statusText = NewText("StatusText", costPill.rectTransform, "READY", 18f, ButtonMaterialPath);
                Place(statusText.rectTransform, Rect.MinMaxRect(0.5f, 0f, 0.96f, 1f));
                statusText.alignment = TextAlignmentOptions.MidlineRight;
                statusText.enableAutoSizing = true;
                statusText.fontSizeMin = 11f;
                statusText.fontSizeMax = 18f;
                statusText.textWrappingMode = TextWrappingModes.NoWrap;

                Image locked = NewImage("LockedOverlay", visual, frame, Image.Type.Simple);
                Stretch(locked.rectTransform);
                locked.color = new Color(0.02f, 0.05f, 0.1f, 0.55f);
                Image lockImage = NewImage("Lock", locked.rectTransform, lockIcon, Image.Type.Simple);
                lockImage.preserveAspect = true;
                Place(lockImage.rectTransform, Anchors(392, 600, 632, 840));
                locked.gameObject.SetActive(false);

                var view = root.AddComponent<TowerChoiceCardView>();
                var so = new SerializedObject(view);
                so.FindProperty("_button").objectReferenceValue = button;
                so.FindProperty("_visualRoot").objectReferenceValue = visual;
                so.FindProperty("_group").objectReferenceValue = group;
                so.FindProperty("_look").objectReferenceValue = look;
                so.FindProperty("_frame").objectReferenceValue = frameImage;
                so.FindProperty("_rarityRing").objectReferenceValue = ring;
                so.FindProperty("_rarityGlow").objectReferenceValue = rarityGlow;
                so.FindProperty("_previewGlow").objectReferenceValue = previewGlow;
                so.FindProperty("_preview").objectReferenceValue = preview;
                so.FindProperty("_placeholder").objectReferenceValue = lockIcon;
                so.FindProperty("_name").objectReferenceValue = title;
                so.FindProperty("_rarityPill").objectReferenceValue = pillImage;
                so.FindProperty("_rarityLabel").objectReferenceValue = rarity;
                so.FindProperty("_tagline").objectReferenceValue = tagline;
                so.FindProperty("_elementIcon").objectReferenceValue = badge;
                so.FindProperty("_level").objectReferenceValue = level;
                so.FindProperty("_upgradeIndicator").objectReferenceValue = upgrade.gameObject;
                so.FindProperty("_lockedOverlay").objectReferenceValue = locked.gameObject;
                so.FindProperty("_selectedGlow").objectReferenceValue = selectedGlow;
                so.FindProperty("_costPill").objectReferenceValue = costPill;
                so.FindProperty("_costIcon").objectReferenceValue = costIcon;
                so.FindProperty("_costText").objectReferenceValue = costText;
                so.FindProperty("_statusText").objectReferenceValue = statusText;
                so.FindProperty("_dimOverlay").objectReferenceValue = dim;
                so.ApplyModifiedPropertiesWithoutUndo();

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                report.AppendLine("Prefab: " + PrefabPath);
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ============================================================================================ scenes

        private static void InstallInLevels(GameObject prefab, StringBuilder report)
        {
            EditorSceneManager.SaveOpenScenes(); // like the thumbnail renderer: nothing open is lost
            SceneSetup[] before = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string path in LevelScenes)
                {
                    Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    report.AppendLine(scene.name + ": " + InstallCards(prefab));
                    EditorSceneManager.SaveScene(scene);
                }
            }
            finally
            {
                if (before.Length > 0)
                {
                    EditorSceneManager.RestoreSceneManagerSetup(before);
                }
            }
        }

        /// <summary>Replaces the open scene's Choose Tower cards with three prefab instances and wires the view.
        /// Everything else of the panel (sheet, header, Refresh button, gems) is left as it is.</summary>
        internal static string InstallCards(GameObject prefab)
        {
            var view = Object.FindFirstObjectByType<TowerChoiceView>(FindObjectsInactive.Include);
            if (view == null)
            {
                return "no TowerChoiceView";
            }

            Transform row = FindDeep(view.transform, "CardsRow");
            if (row == null)
            {
                return "no CardsRow under " + view.name;
            }

            for (int i = row.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(row.GetChild(i).gameObject);
            }

            var cards = new TowerChoiceCardView[3];
            for (int i = 0; i < cards.Length; i++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, row);
                instance.name = "Card" + i;
                cards[i] = instance.GetComponent<TowerChoiceCardView>();
            }

            var so = new SerializedObject(view);
            SerializedProperty array = so.FindProperty("_cards");
            array.arraySize = cards.Length;
            for (int i = 0; i < cards.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = cards[i];
            }

            so.FindProperty("_cardInDuration").floatValue = 0.2f;
            so.FindProperty("_cardStagger").floatValue = 0.05f;
            InstallPanelExtras(view, so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
            return "3 cards installed";
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }

        // ============================================================================================ helpers

        /// <summary>Pixel box on the 1024 x 1536 artwork (top-left origin) -> anchor rect (bottom-left origin).</summary>
        private static Rect Anchors(float left, float top, float right, float bottom)
        {
            return Rect.MinMaxRect(left / 1024f, 1f - bottom / 1536f, right / 1024f, 1f - top / 1536f);
        }

        private static void Place(RectTransform rect, Rect anchors)
        {
            rect.anchorMin = anchors.min;
            rect.anchorMax = anchors.max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void Outset(RectTransform rect, float x, float y)
        {
            rect.anchorMin = new Vector2(-x, -y);
            rect.anchorMax = new Vector2(1f + x, 1f + y);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Image.Type type)
        {
            RectTransform rect = NewRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = type;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text NewText(string name, Transform parent, string content, float size, string materialPath)
        {
            RectTransform rect = NewRect(name, parent);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (font != null)
            {
                text.font = font;
            }

            if (material != null)
            {
                text.fontSharedMaterial = material; // shared outlined material - no per-label clone
            }

            text.text = content;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static void ImportSprite(string path, int maxSize)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = maxSize;
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.format = TextureImporterFormat.ASTC_5x5; // NPOT-safe, unlike the ETC default
            android.maxTextureSize = maxSize;
            android.compressionQuality = 100;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
