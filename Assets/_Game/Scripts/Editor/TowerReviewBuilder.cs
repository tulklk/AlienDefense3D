using System.Collections.Generic;
using System.Text;
using AlienDefense.EditorTools.TowerModels;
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
    /// <summary>"AlienDefense/Setup/38. Build Tower 3D Review" - makes every Tower Collection card open the same 3D
    /// review, and makes the UFO Base card show the Base the levels really use. Re-runnable; each step is idempotent:
    ///
    /// 1. The Base model is the UFO Base headquarters master prefab (AlienDefense/Setup/46, PF_BaseHQ) - the one visual
    ///    source for the levels, the card thumbnail and the review. (Before 2026-11-18: PF_PlayerBase, kept for rollback.)
    /// 2. The levels get the headquarters through BaseHeadquartersLevelIntegrator (menu 47), never the old base.
    /// 3. Thumb_UFOBase.png rendered in the showcase towers' thumbnail studio -> DefenseMetaConfig._baseIcon, and
    ///    _basePreviewModel = the headquarters master prefab.
    /// 4. Announced cards: PreviewPrefab (PF_Tower_*) and an About text when empty.
    /// 5. MainMenu review popup: status strip under the level plate, status panel (how to get + Go button) that
    ///    replaces the level-up panel for view-only towers, the 3D picture on the About page, drag-to-rotate.</summary>
    public static class TowerReviewBuilder
    {
        private const string MainMenuPath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string ConfigPath = "Assets/_Game/Data/Towers/DefenseMetaConfig.asset";
        private const string BaseFbxPath = "Assets/_Game/Models/Base/futuristic+base+3d+model/tripo_convert_cae021c1-8485-4d8b-ab07-7a41ecea1a35.fbx";
        private const string BaseMobileMeshPath = "Assets/_Game/Models/Optimized/tripo_node_cae021c1_Mobile.asset";
        public const string PlayerBasePrefabPath = "Assets/_Game/Prefabs/Base/PF_PlayerBase.prefab";
        private const float BaseGameplayScale = 10f; // the levels' PlayerBase scale
        private const float BaseThumbYaw = 160f; // the headquarters door (+Z) towards the thumbnail camera
        private const string FontPath = "Assets/_Game/Font/Fredoka-Bold SDF.asset";
        private const string TitleMaterialPath = "Assets/_Game/Font/Materials/Fredoka_Title.mat";

        private static readonly string[] LevelScenes =
        {
            "Assets/_Game/Scenes/Levels/Level_01.unity",
            "Assets/_Game/Scenes/Levels/Level_02.unity",
            "Assets/_Game/Scenes/Levels/Level_03.unity",
        };

        // Announced card display name -> showcase prefab name + About text (flavour only, no numbers).
        private static readonly Dictionary<string, (string prefab, string about)> Announced = new Dictionary<string, (string, string)>
        {
            ["Pumpkin Soul Cannon"] = ("PF_Tower_PumpkinSoul", "A haunted jack-o'-lantern armed with twin soul cannons. The violet soul orb on its crown feeds every shot with void energy. Earned in the Halloween event."),
            ["Graveyard Gatling"] = ("PF_Tower_GraveyardGatling", "A six-barrel gatling fed by a captured ghost in a glass tank. It sprays toxic rounds across the graveyard. Earned in the Halloween event."),
            ["Bloom Plasma"] = ("PF_Tower_BloomPlasma", "Alien botany meets weaponry: a mechanical flower that opens its petals to focus a living plasma orb. Earned in the Spring Fest event."),
            ["Storm Coil"] = ("PF_Tower_StormCoil", "A copper coil crowned by its own little storm cloud. Lightning gathers in the coil and strikes from the sky. Earned in the Winter event."),
            ["Cryo Obelisk"] = ("PF_Tower_CryoObelisk", "A towering ice crystal guarded by three floating cryo pods that chill everything around it. Earned in the Winter event."),
            ["Singularity"] = ("PF_Tower_Singularity", "A miniature black hole held in place by three orbital rings. Nothing that comes close gets away easily. Earned in the Galaxy event."),
            ["Arc Tesla"] = ("PF_Tower_ArcTesla", "Two Tesla prongs and a floating electric orb: arcs of lightning jump between them and into the enemy. Built in the Engineer's House."),
            ["Plasma Reactor"] = ("PF_Tower_PlasmaReactor", "A glass reactor chamber holding raw plasma, clamped by three containment arms and focused through a single emitter. Unlocked by research."),
            ["Quantum Missile"] = ("PF_Tower_QuantumMissile", "A fan of six alien torpedoes around a sensor dome that tracks targets from far away. Unlocked by clearing the campaign."),
            ["Omega Annihilator"] = ("PF_Tower_OmegaAnnihilator", "The ultimate alien weapon: a floating rail cannon with a blazing cyan core, raised on three stabilizer legs. Only for those who defeat the final boss."),
        };

        private static TMP_FontAsset _font;
        private static Material _titleMaterial;

        [MenuItem("AlienDefense/Setup/38. Build Tower 3D Review")]
        public static void BuildFromMenu()
        {
            Debug.Log(Build());
        }

        public static string Build()
        {
            if (EditorApplication.isPlaying)
            {
                return "[TowerReviewBuilder] Stop Play mode first.";
            }

            var report = new StringBuilder("[TowerReviewBuilder]\n");
            EditorSceneManager.SaveOpenScenes();

            // Since 2026-11-18 the levels' base is the UFO Base headquarters (menu 46 / 47); the old PF_PlayerBase
            // (single Tripo mesh) is kept only for rollback and must not be swapped back into the levels here.
            GameObject basePrefab = BaseHeadquarters.BaseHeadquartersBuilder.EnsureMasterPrefab(report);
            if (basePrefab == null)
            {
                return report.ToString();
            }

            BaseHeadquarters.BaseHeadquartersLevelIntegrator.ApplyToAllLevels(report);
            Sprite thumbnail = ShowcaseTowerBuilder.RenderCardThumbnail(basePrefab, "UFOBase", new Color(0.4f, 0.9f, 1f), BaseThumbYaw);
            report.AppendLine(thumbnail != null ? "Base thumbnail: " + AssetDatabase.GetAssetPath(thumbnail) : "Base thumbnail FAILED");
            AssignData(basePrefab, thumbnail, report);

            Scene menu = SceneManager.GetActiveScene();
            if (menu.path != MainMenuPath)
            {
                menu = EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Single);
            }

            var popup = Object.FindFirstObjectByType<TowerDetailPopupView>(FindObjectsInactive.Include);
            var preview = Object.FindFirstObjectByType<TowerPreviewRenderer>(FindObjectsInactive.Include);
            if (popup == null || preview == null)
            {
                report.AppendLine("MainMenu: TowerDetailPopupView / TowerPreviewRenderer not found - run 31. Build Defense Tab first.");
            }
            else
            {
                report.AppendLine(UpgradePopup(popup, preview));
                report.AppendLine(DefenseUi.DefensePremiumUi.Apply(menu)); // keep the Galactic Defense V2 layout
                EditorSceneManager.MarkSceneDirty(menu);
                EditorSceneManager.SaveScene(menu);
            }

            AssetDatabase.SaveAssets();
            return report.ToString();
        }

        // ------------------------------------------------------------------ 1. Base prefab

        /// <summary>The levels' Base as one prefab: variant of the base FBX, mobile mesh, gameplay scale. Visual only.</summary>
        public static GameObject EnsurePlayerBasePrefab(StringBuilder report)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(BaseMobileMeshPath);
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(BaseFbxPath);
            if (mesh == null || fbx == null)
            {
                report.AppendLine("Base FBX or mobile mesh missing (" + BaseFbxPath + " / " + BaseMobileMeshPath + ") - run AlienDefense/Optimize first.");
                return null;
            }

            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerBasePrefabPath);
            if (existing != null)
            {
                var filter = existing.GetComponentInChildren<MeshFilter>(true);
                if (filter != null && filter.sharedMesh != mesh)
                {
                    GameObject contents = PrefabUtility.LoadPrefabContents(PlayerBasePrefabPath);
                    contents.GetComponentInChildren<MeshFilter>(true).sharedMesh = mesh;
                    PrefabUtility.SaveAsPrefabAsset(contents, PlayerBasePrefabPath);
                    PrefabUtility.UnloadPrefabContents(contents);
                    report.AppendLine("PF_PlayerBase: mesh re-pointed to the mobile mesh.");
                }
                else
                {
                    report.AppendLine("PF_PlayerBase: up to date.");
                }

                return AssetDatabase.LoadAssetAtPath<GameObject>(PlayerBasePrefabPath);
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            instance.name = "PlayerBase";
            instance.transform.localScale = Vector3.one * BaseGameplayScale;
            instance.GetComponentInChildren<MeshFilter>(true).sharedMesh = mesh;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, PlayerBasePrefabPath);
            Object.DestroyImmediate(instance);
            report.AppendLine("PF_PlayerBase: created " + PlayerBasePrefabPath + " (variant of the base FBX, mobile mesh " + mesh.triangles.Length / 3 + " tris).");
            return prefab;
        }

        // ------------------------------------------------------------------ 2. Levels

        private static void ReplaceLevelBases(GameObject prefab, StringBuilder report)
        {
            foreach (string path in LevelScenes)
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.isLoaded;
                if (opened)
                {
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                }

                Transform old = FindPlayerBase(scene);
                if (old == null)
                {
                    report.AppendLine(scene.name + ": no PlayerBase found - skipped.");
                }
                else if (PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject) is GameObject source && AssetDatabase.GetAssetPath(source) == PlayerBasePrefabPath)
                {
                    report.AppendLine(scene.name + ": PlayerBase already uses PF_PlayerBase.");
                }
                else
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    Transform t = instance.transform;
                    t.SetParent(old.parent, false);
                    t.SetSiblingIndex(old.GetSiblingIndex());
                    t.localPosition = old.localPosition;
                    t.localRotation = old.localRotation;
                    t.localScale = old.localScale;
                    instance.name = old.name;
                    instance.layer = old.gameObject.layer;
                    instance.tag = old.gameObject.tag;
                    instance.SetActive(old.gameObject.activeSelf);
                    GameObjectUtility.SetStaticEditorFlags(instance, GameObjectUtility.GetStaticEditorFlags(old.gameObject));
                    var oldRenderer = old.GetComponent<MeshRenderer>();
                    var newRenderer = instance.GetComponent<MeshRenderer>();
                    if (oldRenderer != null && newRenderer != null)
                    {
                        newRenderer.shadowCastingMode = oldRenderer.shadowCastingMode;
                        newRenderer.receiveShadows = oldRenderer.receiveShadows;
                        newRenderer.lightProbeUsage = oldRenderer.lightProbeUsage;
                        newRenderer.reflectionProbeUsage = oldRenderer.reflectionProbeUsage;
                        newRenderer.sharedMaterials = oldRenderer.sharedMaterials;
                    }

                    Vector3 position = old.position;
                    Object.DestroyImmediate(old.gameObject);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    report.AppendLine(scene.name + ": PlayerBase -> PF_PlayerBase instance at " + position + " (same transform).");
                }

                if (opened)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static Transform FindPlayerBase(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "PlayerBase" && t.GetComponent<MeshFilter>() != null)
                    {
                        return t;
                    }
                }
            }

            return null;
        }

        // ------------------------------------------------------------------ 3-4. Data

        private static void AssignData(GameObject basePrefab, Sprite thumbnail, StringBuilder report)
        {
            var config = AssetDatabase.LoadAssetAtPath<DefenseMetaConfig>(ConfigPath);
            if (config == null)
            {
                report.AppendLine("DefenseMetaConfig missing.");
                return;
            }

            var so = new SerializedObject(config);
            so.FindProperty("_basePreviewModel").objectReferenceValue = basePrefab;
            if (thumbnail != null)
            {
                so.FindProperty("_baseIcon").objectReferenceValue = thumbnail;
            }

            var prefabs = new Dictionary<string, GameObject>();
            foreach (string guid in AssetDatabase.FindAssets("PF_Tower_ t:Prefab", new[] { "Assets/_Game/Models/Towers" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (prefab != null)
                {
                    prefabs[prefab.name] = prefab;
                }
            }

            SerializedProperty cards = so.FindProperty("_comingSoonCards");
            int linked = 0, described = 0;
            for (int i = 0; i < cards.arraySize; i++)
            {
                SerializedProperty card = cards.GetArrayElementAtIndex(i);
                string name = card.FindPropertyRelative("DisplayName").stringValue;
                if (!Announced.TryGetValue(name, out (string prefab, string about) info))
                {
                    report.AppendLine("Announced card '" + name + "': no showcase model known - review shows its picture.");
                    continue;
                }

                SerializedProperty previewPrefab = card.FindPropertyRelative("PreviewPrefab");
                if (previewPrefab.objectReferenceValue == null && prefabs.TryGetValue(info.prefab, out GameObject model))
                {
                    previewPrefab.objectReferenceValue = model;
                    linked++;
                }

                SerializedProperty description = card.FindPropertyRelative("Description");
                if (string.IsNullOrEmpty(description.stringValue))
                {
                    description.stringValue = info.about;
                    described++;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            report.AppendLine("DefenseMetaConfig: base preview = PF_PlayerBase, base card picture = Thumb_UFOBase; " + linked + " announced cards linked to their 3D model, " + described + " About texts added.");
        }

        // ------------------------------------------------------------------ 5. Popup UI

        /// <summary>Adds the review's status UI and About picture to the existing popup (DefenseTabBuilder's layout)
        /// and wires them. Recreates only its own children, so it can run again after a Defense tab rebuild.</summary>
        public static string UpgradePopup(TowerDetailPopupView view, TowerPreviewRenderer renderer)
        {
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            _titleMaterial = AssetDatabase.LoadAssetAtPath<Material>(TitleMaterialPath);
            Transform content = view.transform.Find("Panel/Frame/Content");
            Transform core = content != null ? content.Find("CorePage") : null;
            Transform about = content != null ? content.Find("AboutPage") : null;
            if (core == null || about == null)
            {
                return "Popup: CorePage / AboutPage not found - layout differs from DefenseTabBuilder's.";
            }

            var rendererSo = new SerializedObject(renderer);
            float aspect = rendererSo.FindProperty("_textureWidth").intValue / (float)Mathf.Max(1, rendererSo.FindProperty("_textureHeight").intValue);

            // Core page picture: keep the render's aspect (crop, never stretch) and let a drag turn the model.
            var corePicture = core.Find("PreviewFrame/PreviewMask/Preview3D")?.GetComponent<RawImage>();
            if (corePicture != null)
            {
                MakeDraggablePicture(corePicture, renderer, aspect);
            }

            // Status strip: full frame width, right under the level plate (504-576), above the stat cells.
            Destroy(core, "StatusStrip");
            Image strip = Img("StatusStrip", core, null, false);
            TopBox(strip.rectTransform, 588f, 54f);
            strip.rectTransform.sizeDelta = new Vector2(60f, 54f); // reaches the frame's inner edge on both sides
            strip.color = new Color(0.03f, 0.1f, 0.26f, 0.82f);
            for (int i = 0; i < 2; i++)
            {
                Image line = Img(i == 0 ? "LineTop" : "LineBottom", strip.rectTransform, null, false);
                line.rectTransform.anchorMin = new Vector2(0f, i == 0 ? 1f : 0f);
                line.rectTransform.anchorMax = new Vector2(1f, i == 0 ? 1f : 0f);
                line.rectTransform.pivot = new Vector2(0.5f, i == 0 ? 1f : 0f);
                line.rectTransform.sizeDelta = new Vector2(0f, 3f);
                line.color = new Color(0.5f, 0.92f, 1f, 0.55f);
            }

            TMP_Text stripText = Text("Text", strip.rectTransform, DefenseStrings.EventNotAvailable, 38f, _titleMaterial, Color.white);
            Stretch(stripText.rectTransform, 20f, 2f);
            strip.gameObject.SetActive(false);

            // Status panel: same box as the level-up panel (930, 310), shown instead of it for view-only towers.
            Transform upgradePanel = core.Find("UpgradePanel");
            Destroy(core, "StatusPanel");
            Image panel = Img("StatusPanel", core, DefenseUiSpritePainter.Load("popup_inner"), true);
            TopBox(panel.rectTransform, 930f, 310f);
            TMP_Text title = Text("Title", panel.rectTransform, DefenseStrings.EventStatus, 38f, _titleMaterial, new Color(0.82f, 0.93f, 1f));
            TopBox(title.rectTransform, 18f, 50f);
            Inset(title.rectTransform, 30f);
            TMP_Text requirement = Text("Requirement", panel.rectTransform, "Available during Halloween", 46f, _titleMaterial, Color.white);
            TopBox(requirement.rectTransform, 66f, 60f);
            Inset(requirement.rectTransform, 30f);
            TMP_Text detail = Text("Detail", panel.rectTransform, DefenseStrings.EventDetailInactive, 30f, null, new Color(0.9f, 0.95f, 1f, 0.9f));
            TopBox(detail.rectTransform, 126f, 70f); // ends at 196; the button starts at 310 - 18 - 88 = 204
            Inset(detail.rectTransform, 40f);
            detail.textWrappingMode = TextWrappingModes.Normal;
            detail.fontSizeMin = 20f;

            Image buttonImage = Img("GoButton", panel.rectTransform, DefenseUiSpritePainter.Load("tab_blue"), true);
            buttonImage.raycastTarget = true;
            var button = buttonImage.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            button.transition = Selectable.Transition.None;
            buttonImage.gameObject.AddComponent<UiPressScale>();
            RectTransform buttonRect = buttonImage.rectTransform;
            buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0f);
            buttonRect.pivot = new Vector2(0.5f, 0f);
            buttonRect.anchoredPosition = new Vector2(0f, 18f);
            buttonRect.sizeDelta = new Vector2(480f, 88f);
            var buttonGroup = buttonImage.gameObject.AddComponent<CanvasGroup>();
            TMP_Text buttonLabel = Text("Label", buttonRect, DefenseStrings.GoToRewards, 44f, _titleMaterial, Color.white);
            Stretch(buttonLabel.rectTransform, 24f, 8f);
            panel.gameObject.SetActive(false);

            // About page: the same 3D render above the text (or the card picture when there is no model).
            Destroy(about, "PreviewFrame");
            const float aboutTop = 126f;
            float frameWidth = 940f - 40f;
            float frameHeight = Mathf.Round((frameWidth - 18f) / aspect + 18f);
            Image aboutFrame = Img("PreviewFrame", about, DefenseUiSpritePainter.Load("card_blue"), true);
            TopBox(aboutFrame.rectTransform, aboutTop, frameHeight);
            aboutFrame.rectTransform.sizeDelta = new Vector2(-40f, frameHeight);
            Image aboutMask = Img("PreviewMask", aboutFrame.rectTransform, DefenseUiSpritePainter.Load("popup_inner"), true);
            Stretch(aboutMask.rectTransform, 9f, 9f);
            aboutMask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var aboutPictureRect = new GameObject("Preview3D", typeof(RectTransform)).GetComponent<RectTransform>();
            aboutPictureRect.gameObject.layer = about.gameObject.layer;
            aboutPictureRect.SetParent(aboutMask.rectTransform, false);
            Stretch(aboutPictureRect);
            var aboutPicture = aboutPictureRect.gameObject.AddComponent<RawImage>();
            MakeDraggablePicture(aboutPicture, renderer, aspect);
            Image aboutIcon = Img("Icon", aboutFrame.rectTransform, null, false);
            Stretch(aboutIcon.rectTransform, 40f, 30f);
            aboutIcon.preserveAspect = true;
            aboutIcon.enabled = false;
            if (about.Find("Box") is RectTransform box)
            {
                box.anchoredPosition = new Vector2(box.anchoredPosition.x, -(aboutTop + frameHeight + 22f));
            }

            var so = new SerializedObject(view);
            so.FindProperty("_statusStrip").objectReferenceValue = strip.gameObject;
            so.FindProperty("_statusStripImage").objectReferenceValue = strip;
            so.FindProperty("_statusStripText").objectReferenceValue = stripText;
            so.FindProperty("_upgradePanel").objectReferenceValue = upgradePanel != null ? upgradePanel.gameObject : null;
            so.FindProperty("_statusPanel").objectReferenceValue = panel.gameObject;
            so.FindProperty("_statusTitle").objectReferenceValue = title;
            so.FindProperty("_statusRequirement").objectReferenceValue = requirement;
            so.FindProperty("_statusDetail").objectReferenceValue = detail;
            so.FindProperty("_statusButton").objectReferenceValue = button;
            so.FindProperty("_statusButtonGroup").objectReferenceValue = buttonGroup;
            so.FindProperty("_statusButtonLabel").objectReferenceValue = buttonLabel;
            so.FindProperty("_cellRowNormal").vector2Value = new Vector2(606f, 300f);
            so.FindProperty("_cellRowWithStatus").vector2Value = new Vector2(652f, 262f);
            so.FindProperty("_aboutPreview3D").objectReferenceValue = aboutPicture;
            so.FindProperty("_aboutPreviewIcon").objectReferenceValue = aboutIcon;
            so.ApplyModifiedPropertiesWithoutUndo();
            return "Popup: status strip + status panel + About 3D picture + drag-to-rotate wired.";
        }

        private static void MakeDraggablePicture(RawImage picture, TowerPreviewRenderer renderer, float aspect)
        {
            picture.raycastTarget = true; // receives the drag
            var fitter = picture.GetComponent<AspectRatioFitter>();
            if (fitter == null)
            {
                fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
            }

            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = aspect;
            var drag = picture.GetComponent<TowerPreviewDragArea>();
            if (drag == null)
            {
                drag = picture.gameObject.AddComponent<TowerPreviewDragArea>();
            }

            var so = new SerializedObject(drag);
            so.FindProperty("_renderer").objectReferenceValue = renderer;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ helpers

        private static void Destroy(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            while (child != null)
            {
                Object.DestroyImmediate(child.gameObject);
                child = parent.Find(name);
            }
        }

        private static Image Img(string name, Transform parent, Sprite sprite, bool sliced)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Text(string name, Transform parent, string content, float size, Material material, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            if (_font != null)
            {
                text.font = _font;
            }

            if (material != null)
            {
                text.fontSharedMaterial = material;
            }

            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.enableAutoSizing = true;
            text.fontSizeMin = size * 0.5f;
            text.fontSizeMax = size;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.richText = true;
            return text;
        }

        private static void TopBox(RectTransform rect, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -top);
            rect.sizeDelta = new Vector2(0f, height);
        }

        private static void Inset(RectTransform rect, float horizontal)
        {
            rect.sizeDelta = new Vector2(-2f * horizontal, rect.sizeDelta.y);
        }

        private static void Stretch(RectTransform rect, float horizontal = 0f, float vertical = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(horizontal, vertical);
            rect.offsetMax = new Vector2(-horizontal, -vertical);
        }
    }
}
