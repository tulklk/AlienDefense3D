using System.IO;
using AlienDefense.UI.Profile;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.Profile
{
    /// <summary>Player Profile left column polish (user request 2026-11-27): a tidy, squarer Energy bar (small corner radius, the bolt
    /// inside the bar, a fill drawn at its exact pixel size so the corners never stretch) and a compact one-line "Continue with Google"
    /// button whose label is centred on the button. Used by the source builders (menu 44 Energy, menu 48 Google entry) and by
    /// <see cref="Apply"/> to update the saved MainMenu in place.</summary>
    public static class ProfileCardPolish
    {
        private const string MainMenuScene = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string FillPath = "Assets/_Game/Art/UI/Profile/T_Prof_EnergyFillSquare.png";

        // Energy bar (column is 330 wide)
        public const float EnergyWidth = 320f, EnergyHeight = 70f, EnergyTop = -392f, EnergyInset = 6f, EnergyCorner = 14f;
        public const float BoltSize = 62f;

        // Google button
        public const float GoogleWidth = 320f, GoogleHeight = 76f, GoogleCorner = 18f, GoogleLogo = 30f, GoogleLogoMargin = 14f;
        public const float GoogleFont = 24f, GoogleFontMin = 21f;

        /// <summary>Label side inset: the logo zone (margin + logo + gap) mirrored on both sides, so the text is centred on the button.</summary>
        public static float GoogleLabelInset => GoogleLogoMargin + GoogleLogo + 6f;

        [MenuItem("AlienDefense/Setup/44b. Polish Profile Energy Bar + Google Button")]
        public static void Menu() => Debug.Log("[ProfileCardPolish] " + Apply());

        public static string Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != MainMenuScene)
            {
                if (scene.isDirty) return "ABORT: active scene has unsaved changes";
                scene = EditorSceneManager.OpenScene(MainMenuScene, OpenSceneMode.Single);
            }

            var view = Object.FindFirstObjectByType<ProfileView>(FindObjectsInactive.Include);
            if (view == null) return "ABORT: no ProfileView in MainMenu";
            var card = new SerializedObject(view).FindProperty("_card").objectReferenceValue as RectTransform;
            Transform left = card != null ? card.Find("LeftColumn") : null;
            if (left == null) return "ABORT: no LeftColumn";

            string log = "";
            var energy = left.Find("Energy") as RectTransform;
            if (energy != null)
            {
                Energy(energy, energy.Find("Track")?.GetComponent<Image>(), energy.Find("Fill")?.GetComponent<Image>(), energy.Find("Icon")?.GetComponent<Image>(),
                    energy.Find("Value")?.GetComponent<TMP_Text>());
                log += "energy bar " + EnergyWidth + "x" + EnergyHeight + "; ";
            }
            else log += "WARNING no Energy; ";

            Transform entry = left.Find("GalacticIdentityEntry");
            Transform google = entry != null ? entry.Find("ContinueWithGoogle") : null;
            if (google != null)
            {
                Google((RectTransform)google, google.Find("Label")?.GetComponent<TextMeshProUGUI>(), google.Find("GoogleLogo")?.GetComponent<Image>(), entry.Find("Status") as RectTransform);
                log += "Google button " + GoogleWidth + "x" + GoogleHeight + " one line";
            }
            else log += "WARNING no Google entry (run menu 48)";

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return log;
        }

        // ------------------------------------------------------------------ energy

        public static void Energy(RectTransform energy, Image track, Image fill, Image bolt, TMP_Text value)
        {
            energy.anchorMin = energy.anchorMax = new Vector2(0.5f, 1f);
            energy.pivot = new Vector2(0.5f, 1f);
            energy.anchoredPosition = new Vector2(0f, EnergyTop);
            energy.sizeDelta = new Vector2(EnergyWidth, EnergyHeight);

            if (track != null)
            {
                // the existing navy track, sliced with a smaller corner (border 40 px drawn as ~14 px)
                track.type = Image.Type.Sliced;
                track.pixelsPerUnitMultiplier = 34f / EnergyCorner;
                Stretch(track.rectTransform, 0f);
                EditorUtility.SetDirty(track);
            }

            if (fill != null)
            {
                int w = Mathf.RoundToInt(EnergyWidth - EnergyInset * 2f), h = Mathf.RoundToInt(EnergyHeight - EnergyInset * 2f);
                fill.sprite = FillSprite(w, h, EnergyCorner - EnergyInset * 0.5f);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
                fill.preserveAspect = false;
                Stretch(fill.rectTransform, EnergyInset);
                EditorUtility.SetDirty(fill);
            }

            if (bolt != null)
            {
                // inside the bar (it used to be 96 px and stick out of the left end)
                RectTransform b = bolt.rectTransform;
                b.anchorMin = b.anchorMax = new Vector2(0f, 0.5f);
                b.pivot = new Vector2(0.5f, 0.5f);
                b.anchoredPosition = new Vector2(EnergyInset + BoltSize * 0.5f, 0f);
                b.sizeDelta = new Vector2(BoltSize, BoltSize);
                bolt.preserveAspect = true;
                EditorUtility.SetDirty(bolt);
            }

            if (value != null)
            {
                RectTransform t = value.rectTransform;
                t.anchorMin = Vector2.zero;
                t.anchorMax = Vector2.one;
                t.offsetMin = new Vector2(EnergyInset + BoltSize, 0f); // centred in the part right of the bolt
                t.offsetMax = new Vector2(-12f, 0f);
                value.alignment = TextAlignmentOptions.Center;
                value.enableAutoSizing = true;
                value.fontSizeMax = 40f;
                value.fontSizeMin = 26f;
                value.textWrappingMode = TextWrappingModes.NoWrap;
                EditorUtility.SetDirty(value);
            }
        }

        private static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>Gold fill painted at the exact on-screen size (a Filled image cannot be 9-sliced, so stretching would distort the
        /// corners): vertical gold gradient, soft top highlight, anti-aliased small-radius corners.</summary>
        private static Sprite FillSprite(int w, int h, float radius)
        {
            var top = new Color(1f, 0.91f, 0.35f, 1f);
            var bottom = new Color(0.96f, 0.62f, 0.12f, 1f);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1); // 0 bottom .. 1 top
                Color c = Color.Lerp(bottom, top, v);
                if (v > 0.62f) c = Color.Lerp(c, Color.white, (v - 0.62f) / 0.38f * 0.28f); // glossy top band
                for (int x = 0; x < w; x++)
                {
                    float qx = Mathf.Max(Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - radius), 0f);
                    float qy = Mathf.Max(Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - radius), 0f);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) - radius;
                    float a = Mathf.Clamp01(0.5f - d);
                    px[y * w + x] = new Color(c.r, c.g, c.b, a);
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(FillPath));
            File.WriteAllBytes(FillPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(FillPath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(FillPath);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed; // small NPOT strip: crisp edges, ~70 KB
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(FillPath);
        }

        // ------------------------------------------------------------------ Google

        /// <summary>Compact branded button: one line, label centred on the button (symmetric insets), small G mark on the left, tighter
        /// corners. The status line sits just above it.</summary>
        public static void Google(RectTransform button, TextMeshProUGUI label, Image logo, RectTransform status)
        {
            button.anchorMin = button.anchorMax = new Vector2(0.5f, 0.5f);
            button.pivot = new Vector2(0.5f, 0.5f);
            button.anchoredPosition = new Vector2(0f, -14f);
            button.sizeDelta = new Vector2(GoogleWidth, GoogleHeight);
            var bg = button.GetComponent<Image>();
            if (bg != null)
            {
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 40f / GoogleCorner; // the 40 px sprite border drawn as an ~18 px corner
                EditorUtility.SetDirty(bg);
            }

            if (status != null)
            {
                status.anchoredPosition = new Vector2(0f, -14f + GoogleHeight * 0.5f + 26f);
                EditorUtility.SetDirty(status);
            }

            if (logo != null)
            {
                RectTransform l = logo.rectTransform;
                l.anchorMin = l.anchorMax = new Vector2(0f, 0.5f);
                l.pivot = new Vector2(0.5f, 0.5f);
                l.anchoredPosition = new Vector2(GoogleLogoMargin + GoogleLogo * 0.5f, 0f);
                l.sizeDelta = new Vector2(GoogleLogo, GoogleLogo);
                logo.preserveAspect = true;
                EditorUtility.SetDirty(logo);
            }

            if (label != null)
            {
                RectTransform t = label.rectTransform;
                t.anchorMin = Vector2.zero;
                t.anchorMax = Vector2.one;
                t.pivot = new Vector2(0.5f, 0.5f);
                t.offsetMin = new Vector2(GoogleLabelInset, 4f);
                t.offsetMax = new Vector2(-GoogleLabelInset, -4f);
                label.text = "Continue with Google";
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.enableAutoSizing = true;
                label.fontSizeMax = GoogleFont;
                label.fontSizeMin = GoogleFontMin;
                label.lineSpacing = 0f;
                EditorUtility.SetDirty(label);
            }
        }
    }
}
