#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.IO;
using AlienDefense.Base.DayNight;
using AlienDefense.Core;
using AlienDefense.UI.MainMenu;
using UnityEngine;

namespace AlienDefense.DebugTools.Performance
{
    /// <summary>Development builds only: lets a device performance test be driven over adb on phones that refuse
    /// injected touches/keys (HyperOS without "USB debugging (Security settings)"). Push a text file to
    /// <c>&lt;persistentDataPath&gt;/remote.cmd</c>; every half second the file is read, deleted and each line run:
    ///
    ///   begin | end | phase &lt;name&gt; | tab &lt;Play|Shop|Upgrade|Base|Defense&gt; | night | day | clock
    ///   level &lt;levelId&gt; (loads the level directly - skips the lock and the energy cost) | menu
    ///
    /// Read-only towards save data; one File.Exists every 0.5 s while running. Compiled out of release builds.</summary>
    public sealed class DeviceTestRemote : MonoBehaviour
    {
        private const float PollInterval = 0.5f;
        private string _commandPath;
        private float _nextPoll;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            var go = new GameObject("[DeviceTestRemote]") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<DeviceTestRemote>();
        }

        private static DeviceTestRemote _instance;

        // "ft <seconds>": FrameTimingManager + a few profiler markers, averaged and logged as one line.
        private static readonly string[] Markers =
        {
            "PlayerLoop", "Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate",
            "PostLateUpdate.FinishFrameRendering", "Inl_RenderCameraStack", "Gfx.WaitForPresentOnGfxThread",
            "Gfx.WaitForRenderThread", "Gfx.PresentFrame", "Physics.Simulate", "FixedUpdate.PhysicsFixedUpdate",
            "Animators.Update", "MeshSkinning.Update", "Canvas.SendWillRenderCanvases", "UGUI.Rendering.RenderOverlays",
            "Shadows.RenderShadowmap", "RenderLoop.DrawSRPBatcher", "ParticleSystem.Update",
            "GC Allocated In Frame", "AlienDefense.Tower.Attack", "AlienDefense.Tower.TargetSearch", "AlienDefense.Projectile.Update",
        };

        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private Unity.Profiling.ProfilerRecorder[] _markerRecorders;
        private double[] _markerSums;
        private float _timingUntil = -1f;
        private float _buildUntil = -1f;
        private float _timingSeconds = 1f;
        private int _timingFrames;
        private double _main, _mainWait, _render, _gpu, _frame;

        private void Awake()
        {
            _instance = this;
            _commandPath = Path.Combine(Application.persistentDataPath, "remote.cmd");
        }

        private void StartTiming(float seconds)
        {
            _timingFrames = 0;
            _main = _mainWait = _render = _gpu = _frame = 0;
            _markerRecorders = new Unity.Profiling.ProfilerRecorder[Markers.Length];
            _markerSums = new double[Markers.Length];
            for (int i = 0; i < Markers.Length; i++)
            {
                _markerRecorders[i] = StartMarker(Markers[i]);
            }

            _timingUntil = Time.unscaledTime + seconds;
            _timingSeconds = seconds;
        }

        private static Unity.Profiling.ProfilerRecorder StartMarker(string name)
        {
            Unity.Profiling.ProfilerCategory[] categories =
            {
                Unity.Profiling.ProfilerCategory.Internal, Unity.Profiling.ProfilerCategory.Render,
                Unity.Profiling.ProfilerCategory.Scripts, Unity.Profiling.ProfilerCategory.Physics,
                Unity.Profiling.ProfilerCategory.Animation, Unity.Profiling.ProfilerCategory.Gui,
                Unity.Profiling.ProfilerCategory.Particles, Unity.Profiling.ProfilerCategory.Memory,
            };

            foreach (Unity.Profiling.ProfilerCategory category in categories)
            {
                var recorder = Unity.Profiling.ProfilerRecorder.StartNew(category, name);
                if (recorder.Valid)
                {
                    return recorder;
                }

                recorder.Dispose();
            }

            return default;
        }

