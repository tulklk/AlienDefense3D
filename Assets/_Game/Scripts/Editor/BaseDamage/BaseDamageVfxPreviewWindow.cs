using System.IO;
using System.Linq;
using AlienDefense.Base.Damage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools.BaseDamage
{
    /// <summary>Editor-only preview of the base damage look at a chosen health percentage. Never touches BaseHealthService,
    /// saves, progression or the backend: it only drives the controller's visual state (EditorPreview). In Play mode the
    /// real transitions run; in Edit mode the particles are simulated so the Scene view shows the state.</summary>
    public sealed class BaseDamageVfxPreviewWindow : EditorWindow
    {
        private static readonly float[] Percent = { 100f, 50f, 30f, 29f, 20f, 15f, 10f, 5f, 1f, 0f };
        private BaseDamageVfxController _target;
        private float _simulate = 2.5f;
        private bool _anchors = true;

        [MenuItem("AlienDefense/VFX/Base Damage VFX Preview")]
        private static void Open() => GetWindow<BaseDamageVfxPreviewWindow>("Base Damage VFX");

        private void OnEnable() => SceneView.duringSceneGui += DrawAnchors;
        private void OnDisable() => SceneView.duringSceneGui -= DrawAnchors;

        private void OnGUI()
        {
            if (_target == null) _target = FindController();
            _target = (BaseDamageVfxController)EditorGUILayout.ObjectField("Controller", _target, typeof(BaseDamageVfxController), true);
            if (_target == null)
            {
                EditorGUILayout.HelpBox("Open a level scene (Level_01..05) built by AlienDefense/VFX/Build Base Damage VFX.", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField("State", _target.State + "  (active sites " + _target.ActiveSites + ")");
            _simulate = EditorGUILayout.Slider("Edit-mode simulate (s)", _simulate, 0.2f, 6f);
            _anchors = EditorGUILayout.Toggle("Show anchors", _anchors);
            EditorGUILayout.Space();
            for (int row = 0; row < 2; row++)
            {
                EditorGUILayout.BeginHorizontal();
                for (int i = row * 5; i < row * 5 + 5; i++)
                {
                    if (GUILayout.Button(Percent[i] + "%")) Preview(Percent[i] / 100f);
                }

                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("Restore normal visuals")) Preview(1f);
            if (GUILayout.Button("Validate configuration")) Debug.Log(Validate(_target));
            EditorGUILayout.HelpBox("Preview only - no health, save, progression or backend change. The real game reads BaseHealthService.", MessageType.None);
        }

        private void Preview(float normalized)
        {
            if (_target == null) return;
            _target.EditorPreview(normalized, !Application.isPlaying);
            if (!Application.isPlaying)
            {
                _target.EditorSimulate(normalized <= 0f ? Mathf.Min(_simulate, 0.35f) : _simulate);
                SceneView.RepaintAll();
            }
        }

        private void DrawAnchors(SceneView view)
        {
            if (!_anchors || _target == null) return;
            Handles.color = new Color(1f, 0.5f, 0.1f, 0.9f);
            foreach (BaseDamageVfxController.FireSite site in _target.EditorSites)
            {
                if (site?.Anchor == null) continue;
                Handles.SphereHandleCap(0, site.Anchor.position, Quaternion.identity, 0.35f, EventType.Repaint);
                Handles.Label(site.Anchor.position + Vector3.up * 0.4f, site.Anchor.name);
            }

            Handles.color = new Color(0.3f, 0.85f, 1f, 0.9f);
            foreach (ParticleSystem s in _target.EditorSparkSites)
            {
                if (s != null) Handles.SphereHandleCap(0, s.transform.position, Quaternion.identity, 0.25f, EventType.Repaint);
            }
        }

        public static BaseDamageVfxController FindController()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                BaseDamageVfxController c = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BaseDamageVfxController>(true)).FirstOrDefault();
                if (c != null) return c;
            }

            return null;
        }

        /// <summary>Checks references, thresholds and materials of a built setup.</summary>
        public static string Validate(BaseDamageVfxController c)
        {
            var sb = new System.Text.StringBuilder("[BaseDamageVfx] validate " + c.name + ": ");
            int problems = 0;
            BaseDamageVfxConfig config = c.Config;
            if (config == null) { sb.Append("NO CONFIG; "); problems++; }
            else if (!(config.CriticalHealthThreshold > config.SevereHealthThreshold && config.SevereHealthThreshold > config.NearDestructionThreshold && config.NearDestructionThreshold > 0f))
            {
                sb.Append("thresholds not ordered; ");
                problems++;
            }

            if (c.EditorSites.Length == 0 || c.EditorSites.Any(s => s?.Root == null || s.Anchor == null)) { sb.Append("missing burning site; "); problems++; }
            if (c.EditorDestruction == null) { sb.Append("no destruction; "); problems++; }
            if (c.EditorWarning == null) { sb.Append("no HUD warning; "); problems++; }
            foreach (ParticleSystemRenderer r in c.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (!r.enabled) continue;
                if (r.sharedMaterial == null || r.sharedMaterial.shader == null || r.sharedMaterial.GetTexture("_BaseMap") == null)
                {
                    sb.Append("bad material on " + r.name + "; ");
                    problems++;
                }
            }

            if (c.GetComponentsInChildren<Collider>(true).Length > 0) { sb.Append("has colliders; "); problems++; }
            sb.Append(problems == 0 ? "OK" : problems + " problem(s)");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ capture (QA evidence)

        [MenuItem("AlienDefense/VFX/Capture Base Damage States (Level 01, Docs/VFX/Review)")]
        private static void CaptureMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[BaseDamageVfx] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(CaptureStates("Assets/_Game/Scenes/Levels/Level_01.unity", "Docs/VFX/Review"));
        }

        /// <summary>Renders the HQ from the gameplay camera angle at 100/29/15/5/0 % (edit-mode particle simulation), then
        /// reloads the scene without saving.</summary>
        public static string CaptureStates(string scenePath, string outDir)
        {
            Scene active = EditorSceneManager.GetActiveScene();
            string restore = active.path;
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            BaseDamageVfxController c = FindController();
            if (c == null) return "ABORT: no BaseDamageVfxController in " + scenePath;
            Camera gameCam = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)).FirstOrDefault(x => x.CompareTag("MainCamera") || x.name == "Main Camera");
            Quaternion rot = gameCam != null ? gameCam.transform.rotation : Quaternion.Euler(50f, 270f, 0f);
            float fov = gameCam != null ? gameCam.fieldOfView : 40f;
            Transform hq = c.transform.parent;
            Vector3 target = hq.position + Vector3.up * 2.2f;
            Directory.CreateDirectory(outDir);
            var go = new GameObject("BaseDamageCaptureCam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.transform.rotation = rot;
            cam.transform.position = target - cam.transform.forward * 40f; // the whole compound (HQ + buildings) in frame
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 400f;
            var rt = new RenderTexture(1080, 1350, 24);
            cam.targetTexture = rt;
            string log = "";
            foreach (float p in new[] { 1f, 0.29f, 0.15f, 0.05f, 0f })
            {
                c.EditorPreview(p, true);
                c.EditorSimulate(p <= 0f ? 0.3f : 3f);
                if (p <= 0f && c.EditorDestruction != null) c.EditorDestruction.Simulate(0.28f, true, true, true);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                string file = outDir + "/BaseDamage_" + Mathf.RoundToInt(p * 100f).ToString("000") + "pct.png";
                File.WriteAllBytes(file, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                log += file + " (" + c.State + ", sites " + c.ActiveSites + "); ";
            }

            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
            EditorSceneManager.OpenScene(string.IsNullOrEmpty(restore) ? scenePath : restore, OpenSceneMode.Single); // discard the preview state
            return "[BaseDamageVfx] captured " + log;
        }
    }
}
