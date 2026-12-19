using System.Collections.Generic;
using System.IO;
using System.Text;
using AlienDefense.UI.Social;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.Cosmetics
{
    /// <summary>QA for Premium Avatar Animation V2 (Editor, no Play mode, nothing saved to scenes): renders every avatar 01-20 through the
    /// real AvatarCharacterAnimator in deterministic poses and writes one strip per avatar plus pixel-difference maps (red = pixels that
    /// changed against the rest pose). The maps prove the motion is per part (eyes, antennae, head) and not a whole-image move.
    /// Avatars without a profile (01-10) must produce an all-black difference (fully static).</summary>
    public static class AvatarAnimationPoseSheet
    {
        public const string OutDir = "Docs/Profile/Review/AvatarAnimV2/poses";
        private const int Px = 384;

        [MenuItem("AlienDefense/Cosmetics/7b. Render Avatar Pose Sheets (QA, Editor only)")]
        public static void RenderAll()
        {
            var fx = AssetDatabase.LoadAssetAtPath<CosmeticFxLibrary>(CosmeticsUiBuilder.FxLibraryPath);
            if (fx == null || fx.Characters == null)
            {
                Debug.LogError("[AvatarAnim] run AlienDefense/Cosmetics/7 first (CosmeticFx.asset has no character library).");
                return;
            }

            Directory.CreateDirectory(OutDir);
            var report = new StringBuilder();
            report.AppendLine("# Avatar Animation V2 - pose sheets (Editor render, real AvatarCharacterAnimator)\n");
            report.AppendLine("Columns: REST | BLINK (eyes shut) | TILT A | TILT B | SIGNATURE (mid) | diff BLINK | diff TILT A | diff SIGNATURE.");
            report.AppendLine("Diff maps: red = pixel changed (threshold 6/255). BLINK and SIGNATURE are compared with the idle pose at the same time (isolates the move); TILT A with the untouched art. Changed % = share of portrait pixels that changed.\n");
            report.AppendLine("| Avatar | Profile | Grid verts | Blink changed % | Tilt changed % | Signature changed % | Blink bbox (u,v) |");
            report.AppendLine("|---|---|---|---|---|---|---|");
            for (int n = 1; n <= 20; n++)
            {
                string id = "a_" + n.ToString("000");
                Sprite sprite = LoadAvatar(n);
                if (sprite == null)
                {
                    report.AppendLine($"| {id} | sprite missing | - | - | - | - | - |");
                    continue;
                }

                AvatarAnimationProfile profile = fx.Characters.Find(id);
                report.AppendLine(RenderOne(id, sprite, profile, fx));
            }

            File.WriteAllText(Path.Combine(OutDir, "README.md"), report.ToString());
            AssetDatabase.Refresh();
            Debug.Log("[AvatarAnim] pose sheets written to " + OutDir);
        }

        private static Sprite LoadAvatar(int n)
        {
            string path = "Assets/_Game/Art/Avatar/" + n.ToString("00") + ".png";
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s != null) return s;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Sprite sp) return sp;
            return null;
        }

        private static string RenderOne(string id, Sprite sprite, AvatarAnimationProfile profile, CosmeticFxLibrary fx)
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            var rt = new RenderTexture(Px, Px, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var frames = new List<Color32[]>();
            int verts = 0;
            try
            {
                var camGo = new GameObject("PoseCam");
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.AddComponent<Camera>();
                cam.enabled = false;
                cam.scene = scene;
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.targetTexture = rt;

                var canvasGo = new GameObject("PoseCanvas", typeof(RectTransform), typeof(Canvas));
                SceneManager.MoveGameObjectToScene(canvasGo, scene);
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 5f;

                var imgGo = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
                imgGo.transform.SetParent(canvasGo.transform, false);
                var img = imgGo.GetComponent<Image>();
                img.sprite = sprite;
                img.preserveAspect = true;
                var irt = img.rectTransform;
                irt.anchorMin = Vector2.zero;
                irt.anchorMax = Vector2.one;
                irt.offsetMin = irt.offsetMax = Vector2.zero;

                // REST = the untouched artwork (no animator yet)
                Shot(cam, rt, null, frames, 0f, false, -1f);
                AvatarCharacterAnimator anim = null;
                if (profile != null)
                {
                    anim = imgGo.AddComponent<AvatarCharacterAnimator>();
                    anim.Play(profile, fx, AvatarCharacterAnimator.Quality.Full, true);
                    verts = anim.VertexCount;
                }

                // blink, tilt A (quarter period), tilt B (three quarters), signature mid
                float tq = profile != null ? profile.TiltPeriod * 0.25f : 0f;
                Shot(cam, rt, anim, frames, 0f, false, -1f); // idle at t=0: reference for the blink / signature diffs
                Shot(cam, rt, anim, frames, 0f, true, -1f);
                Shot(cam, rt, anim, frames, tq, false, -1f);
                Shot(cam, rt, anim, frames, tq * 3f, false, -1f);
                Shot(cam, rt, anim, frames, 0f, false, 0.4f);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }

            Object.DestroyImmediate(rt);
            var sheet = new Texture2D(Px * 8, Px, TextureFormat.RGBA32, false);
            // frames: 0 rest (art), 1 idle t0, 2 blink t0, 3 tilt A, 4 tilt B, 5 signature mid
            int[] cols = { 0, 2, 3, 4, 5 };
            for (int i = 0; i < cols.Length; i++) sheet.SetPixels32(i * Px, 0, Px, Px, frames[cols[i]]);
            float blink = Diff(frames[1], frames[2], out RectInt bb);
            float tilt = Diff(frames[0], frames[3], out _);
            float sig = Diff(frames[1], frames[5], out _);
            sheet.SetPixels32(5 * Px, 0, Px, Px, DiffMap(frames[1], frames[2]));
            sheet.SetPixels32(6 * Px, 0, Px, Px, DiffMap(frames[0], frames[3]));
            sheet.SetPixels32(7 * Px, 0, Px, Px, DiffMap(frames[1], frames[5]));
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, id + ".png"), sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            string box = blink > 0f ? $"({(float)bb.xMin / Px:0.00}-{(float)bb.xMax / Px:0.00}, {(float)bb.yMin / Px:0.00}-{(float)bb.yMax / Px:0.00})" : "-";
            return $"| {id} | {(profile != null ? "yes (intensity " + profile.Intensity + ")" : "none - static")} | {verts} | {blink:0.0} | {tilt:0.0} | {sig:0.0} | {box} |";
        }

        private static void Shot(Camera cam, RenderTexture rt, AvatarCharacterAnimator anim, List<Color32[]> frames, float time, bool blink, float sig)
        {
            if (anim != null) anim.QaPose(time, blink, sig);
            Canvas.ForceUpdateCanvases();
            if (anim != null)
            {
                anim.QaOverlays();
                Canvas.ForceUpdateCanvases();
            }

            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Px, Px, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, Px, Px), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            frames.Add(tex.GetPixels32());
            Object.DestroyImmediate(tex);
        }

        private static float Diff(Color32[] a, Color32[] b, out RectInt box)
        {
            int changed = 0, x0 = Px, y0 = Px, x1 = -1, y1 = -1;
            for (int i = 0; i < a.Length; i++)
            {
                if (!Changed(a[i], b[i])) continue;
                changed++;
                int x = i % Px, y = i / Px;
                if (x < x0) x0 = x;
                if (y < y0) y0 = y;
                if (x > x1) x1 = x;
                if (y > y1) y1 = y;
            }

            box = changed > 0 ? new RectInt(x0, y0, x1 - x0, y1 - y0) : new RectInt();
            return 100f * changed / a.Length;
        }

        private static bool Changed(Color32 a, Color32 b) =>
            Mathf.Abs(a.r - b.r) > 6 || Mathf.Abs(a.g - b.g) > 6 || Mathf.Abs(a.b - b.b) > 6;

        private static Color32[] DiffMap(Color32[] a, Color32[] b)
        {
            var o = new Color32[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                byte g = (byte)((a[i].r + a[i].g + a[i].b) / 12); // dim grey copy of the art for orientation
                o[i] = Changed(a[i], b[i]) ? new Color32(255, 40, 40, 255) : new Color32(g, g, g, 255);
            }

            return o;
        }
    }
}
