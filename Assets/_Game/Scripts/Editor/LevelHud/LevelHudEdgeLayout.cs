using System.Linq;
using System.Text;
using AlienDefense.EditorTools.BaseHeadquarters;
using AlienDefense.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools.LevelHud
{
    /// <summary>Level HUD side columns (user request 2026-11-28): the left column (energy ring + count, pause, speed) is
    /// anchored to the LEFT edge and the right column (base health ring + count, minimap, missile button) to the RIGHT
    /// edge, both at the same margin, so the two sides are parallel on every screen width. Before, pause / speed were
    /// anchored to the right edge with -900 px offsets, which drifted on phones whose canvas is narrower than 1080.
    /// Only positions / anchors change; vertical positions are kept. Idempotent.</summary>
    public static class LevelHudEdgeLayout
    {
        public const float Margin = 24f;

        [MenuItem("AlienDefense/UI Kit/Level HUD - Align Side Columns To Screen Edges (all levels)")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[LevelHudEdgeLayout] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(ApplyAll());
        }

        public static string ApplyAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var report = new StringBuilder("[LevelHudEdgeLayout]\n");
            foreach (string path in BaseHeadquartersLevelIntegrator.LevelScenePaths())
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                report.AppendLine("  " + scene.name + ": " + Apply(scene));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                if (opened && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            }

            return report.ToString();
        }

        public static string Apply(Scene scene)
        {
            GameHUDView hud = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameHUDView>(true)).FirstOrDefault();
            if (hud == null) return "no GameHUDView";
            Transform canvas = hud.GetComponentInParent<Canvas>(true).rootCanvas.transform;
            Transform safe = canvas.Find("SafeArea") ?? canvas;
            Transform game = hud.transform;
            int moved = 0;

            // ---- left column (anchored to the left edge)
            float leftRing = 0f;
            if (game.Find("EnergyRing") is RectTransform energy)
            {
                leftRing = energy.sizeDelta.x;
                Set(energy, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(Margin + leftRing * 0.5f, energy.anchoredPosition.y));
                moved++;
                if (game.Find("EnergyText") is RectTransform energyText)
                {
                    Set(energyText, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(Margin + leftRing * 0.5f, energyText.anchoredPosition.y));
                    moved++;
                }
            }

            moved += Left(game.Find("PauseButton") as RectTransform);
            moved += Left(game.Find("SpeedButton") as RectTransform);

            // ---- right column (anchored to the right edge)
            if (game.Find("BaseHealthRingBacking") is RectTransform baseRing)
            {
                float w = baseRing.sizeDelta.x;
                Set(baseRing, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-(Margin + w * 0.5f), baseRing.anchoredPosition.y));
                moved++;
                if (game.Find("BaseHealthText") is RectTransform baseText)
                {
                    Set(baseText, new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(-(Margin + w * 0.5f), baseText.anchoredPosition.y));
                    moved++;
                }
            }

            moved += Right(safe.Find("MinimapRoot") as RectTransform);
            moved += Right(safe.Find("MissileCooldown") as RectTransform);
            return moved + " elements on the " + Margin + " px edge columns";
        }

        /// <summary>Top-left anchor, left edge at the margin, same height on screen.</summary>
        private static int Left(RectTransform rt)
        {
            if (rt == null) return 0;
            float y = TopOffset(rt);
            Set(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Margin, y));
            return 1;
        }

        /// <summary>Top-right anchor, right edge at the margin, same height on screen.</summary>
        private static int Right(RectTransform rt)
        {
            if (rt == null) return 0;
            float y = TopOffset(rt);
            Set(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Margin, y));
            return 1;
        }

        /// <summary>Distance of the rect's top edge below its parent's top (kept when the anchor / pivot change).</summary>
        private static float TopOffset(RectTransform rt)
        {
            var parent = (RectTransform)rt.parent;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            float top = parent.InverseTransformPoint(corners[1]).y;
            return top - parent.rect.yMax;
        }

        private static void Set(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            EditorUtility.SetDirty(rt);
        }
    }
}
