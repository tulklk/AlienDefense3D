using AlienDefense.UI.Leaderboard;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static AlienDefense.EditorTools.Galactic.GalacticBuild;
using static AlienDefense.EditorTools.MenuUi.MenuUiFactory;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>GALACTIC RANKINGS header polish (user request 2026-11-27): the trophy sits tidily at the left end of the title plate,
    /// the REFRESH button is removed (the panel still loads on open / tab change), the status pill + "?" button form one row aligned with
    /// the tab row (both span the same 900 px), the three header rows are evenly spaced, and descriptive lines are a little larger
    /// (auto-size keeps the old size as the minimum, so nothing can overflow). In place and idempotent; also called by menu 3e.</summary>
    public static class GalacticRankingsPolish
    {
        private const string ScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";

        // geometry (window 1000 wide, anchored to its top centre)
        public const float RowHalfWidth = 450f;                       // tab row is 900 wide
        public static readonly Vector2 HeaderPos = new Vector2(30f, -18f);
        public static readonly Vector2 TrophyPos = new Vector2(-380f, -24f);
        public const float TrophySize = 116f, RingSize = 150f, GlowSize = 180f;
        public const float StatusRowY = -150f, StatusHeight = 60f, HelpSize = 74f, RowGap = 20f;

        /// <summary>Descriptive lines (page-relative path -> new maximum font size).</summary>
        private static readonly (string path, float size)[] Descriptions =
        {
            ("SeasonPage/SeasonHero/Message", 28f), ("SeasonPage/SeasonHero/StatusPill/Status", 26f), ("SeasonPage/TierDetail/Requirement", 29f),
            ("SeasonPage/TierDetail/State", 26f), ("SeasonPage/Note", 26f), ("GlobalPage/NetworkCard/Message", 30f), ("GlobalPage/Online/SyncLine", 26f),
        };

        [MenuItem("AlienDefense/Galactic/3f. Polish Galactic Rankings Header (after 3d / 3e)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[GalacticRankingsPolish] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var view = Object.FindFirstObjectByType<LeaderboardPanelView>(FindObjectsInactive.Include);
            Debug.Log("[GalacticRankingsPolish] " + Apply(view));
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        public static string Apply(LeaderboardPanelView view)
        {
            if (view == null) return "no LeaderboardPanelView";
            var w = view.transform.Find("SafeFrame/Window") as RectTransform;
            if (w == null) return "no Window";
            string log = "";

            // 1. title plate + trophy at its left end (vertically centred on the plate, overlapping its left cap a little)
            if (w.Find("Header") is RectTransform header) Place(header, new Vector2(0.5f, 1f), HeaderPos, header.sizeDelta);
            Move(w, "HeaderIconGlow", TrophyPos, GlowSize);
            Move(w, "TrophyRing", TrophyPos, RingSize);
            Move(w, "HeaderIcon", TrophyPos, TrophySize);

            // 2. no REFRESH button
            Transform refresh = w.Find("RefreshButton");
            if (refresh != null)
            {
                Object.DestroyImmediate(refresh.gameObject);
                log += "refresh removed; ";
            }

            W(view, ("_refreshButton", (Object)null), ("_refreshLabel", (Object)null));

            // 3. status pill + help button: one row spanning the tab row's width
            float helpCentre = RowHalfWidth - HelpSize * 0.5f;
            float pillRight = RowHalfWidth - HelpSize - RowGap, pillWidth = pillRight + RowHalfWidth;
            if (w.Find("Connection") is RectTransform pill)
            {
                Place(pill, new Vector2(0.5f, 1f), new Vector2(pillRight - pillWidth * 0.5f, StatusRowY), new Vector2(pillWidth, StatusHeight));
                if (pill.Find("Dot") is RectTransform dot) Center(dot, new Vector2(-pillWidth * 0.5f + 34f, 0f), new Vector2(22f, 22f));
                if (pill.Find("Text") is RectTransform text)
                {
                    Center(text, new Vector2(14f, 0f), new Vector2(pillWidth - 120f, 46f));
                    if (text.TryGetComponent(out TextMeshProUGUI t)) Bigger(t, 30f);
                }
            }

            if (w.Find("HelpButton") is RectTransform help) Place(help, new Vector2(0.5f, 1f), new Vector2(helpCentre, StatusRowY), new Vector2(HelpSize, HelpSize));

            // 4. descriptions a little larger
            int n = 0;
            foreach ((string path, float size) in Descriptions)
            {
                if (w.Find(path) is RectTransform rt && rt.TryGetComponent(out TextMeshProUGUI t))
                {
                    Bigger(t, size);
                    n++;
                }
            }

            EditorUtility.SetDirty(view);
            return log + "trophy + status row aligned, " + n + " description lines enlarged; " + GalacticRankingsPremium.Apply(view); // premium V2.0 kit pass (2026-12-02)
        }

        private static void Move(RectTransform w, string name, Vector2 pos, float size)
        {
            if (w.Find(name) is RectTransform rt) Place(rt, new Vector2(0.5f, 1f), pos, new Vector2(size, size));
        }

        /// <summary>New maximum size; the previous size stays the auto-size floor so long text still fits its box.</summary>
        private static void Bigger(TextMeshProUGUI t, float size)
        {
            float old = t.enableAutoSizing ? Mathf.Min(t.fontSizeMin, t.fontSizeMax) : t.fontSize;
            t.enableAutoSizing = true;
            t.fontSizeMin = Mathf.Min(old, size);
            t.fontSizeMax = size;
            t.fontSize = size;
            EditorUtility.SetDirty(t);
        }
    }
}
