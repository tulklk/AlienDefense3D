using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AlienDefense.Core;
using AlienDefense.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AlienDefense.EditorTools.VictoryAlien
{
    /// <summary>Play-mode QA of the victory alien on Level 01 started without Bootstrap (no player profile: nothing is saved or sent).
    /// The victory is REPORTED, not fought for. The clock is stopped (timeScale 0) for the whole check. Writes live Game-view shots at
    /// several screen sizes, a contact sheet of every clip read from the real RenderTexture, frame times and a report.</summary>
    [InitializeOnLoad]
    internal static class VictoryAlienQa
    {
        public const string OutDir = "Docs/UI/Review/VictoryAlien";
        private const string Flag = "AD.VictoryAlienQa";
        private const int Cell = 300;

        private static readonly (int w, int h, string name)[] Sizes =
            { (1080, 2400, "1080x2400"), (1080, 1920, "1080x1920_16x9"), (720, 1600, "720x1600"), (1440, 3200, "1440x3200"), (1600, 2560, "1600x2560_tablet") };

        private static readonly (string state, float length, float[] times)[] Sheet =
        {
            ("Victory_Enter", 0.5f, new[] { 0f, 0.1f, 0.15f, 0.23f, 0.3f, 0.35f, 0.4f, 0.48f }),
            ("Victory_Celebration", 1.8f, new[] { 0.05f, 0.14f, 0.26f, 0.4f, 0.6f, 0.86f, 1.08f, 1.34f }),
            ("Victory_HappyIdle", 4f, new[] { 0f, 0.5f, 1f, 1.5f, 2f, 2.5f, 3f, 3.5f }),
            ("Victory_SpecialCheer", 1.4f, new[] { 0.05f, 0.18f, 0.32f, 0.46f, 0.64f, 0.84f, 1.1f, 1.35f }),
        };

        private static readonly List<string> Errors = new List<string>();
        private static readonly StringBuilder Log = new StringBuilder();
        private static IEnumerator<double> _run;
        private static double _resume;

        static VictoryAlienQa() => EditorApplication.playModeStateChanged += OnPlayMode;

        [MenuItem("AlienDefense/Setup/HUD/Battle UI/Victory Alien 3. QA Capture (Play mode, Level 01, nothing saved)")]
        private static void Start()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool(Flag, true);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Game/Scenes/Levels/Level_01.unity");
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayMode(PlayModeStateChange s)
        {
            if (!SessionState.GetBool(Flag, false)) return;
            if (s == PlayModeStateChange.EnteredPlayMode)
            {
                Errors.Clear();
                Log.Clear();
                Application.logMessageReceived += OnLog;
                _run = Run();
                _resume = 0;
                EditorApplication.update += Tick;
            }
            else if (s == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(Flag, false);
                EditorSceneManager.playModeStartScene = null;
            }
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Errors.Add(message);
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup < _resume) return;
            bool more = false;
            try
            {
                more = _run.MoveNext();
            }
            catch (Exception e)
            {
                Log.AppendLine("QA EXCEPTION " + e);
            }

            if (more)
            {
                _resume = EditorApplication.timeSinceStartup + _run.Current;
                return;
            }

            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            Log.AppendLine("Console errors during the run: " + Errors.Count);
            foreach (string e in Errors.Distinct().Take(10)) Log.AppendLine("  " + e);
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(OutDir + "/qa_log.txt", Log.ToString());
            Debug.Log("[VictoryAlienQa] done\n" + Log);
            EditorApplication.isPlaying = false;
        }

        private static void Size(int w, int h) => PlayModeWindow.SetCustomRenderingResolution((uint)w, (uint)h, "VictoryAlienQA");

        private static IEnumerator<double> Run()
        {
            Directory.CreateDirectory(OutDir);
            Size(1080, 2400);
            LevelCompositionRoot root = null;
            double timeout = EditorApplication.timeSinceStartup + 60;
            while (root == null || root.GameFlow == null || root.GameFlow.CurrentState == GameState.Initializing || Time.timeSinceLevelLoad < 6f)
            {
                if (EditorApplication.timeSinceStartup > timeout) throw new TimeoutException("level did not start");
                root = UnityEngine.Object.FindFirstObjectByType<LevelCompositionRoot>();
                yield return 0.1;
            }

            // ---- live: the real victory, clock stopped
            int cheers = 0;
            VictoryAlienDisplay.FirstCheerPeak += () => cheers++;
            root.GameFlow.ReportVictory();
            Time.timeScale = 0f;
            var display = UnityEngine.Object.FindFirstObjectByType<VictoryAlienDisplay>();
            var view = display.GetComponentInParent<VictoryPanelView>();
            Log.AppendLine("display playing: " + display.IsPlaying + ", timeScale " + Time.timeScale);
            double t0 = EditorApplication.timeSinceStartup;
            foreach (float at in new[] { 0.45f, 0.6f, 0.75f, 0.95f, 1.2f, 1.45f, 1.7f, 2.2f, 2.9f, 4f })
            {
                while (EditorApplication.timeSinceStartup - t0 < at) yield return 0;
                ScreenCapture.CaptureScreenshot(OutDir + "/live_" + at.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "s.png");
                yield return 0.02;
            }

            VictoryAlienRig rig = display.Rig;
            var picture = display.GetComponent<UnityEngine.UI.RawImage>();
            Log.AppendLine("first-peak cue raised " + cheers + "x");

            // ---- 20 s of the open panel, re-filled with sample rewards (layout only, SIMULATION) on the way: he never vanishes, never
            // re-enters, never stands still for long
            bool refilled = false;
            int hidden = 0, entered = 0, special = 0, celebrate = 0, last = 0;
            double began = EditorApplication.timeSinceStartup, calm = 0, longestCalm = 0, previous = began;
            while (EditorApplication.timeSinceStartup - began < 20)
            {
                double now = EditorApplication.timeSinceStartup;
                if (!refilled && now - began > 5)
                {
                    refilled = true;
                    view.SendMessage("DebugShowVictory");
                }

                if (!picture.enabled || picture.texture == null || !rig.gameObject.activeInHierarchy) hidden++;
                AnimatorStateInfo state = rig.Animator.GetCurrentAnimatorStateInfo(0);
                if (state.shortNameHash != last)
                {
                    last = state.shortNameHash;
                    if (state.IsName("Victory_Enter")) entered++;
                    if (state.IsName("Victory_SpecialCheer")) special++;
                    if (state.IsName("Victory_Celebration")) celebrate++;
                }

                calm = state.IsName("Victory_HappyIdle") ? calm + now - previous : 0;
                longestCalm = Math.Max(longestCalm, calm);
                previous = now;
                yield return 0;
            }

            Log.AppendLine("20 s with the panel open: hidden frames " + hidden + ", re-entries " + entered + ", special cheers " + special + ", celebrations " + celebrate + ", longest pause " +
                longestCalm.ToString("F1") + " s, first-peak cue total " + cheers + "x, stages " + UnityEngine.Object.FindObjectsByType<VictoryAlienRig>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);

            // ---- frame time with and without the alien (Editor numbers, only the difference means anything)
            int vsync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            foreach (bool on in new[] { true, false, true, false, true, false })
            {
                display.gameObject.SetActive(on);
                if (on) display.Play();
                yield return 1.5;
                int frame = Time.frameCount;
                double start = EditorApplication.timeSinceStartup;
                yield return 3;
                Log.AppendLine("frame time alien " + (on ? "ON " : "OFF") + ": " + ((EditorApplication.timeSinceStartup - start) * 1000.0 / Mathf.Max(1, Time.frameCount - frame)).ToString("F2") + " ms, RT " +
                    (display.Texture != null ? display.Texture.width + "x" + display.Texture.height : "released"));
            }

            QualitySettings.vSyncCount = vsync;
            Application.targetFrameRate = target;
            display.gameObject.SetActive(true);
            display.Play();
            yield return 1;

            // ---- screen sizes
            foreach ((int w, int h, string name) in Sizes)
            {
                Size(w, h);
                yield return 0.8;
                display.Rig.Animator.Play("Victory_Celebration", 0, 0.4f / 1.8f);
                yield return 0.05;
                ScreenCapture.CaptureScreenshot(OutDir + "/size_" + name + ".png");
                yield return 0.3;
                RectTransform rt = (RectTransform)display.transform;
                Log.AppendLine("size " + name + ": screen " + Screen.width + "x" + Screen.height + ", alien rect " + rt.rect.size + " at " + rt.anchoredPosition + ", RT " + display.Texture.width + "x" + display.Texture.height);
            }

            Size(1080, 2400);
            yield return 0.6;

            // ---- contact sheet: every clip from the real render texture
            var sheet = new Texture2D(Cell * 8, Cell * Sheet.Length, TextureFormat.RGB24, false);
            rig = display.Rig;
            rig.Animator.speed = 0f;
            for (int row = 0; row < Sheet.Length; row++)
            {
                for (int col = 0; col < 8; col++)
                {
                    rig.Animator.Play(Sheet[row].state, 0, Sheet[row].times[col] / Sheet[row].length);
                    int frame = Time.frameCount;
                    while (Time.frameCount < frame + 3) yield return 0;
                    Blit(display.Texture, sheet, col * Cell, (Sheet.Length - 1 - row) * Cell);
                }
            }

            sheet.Apply();
            File.WriteAllBytes(OutDir + "/contact_sheet.png", sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
            rig.Animator.speed = 1f;

            // ---- leaving: everything is released
            var next = view.transform.Find("NextButton").GetComponent<UnityEngine.UI.Button>();
            int errorsBefore = Errors.Count, clicked = 0;
            view.NextClicked += () => clicked++;
            Log.AppendLine("Next interactable: " + next.interactable);
            next.onClick.Invoke(); // Play mode ends on this same frame: the menu scene is never loaded
            Log.AppendLine("after Next: raised " + clicked + "x, new errors " + (Errors.Count - errorsBefore) + ", playing=" + display.IsPlaying + ", texture released=" + (display.Texture == null) + ", stage active=" + rig.gameObject.activeInHierarchy);
        }

        /// <summary>The premultiplied picture over the panel's dark blue, with the header line marked.</summary>
        private static void Blit(RenderTexture rt, Texture2D sheet, int x0, int y0)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            var shot = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            shot.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            shot.Apply();
            RenderTexture.active = previous;
            var back = new Color(0.05f, 0.11f, 0.3f);
            float header = (VictoryAlienDisplay.HeaderLine - VictoryAlienDisplay.ViewBottom) / (VictoryAlienDisplay.ViewTop - VictoryAlienDisplay.ViewBottom);
            for (int y = 0; y < Cell; y++)
            {
                for (int x = 0; x < Cell; x++)
                {
                    Color c = shot.GetPixelBilinear((x + 0.5f) / Cell, (y + 0.5f) / Cell);
                    Color o = new Color(c.r, c.g, c.b) + back * (1f - c.a);
                    if (Mathf.Abs(y - header * Cell) < 1f) o = Color.yellow;
                    if (x == 0 || y == 0) o = Color.black;
                    sheet.SetPixel(x0 + x, y0 + y, o);
                }
            }

            UnityEngine.Object.DestroyImmediate(shot);
        }
    }
}