        private void SampleTiming()
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timing) > 0)
            {
                _timingFrames++;
                _frame += _timing[0].cpuFrameTime;
                _main += _timing[0].cpuMainThreadFrameTime;
                _mainWait += _timing[0].cpuMainThreadPresentWaitTime;
                _render += _timing[0].cpuRenderThreadFrameTime;
                _gpu += _timing[0].gpuFrameTime;
                for (int i = 0; i < _markerRecorders.Length; i++)
                {
                    if (_markerRecorders[i].Valid)
                    {
                        _markerSums[i] += _markerRecorders[i].LastValue * 1e-6; // ns -> ms
                    }
                }
            }

            if (Time.unscaledTime < _timingUntil)
            {
                return;
            }

            _timingUntil = -1f;
            int n = Math.Max(1, _timingFrames);
            var line = new System.Text.StringBuilder();
            line.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,
                "[Remote] FT frames {0} ({6:F1} fps, target {7}, {8:F0} Hz) cpuFrame {1:F2} main {2:F2} mainPresentWait {3:F2} render {4:F2} gpu {5:F2} ms |",
                _timingFrames, _frame / n, _main / n, _mainWait / n, _render / n, _gpu / n,
                _timingFrames / Math.Max(0.001f, _timingSeconds), Application.targetFrameRate, Screen.currentResolution.refreshRateRatio.value);
            for (int i = 0; i < _markerRecorders.Length; i++)
            {
                if (_markerRecorders[i].Valid)
                {
                    line.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, " {0}={1:F2}", Markers[i], _markerSums[i] / n);
                }

                _markerRecorders[i].Dispose();
            }

            Debug.Log(line.ToString());
        }

        private void Update()
        {
            if (_timingUntil > 0f)
            {
                SampleTiming();
            }

            if (Time.unscaledTime < _nextPoll)
            {
                return;
            }

            _nextPoll = Time.unscaledTime + PollInterval;
            if (_buildUntil > 0f)
            {
                if (BuildEverywhere() > 0 || Time.unscaledTime > _buildUntil)
                {
                    _buildUntil = -1f;
                }
            }

            if (!File.Exists(_commandPath))
            {
                return;
            }

            string[] lines;
            try
            {
                lines = File.ReadAllLines(_commandPath);
                File.Delete(_commandPath);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Remote] Could not read commands: " + exception.Message);
                return;
            }

            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length > 0)
                {
                    Run(line);
                }
            }
        }

        private static void Run(string line)
        {
            int space = line.IndexOf(' ');
            string verb = (space < 0 ? line : line.Substring(0, space)).ToLowerInvariant();
            string arg = space < 0 ? string.Empty : line.Substring(space + 1).Trim();
            Debug.Log("[Remote] " + line);

            switch (verb)
            {
                case "begin":
                    RuntimePerformanceMonitor.Begin();
                    break;
                case "end":
                    RuntimePerformanceMonitor.End();
                    break;
                case "phase":
                    RuntimePerformanceMonitor.SetPhase(arg);
                    break;
                case "tab":
                    var shell = FindFirstObjectByType<MenuShellPresenter>();
                    if (shell != null && Enum.TryParse(arg, true, out MenuTab tab))
                    {
                        shell.SwitchTab(tab);
                    }
                    else
                    {
                        Debug.LogWarning("[Remote] tab: no menu shell or unknown tab " + arg);
                    }

                    break;
                case "tower":
                    // tower N - open the Defense review of entry N (0 = first card), as a tap on that card would.
                    var defense = FindFirstObjectByType<AlienDefense.UI.Defense.DefenseScreenPresenter>();
                    var open = defense != null ? typeof(AlienDefense.UI.Defense.DefenseScreenPresenter).GetMethod("OpenPopup",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) : null;
                    if (open != null && int.TryParse(arg, out int towerIndex)) open.Invoke(defense, new object[] { towerIndex });
                    else Debug.LogWarning("[Remote] tower: no Defense screen or bad index " + arg);
                    break;
                case "night":
                case "day":
                case "clock":
                    foreach (var dayNight in FindObjectsByType<BaseWorldDayNightController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        dayNight.DebugForcePeriod(verb == "clock" ? (bool?)null : verb == "night");
                    }

                    break;
                case "level":
                case "menu":
                    LoadScene(verb == "menu" ? null : arg);
                    break;

                // Experiments (nothing is saved; a restart restores everything).
                case "cams":
                    // cams off|on - every enabled screen camera (UI overlay canvases keep drawing).
                    foreach (Camera camera in Camera.allCameras)
                    {
                        if (camera.targetTexture == null)
                        {
                            camera.enabled = arg != "off";
                        }
                    }

                    break;
                case "scale":
                    if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp
                        && float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float scale))
                    {
                        urp.renderScale = scale;
                    }

                    break;
                case "hdr":
                    if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset hdrUrp)
                    {
                        hdrUrp.supportsHDR = arg != "off";
                    }

                    break;
                case "shot":
                    ScreenCapture.CaptureScreenshot(arg); // Editor QA; on a phone use adb screencap
                    break;
                case "social":
                    var appRoot = FindFirstObjectByType<ApplicationCompositionRoot>();
                    if (appRoot != null && appRoot.Services != null) SocialQaCommands.Run(appRoot.Services.Social, arg);
                    break;
                case "god":
                    AlienDefense.Base.BaseHealthService.DebugInvulnerable = arg != "off";
                    break;
                case "build":
                    // Retried every poll for 30 s: right after a load the level is not in a buildable state yet.
                    if (_instance != null)
                    {
                        _instance._buildUntil = Time.unscaledTime + 30f;
                    }

                    break;
                case "hide":
                case "show":
                    // hide|show <name> - every GameObject with that exact name in the loaded scenes.
                    int toggled = 0;
                    foreach (Transform candidate in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        if (candidate.name == arg && candidate.gameObject.scene.IsValid() && candidate.hideFlags == HideFlags.None)
                        {
                            candidate.gameObject.SetActive(verb == "show");
                            toggled++;
                        }
                    }

                    Debug.Log("[Remote] " + verb + " " + arg + ": " + toggled);
                    break;
                case "roots":
                    for (int s = 0; s < UnityEngine.SceneManagement.SceneManager.sceneCount; s++)
                    {
                        foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetSceneAt(s).GetRootGameObjects())
                        {
                            Debug.Log("[Remote] root " + root.name + " active=" + root.activeSelf + " children=" + root.transform.childCount);
                        }
                    }

                    break;
                case "ft":
                    if (_instance != null && float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float seconds))
                    {
                        _instance.StartTiming(seconds);
                    }

                    break;
                case "shadow":
                    // shadow <distance> - 0 turns main-light shadows off.
                    if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset shadowUrp
                        && float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float distance))
                    {
                        shadowUrp.shadowDistance = distance;
                    }

                    break;
                case "fps":
                    // fps <n> - 60 pins the cap at 60 (the governor may still raise it), 0 removes the cap.
                    if (int.TryParse(arg, out int fps))
                    {
                        if (fps <= 0)
                        {
                            AlienDefense.Settings.DisplayFrameRate.RemoveLimit();
                        }
                        else
                        {
                            AlienDefense.Settings.DisplayFrameRate.LimitTo(fps);
                        }
                    }

                    break;
                case "gov":
                    // gov on|off - the adaptive 60/120 governor.
                    foreach (var governor in FindObjectsByType<AlienDefense.Settings.AdaptiveFrameRateGovernor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        governor.enabled = arg != "off";
                    }

                    break;
                case "target":
                    if (int.TryParse(arg, out int target))
                    {
                        Application.targetFrameRate = target;
                    }

                    break;
                case "hz":
                    // hz <n> - ask the display for that refresh rate (frame target unchanged).
                    if (uint.TryParse(arg, out uint hz))
                    {
                        Screen.SetResolution(Screen.width, Screen.height, FullScreenMode.FullScreenWindow,
                            new RefreshRate { numerator = hz, denominator = 1 });
                    }

                    break;
                case "res":
                    // res <width> - whole-surface resolution (UI included), keeps the aspect ratio.
                    if (int.TryParse(arg, out int width) && width > 0)
                    {
                        Screen.SetResolution(width, Mathf.RoundToInt(width * (float)Display.main.systemHeight / Display.main.systemWidth), true);
                    }

                    break;
                case "buttons":
                    // buttons - every interactable, active Button (HyperOS blocks `adb shell input`; use click instead).
                    foreach (UnityEngine.UI.Button b in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    {
                        if (b.IsInteractable()) Debug.Log("[Remote]  button " + PathOf(b.transform));
                    }

                    break;
                case "click":
                    // click <name or path suffix> - invokes the first matching active Button, as a tap would.
                    UnityEngine.UI.Button clicked = null;
                    foreach (UnityEngine.UI.Button b in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    {
                        if (b.IsInteractable() && (b.name == arg || PathOf(b.transform).EndsWith("/" + arg, StringComparison.Ordinal)))
                        {
                            clicked = b;
                            break;
                        }
                    }

                    if (clicked != null) clicked.onClick.Invoke();
                    else Debug.LogWarning("[Remote] click: no active button " + arg);
                    break;
                case "type":
                    // type <text> - puts text (Unicode ok) into the first active input field and closes the keyboard, so
                    // forms can be tested without key injection (HyperOS blocks `adb shell input`).
                    TMPro.TMP_InputField field = null;
                    foreach (TMPro.TMP_InputField f in FindObjectsByType<TMPro.TMP_InputField>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    {
                        if (f.IsInteractable())
                        {
                            field = f;
                            break;
                        }
                    }

                    if (field == null)
                    {
                        Debug.LogWarning("[Remote] type: no active input field");
                        break;
                    }

                    field.DeactivateInputField();
                    field.text = arg; // raises onValueChanged (live counter)
                    if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                    Debug.Log("[Remote] typed " + arg.Length + " chars into " + PathOf(field.transform));
                    break;
                case "ui":
                    // ui off|on - every root Screen Space Overlay canvas.
                    foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    {
                        if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                        {
                            canvas.enabled = arg != "off";
                        }
                    }

                    break;
                case "clicktext":
                case "texts":
                    // clicktext <text> - invokes the first active Button whose own labels (or its parent card's labels) contain the text,
                    // case-insensitive (pooled rows share one name). texts - logs each interactable button with its label text.
                    UnityEngine.UI.Button byText = null;
                    foreach (UnityEngine.UI.Button b in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
                    {
                        if (!b.IsInteractable()) continue;
                        string own = TextsOf(b.transform);
                        string card = b.transform.parent != null ? TextsOf(b.transform.parent) : string.Empty;
                        if (verb == "texts")
                        {
                            Debug.Log("[Remote]  text " + b.name + " | " + own + " | " + card);
                            continue;
                        }

                        if (own.IndexOf(arg, StringComparison.OrdinalIgnoreCase) >= 0 || (b.name == "Primary" || b.name == "Secondary") && card.IndexOf(arg, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            byText = b;
                            break;
                        }
                    }

                    if (verb == "clicktext")
                    {
                        if (byText != null)
                        {
                            Debug.Log("[Remote] clicktext -> " + PathOf(byText.transform));
                            byText.onClick.Invoke();
                        }
                        else Debug.LogWarning("[Remote] clicktext: no button with " + arg);
                    }

                    break;
                case "info":
                    Debug.Log($"[Remote] screen {Screen.width}x{Screen.height} sys {Display.main.systemWidth}x{Display.main.systemHeight} " +
                        $"target {Application.targetFrameRate} vsync {QualitySettings.vSyncCount} quality {QualitySettings.GetQualityLevel()} " +
                        $"rp {UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.name} cams {Camera.allCamerasCount}");
                    foreach (Camera camera in Camera.allCameras)
                    {
                        Debug.Log($"[Remote]  cam {camera.name} depth {camera.depth} rt {(camera.targetTexture != null ? camera.targetTexture.name : "screen")} hdr {camera.allowHDR}");
                    }

                    break;
                default:
                    Debug.LogWarning("[Remote] unknown command " + line);
                    break;
            }
        }

        private static string TextsOf(Transform root)
        {
            var sb = new System.Text.StringBuilder();
            foreach (TMPro.TMP_Text t in root.GetComponentsInChildren<TMPro.TMP_Text>(false))
            {
                if (!string.IsNullOrEmpty(t.text)) sb.Append(t.text).Append(' ');
            }

            return sb.ToString();
        }

        private static string PathOf(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        /// <summary>Stress setup: a tower on every free build node, tower types taken in turn, paid for by adding
        /// exactly the build cost first (so the level's own economy is not otherwise changed).</summary>
        private static int BuildEverywhere()
        {
            var level = FindFirstObjectByType<LevelCompositionRoot>();
            var towers = level != null ? level.DebugBuildableTowers : null;
            if (level == null || towers == null || towers.Count == 0 || level.BuildService == null)
            {
                return 0;
            }

            int built = 0, index = 0;
            foreach (var node in FindObjectsByType<AlienDefense.Building.BuildNode>(FindObjectsSortMode.InstanceID))
            {
                if (node.State != AlienDefense.Building.BuildNodeState.Available)
                {
                    continue;
                }

                var definition = towers[index++ % towers.Count];
                if (definition == null)
                {
                    continue;
                }

                level.Economy?.Add(definition.BuildCost);
                level.BuildSelection?.SelectTower(definition);
                if (level.BuildService.TryBuild(node).IsSuccess)
                {
                    built++;
                }
            }

            level.BuildSelection?.ClearSelection();
            if (built > 0)
            {
                Debug.Log("[Remote] build: " + built + " towers");
            }

            return built;
        }

        private static void LoadScene(string levelId)
        {
            var root = FindFirstObjectByType<ApplicationCompositionRoot>();
            ApplicationServices services = root != null ? root.Services : null;
            if (services?.SceneTransition == null)
            {
                Debug.LogWarning("[Remote] no application services");
                return;
            }

            if (levelId == null)
            {
                services.LevelLaunchContext.Clear();
                services.SceneTransition.TryLoadSceneViaBootstrap(SceneNames.MainMenu);
                return;
            }

            int index = services.LevelCatalog != null ? services.LevelCatalog.IndexOf(levelId) : -1;
            LevelCatalogEntry entry = index >= 0 ? services.LevelCatalog.GetEntry(index) : null;
            if (entry == null)
            {
                Debug.LogWarning("[Remote] unknown level " + levelId);
                return;
            }

            services.LevelLaunchContext.SetSelectedLevel(entry.LevelId);
            services.SceneTransition.TryLoadSceneViaBootstrap(entry.SceneName);
        }
    }
}
#endif
