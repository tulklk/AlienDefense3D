using System.Collections.Generic;
using System.IO;
using AlienDefense.UI.Defense;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools
{
    /// <summary>Builds the Defense popup's 3D showcase in MainMenu ("DefensePreviewWorld"): a small outdoor diorama -
    /// painted lawn with patches and a curved dirt path behind the tower, a bevelled sci-fi display platform sunk into
    /// a worn earth ring, three depths of props (a few tiny details in front, rocks / bushes / a tool box around the
    /// pad, hazy trees and bushes behind, a soft painted backdrop), a warm key + cool fill + rim light, a light post
    /// volume, one camera and the TowerPreviewRenderer that drives them. ONE environment for every tower; only the
    /// tower clone changes.
    ///
    /// Everything sits on the "TowerPreview" layer far from the menu's other worlds; no other camera or light sees
    /// that layer. Scenery comes from Ultimate Stylized Nature (trees, bushes, rocks, grass, flowers) and Low Poly
    /// Construction (tool box, fuel can) as script-free, collider-free copies; the packs are never edited (their
    /// materials are swapped for project-owned URP copies on the instances). Depth without depth of field: far props
    /// use hazed material copies (lighter, lower contrast) and the backdrop is painted soft.
    ///
    /// Re-runnable (the previous DefensePreviewWorld is replaced, generated assets keep their GUIDs). The result is
    /// also saved as the prefab Prefabs/UI/Defense/TowerPreviewEnvironment.prefab. Menu 42 rebuilds it alone and
    /// re-wires the popup; DefenseTabBuilder (menu 31) calls Build too.</summary>
    public static class TowerPreviewWorldBuilder
    {
        public const string LayerName = "TowerPreview";
        private const string RootName = "DefensePreviewWorld";
        private const string ArtFolder = "Assets/_Game/Art/DefensePreview";
        private const string MeshFolder = ArtFolder + "/Meshes";
        private const string PrefabPath = "Assets/_Game/Prefabs/UI/Defense/TowerPreviewEnvironment.prefab";
        private const string VolumePath = "Assets/_Game/Settings/Volumes/PP_TowerPreview.asset";
        private const string MenuScenePath = "Assets/_Game/Scenes/Menu/MainMenu.unity";
        private const string Nature = "Assets/Ultimate Stylized Nature - May 2022/FBX/";
        private const string NatureTextures = "Assets/Ultimate Stylized Nature - May 2022/Textures/";
        private const string Level03Materials = "Assets/_Game/Art/Level03/Materials/";
        private const string Construction = "Assets/Low Poly Construction/Low Poly Construction/";

        // Camera: fixed yaw (the model turns, the world does not), so the scenery is composed in screen terms.
        private const float CameraYaw = 28f;
        private const float CameraPitch = 16f;
        private const float PadTop = 0.21f;

        // Ground mesh extent in screen terms: r = metres to the right of the pad, a = metres away from the camera.
        private const float GroundHalfWidth = 16f, GroundNear = -5f, GroundFar = 26f;
        private const int GroundTexture = 1024, GroundGrid = 48;

        private static readonly Color HazeColor = Hex("#B9D3C4");

        private static int _layer;
        private static Vector3 _right, _far;

        // ------------------------------------------------------------------ menu

        [MenuItem("AlienDefense/Setup/42. Build Tower Preview Environment")]
        private static void RebuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[TowerPreview] Leave Play mode first.");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != MenuScenePath)
            {
                if (scene.isDirty)
                {
                    Debug.LogWarning("[TowerPreview] Save or close the open scene first, then run again (it opens MainMenu).");
                    return;
                }

                scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            }

            TowerPreviewRenderer renderer = Build(scene);
            int wired = 0;
            foreach (TowerDetailPopupView popup in Object.FindObjectsByType<TowerDetailPopupView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(popup);
                so.FindProperty("_previewRenderer").objectReferenceValue = renderer;
                so.ApplyModifiedPropertiesWithoutUndo();
                wired++;
            }

            foreach (TowerPreviewDragArea area in Object.FindObjectsByType<TowerPreviewDragArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(area);
                so.FindProperty("_renderer").objectReferenceValue = renderer;
                so.ApplyModifiedPropertiesWithoutUndo();
                wired++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TowerPreview] Built {RootName} ({CountTriangles(renderer.gameObject)} triangles), prefab {PrefabPath}, re-wired {wired} references, scene saved.");
        }

        /// <summary>Play Mode, Defense popup open: saves the showcase picture of the tower on screen (as rendered, at
        /// its starting angle) to TowerPreviewCaptures/ next to Assets. For comparing towers after a framing change:
        /// press the popup's next arrow and run it again for the next tower.</summary>
        [MenuItem("AlienDefense/Debug/Capture Tower Preview")]
        private static void CaptureFromMenu()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[TowerPreview] Play Mode only: open a tower in the Defense tab first.");
                return;
            }

            var renderer = Object.FindFirstObjectByType<TowerPreviewRenderer>();
            var popup = Object.FindFirstObjectByType<TowerDetailPopupView>();
            if (renderer == null || popup == null || !renderer.HasModel)
            {
                Debug.LogWarning("[TowerPreview] No tower showing.");
                return;
            }

            var so = new SerializedObject(renderer);
            var camera = so.FindProperty("_camera").objectReferenceValue as Camera;
            var anchor = so.FindProperty("_anchor").objectReferenceValue as Transform;
            var title = new SerializedObject(popup).FindProperty("_title").objectReferenceValue as TMPro.TMP_Text;
            for (int i = 0; i < anchor.childCount - 1; i++)
            {
                anchor.GetChild(i).gameObject.SetActive(false); // a just-replaced model is destroyed only at frame end
            }

            Quaternion turn = anchor.localRotation;
            Vector3 size = anchor.localScale;
            anchor.localRotation = Quaternion.identity;
            anchor.localScale = Vector3.one;
            camera.Render();
            anchor.localRotation = turn;
            anchor.localScale = size;

            RenderTexture target = camera.targetTexture;
            RenderTexture plain = RenderTexture.GetTemporary(target.width, target.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(target, plain);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = plain;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            picture.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(plain);

            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TowerPreviewCaptures"));
            Directory.CreateDirectory(folder);
            string name = (title != null ? title.text : "Tower").Replace(" ", "");
            string path = Path.Combine(folder, $"{System.DateTime.Now:HHmmss}_{name}.png");
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            Debug.Log("[TowerPreview] Saved " + path);
        }

        // ------------------------------------------------------------------ build

        public static TowerPreviewRenderer Build(Scene scene)
        {
            _layer = EnsureLayer();
            EditorFolderUtility.EnsureFolder(ArtFolder);
            EditorFolderUtility.EnsureFolder(MeshFolder);

            foreach (GameObject existing in scene.GetRootGameObjects())
            {
                if (existing.name == RootName)
                {
                    Object.DestroyImmediate(existing);
                }
            }

            // Nothing else in the menu may see or light the showcase.
            foreach (GameObject sceneRoot in scene.GetRootGameObjects())
            {
                foreach (Camera other in sceneRoot.GetComponentsInChildren<Camera>(true))
                {
                    other.cullingMask &= ~(1 << _layer);
                    EditorUtility.SetDirty(other);
                }

                foreach (Light other in sceneRoot.GetComponentsInChildren<Light>(true))
                {
                    other.cullingMask &= ~(1 << _layer);
                    EditorUtility.SetDirty(other);
                }
            }

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = new Vector3(600f, -300f, 600f); // far from the menu's base world and profile preview
            root.layer = _layer;

            Quaternion yaw = Quaternion.Euler(0f, 180f + CameraYaw, 0f);
            _far = yaw * Vector3.forward;
            _right = yaw * Vector3.right;

            BuildGround(root.transform, yaw);
            Transform pad = BuildPlatform(root.transform);

            Transform anchor = Child(root.transform, "TowerSpawnPoint");
            anchor.localPosition = Vector3.up * PadTop;

            BuildProps(root.transform);
            Light key, rim;
            BuildLighting(root.transform, out key, out rim);
            Camera camera = BuildCamera(root.transform);
            BuildVolume(root.transform);
            Transform cameraTarget = Child(root.transform, "CameraTarget"); // reference point only: the renderer frames per model
            cameraTarget.localPosition = Vector3.up * (PadTop + 0.8f);

            SetLayer(root.transform);

            var renderer = root.AddComponent<TowerPreviewRenderer>();
            var so = new SerializedObject(renderer);
            so.FindProperty("_camera").objectReferenceValue = camera;
            so.FindProperty("_anchor").objectReferenceValue = anchor;
            so.FindProperty("_pad").objectReferenceValue = pad;
            so.FindProperty("_keyLight").objectReferenceValue = key;
            so.FindProperty("_rimLight").objectReferenceValue = rim;
            so.FindProperty("_cameraYaw").floatValue = CameraYaw;
            so.FindProperty("_cameraPitch").floatValue = CameraPitch;
            so.FindProperty("_ambientSky").colorValue = Hex("#7F93A8");
            so.FindProperty("_ambientEquator").colorValue = Hex("#6E7A6C");
            so.FindProperty("_ambientGround").colorValue = Hex("#4A5136");
            so.ApplyModifiedPropertiesWithoutUndo();

            root.SetActive(false); // switched on only while the popup shows the 3D picture

            EditorFolderUtility.EnsureFolder(Path.GetDirectoryName(PrefabPath).Replace('\\', '/'));
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);
            return renderer;
        }

        // ------------------------------------------------------------------ ground

        /// <summary>One lit grid mesh with a painted texture. The UVs are non-linear (more texels near the pad, fewer
        /// in the distance), so a single 1024 texture stays crisp where the camera looks and still reaches the
        /// horizon. A far haze is painted in; the lawn gently undulates away from the pad.</summary>
        private static void BuildGround(Transform root, Quaternion yaw)
        {
            Transform groundRoot = Child(root, "GroundRoot");
            var groundObject = new GameObject("GrassGround");
            groundObject.transform.SetParent(groundRoot, false);
            groundObject.transform.localRotation = yaw; // mesh x = screen right, mesh z = away from the camera
            var filter = groundObject.AddComponent<MeshFilter>();
            filter.sharedMesh = SaveMesh(GroundMesh(), "M_Preview_Ground");
            var renderer = groundObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = LitMaterial("MAT_Preview_Ground", Color.white, 0f, 0.06f, PaintGround());
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            MakeStatic(groundObject);

            // Backdrop: soft painted distant woods behind the 3D trees; its foot is buried in the lawn.
            GameObject backdrop = Primitive(PrimitiveType.Quad, "Backdrop", groundRoot, At(0f, 21f, 1.2f), new Vector3(52f, 6.5f, 1f));
            backdrop.transform.rotation = Quaternion.LookRotation(_far, Vector3.up);
            backdrop.GetComponent<Renderer>().sharedMaterial = UnlitMaterial("MAT_Preview_Backdrop", PaintBackdrop());
            MakeStatic(backdrop);
        }

        private static float GroundU(float r) => 0.5f + 0.5f * Mathf.Sign(r) * Mathf.Pow(Mathf.Abs(r) / GroundHalfWidth, 0.7f);
        private static float GroundV(float a) => Mathf.Pow(Mathf.Clamp01((a - GroundNear) / (GroundFar - GroundNear)), 0.62f);
        private static float GroundR(float u) => Mathf.Sign(u - 0.5f) * GroundHalfWidth * Mathf.Pow(Mathf.Abs(u * 2f - 1f), 1f / 0.7f);
        private static float GroundA(float v) => GroundNear + (GroundFar - GroundNear) * Mathf.Pow(Mathf.Clamp01(v), 1f / 0.62f);

        /// <summary>Lawn height: flat round the pad (the platform must sit level), soft rolls further out.</summary>
        private static float GroundHeight(float r, float a)
        {
            float d = Mathf.Sqrt(r * r + a * a);
            float k = Mathf.SmoothStep(0f, 1f, (d - 4f) / 6f);
            return k * 0.32f * (Mathf.PerlinNoise(r * 0.13f + 5.3f, a * 0.13f + 9.1f) - 0.42f);
        }

        private static Mesh GroundMesh()
        {
            int n = GroundGrid;
            var vertices = new Vector3[(n + 1) * (n + 1)];
            var uvs = new Vector2[vertices.Length];
            for (int y = 0; y <= n; y++)
            {
                for (int x = 0; x <= n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float r = GroundR(u), a = GroundA(v);
                    vertices[y * (n + 1) + x] = new Vector3(r, GroundHeight(r, a), a);
                    uvs[y * (n + 1) + x] = new Vector2(u, v);
                }
            }

            var triangles = new int[n * n * 6];
            int t = 0;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int i = y * (n + 1) + x;
                    triangles[t++] = i;
                    triangles[t++] = i + n + 1;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + n + 1;
                    triangles[t++] = i + n + 2;
                }
            }

            var mesh = new Mesh { name = "M_Preview_Ground", vertices = vertices, uv = uvs, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Dirt path: a soft curve behind the tower - closest behind-left, sweeping away to the right.
        private static float PathCentre(float r) => 3.35f + 0.3f * r + 0.045f * r * r;
        private static float PathHalfWidth(float r) => 0.6f + 0.12f * Mathf.Sin(0.7f * r + 1.3f);

        private static float PathDistance(float r, float a)
        {
            float slope = 0.3f + 0.09f * r;
            return (a - PathCentre(r)) / Mathf.Sqrt(1f + slope * slope);
        }

        private static Texture2D PaintGround()
        {
            const int size = GroundTexture;
            var pixels = new Color32[size * size];
            Color grassDark = Hex("#4A6A33"), grassMid = Hex("#62843F"), grassLight = Hex("#82A04F"), grassDry = Hex("#8E9150");
            Color dirtDark = Hex("#6E5638"), dirtMid = Hex("#8C7149"), dirtLight = Hex("#A68A5E"), pebble = Hex("#B2A388");
            Color hazeGround = Hex("#6F8E62");

            for (int py = 0; py < size; py++)
            {
                float a = GroundA((py + 0.5f) / size);
                for (int px = 0; px < size; px++)
                {
                    float r = GroundR((px + 0.5f) / size);

                    // Lawn: large soft patches, medium mottling, fine speckle - never one flat green.
                    float patches = Mathf.PerlinNoise(r * 0.17f + 11.3f, a * 0.17f + 3.7f);
                    float mottle = Mathf.PerlinNoise(r * 0.75f + 2.1f, a * 0.75f + 8.4f);
                    float fine = Mathf.PerlinNoise(r * 3.3f + 7.7f, a * 3.3f + 1.9f);
                    float blades = Mathf.PerlinNoise(r * 11f + 4.2f, a * 11f + 6.6f);
                    float tone = Mathf.Clamp01(patches * 0.65f + mottle * 0.45f - 0.1f);
                    Color c = tone < 0.5f ? Color.Lerp(grassDark, grassMid, tone * 2f) : Color.Lerp(grassMid, grassLight, (tone - 0.5f) * 2f);
                    float dry = Mathf.Clamp01((Mathf.PerlinNoise(r * 0.32f + 20f, a * 0.32f + 14f) - 0.62f) * 4f);
                    c = Color.Lerp(c, grassDry, dry * 0.5f);
                    c *= 0.92f + 0.16f * fine;
                    c = Color.Lerp(c, grassLight * 1.08f, Mathf.Clamp01((blades - 0.68f) * 4f) * 0.35f);

                    // Worn earth ring round the platform, ragged at the edge.
                    float rr = Mathf.Sqrt(r * r + a * a);
                    float ragged = (Mathf.PerlinNoise(r * 2.4f + 30f, a * 2.4f + 12f) - 0.5f) * 0.5f;
                    float worn = 1f - Mathf.SmoothStep(0f, 1f, (rr + ragged - 1.2f) / 0.75f);
                    Color earth = Color.Lerp(dirtDark, dirtMid, Mathf.PerlinNoise(r * 1.9f, a * 1.9f));
                    c = Color.Lerp(c, earth, worn * 0.7f);
                    c *= 1f - 0.28f * (1f - Mathf.SmoothStep(0f, 1f, (rr - 1.05f) / 0.55f)); // contact darkening at the pad foot

                    // Dirt path with a soft, uneven border, a darker damp edge, ruts and pebbles.
                    float hw = PathHalfWidth(r);
                    float d = Mathf.Abs(PathDistance(r, a)) + (Mathf.PerlinNoise(r * 1.4f + 50f, a * 1.4f + 70f) - 0.5f) * 0.42f;
                    float onPath = 1f - Mathf.SmoothStep(0f, 1f, (d - hw + 0.22f) / 0.38f);
                    if (onPath > 0.001f)
                    {
                        Color dirt = Color.Lerp(dirtMid, dirtLight, Mathf.PerlinNoise(r * 1.6f + 9f, a * 1.6f + 4f));
                        dirt *= 0.9f + 0.2f * Mathf.PerlinNoise(r * 6f + 3f, a * 6f + 8f);
                        float rut = Mathf.Exp(-Mathf.Pow((d - hw * 0.45f) / 0.07f, 2f)) * 0.12f;
                        dirt *= 1f - rut;
                        if (Mathf.PerlinNoise(r * 17f + 1f, a * 17f + 2f) > 0.78f)
                        {
                            dirt = Color.Lerp(dirt, pebble, 0.65f);
                        }

                        c = Color.Lerp(c, dirt, onPath);
                    }

                    c *= 1f - 0.14f * Mathf.Exp(-Mathf.Pow((d - hw - 0.05f) / 0.16f, 2f)); // damp border line

                    // Distance haze: lighter, less saturated far away (the background reads softer than the tower).
                    float haze = Mathf.SmoothStep(0f, 1f, (a - 7f) / 14f);
                    c = Color.Lerp(c, hazeGround, haze * 0.6f);
                    c.a = 1f;
                    pixels[py * size + px] = c;
                }
            }

            return WriteTexture("T_Preview_Ground", pixels, size, size, false, true, TextureWrapMode.Clamp);
        }

        /// <summary>Soft distant woods: pale sky, two rows of blurred tree crowns (the far row hazier), melting into
        /// the hazy lawn at the bottom. Painted blurry, so the tower in front reads sharp (fake depth of field).</summary>
        private static Texture2D PaintBackdrop()
        {
            const int width = 1024, height = 256;
            var pixels = new Color32[width * height];
            Color skyTop = Hex("#C6DCE6"), skyLow = Hex("#E2EBDD"), farWoods = Hex("#9DBB98"), nearWoods = Hex("#7FA276");
            Color meadow = Hex("#86A57A");
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width;
                    Color c = Color.Lerp(skyLow, skyTop, Mathf.SmoothStep(0f, 1f, (v - 0.45f) / 0.55f));

                    // Tree line heights: sums of soft bumps, so the crowns read as rounded canopies.
                    float farLine = 0.5f + 0.09f * Mathf.PerlinNoise(u * 7f, 1.3f) + 0.06f * Mathf.PerlinNoise(u * 19f, 4.1f);
                    float nearLine = 0.4f + 0.12f * Mathf.PerlinNoise(u * 5f + 3f, 7.7f) + 0.07f * Mathf.PerlinNoise(u * 15f + 1f, 2.2f);
                    c = Color.Lerp(c, farWoods, 1f - Mathf.SmoothStep(0f, 1f, (v - farLine + 0.03f) / 0.06f));
                    Color near = nearWoods * (0.92f + 0.12f * Mathf.PerlinNoise(u * 24f, v * 12f));
                    c = Color.Lerp(c, near, 1f - Mathf.SmoothStep(0f, 1f, (v - nearLine + 0.03f) / 0.07f));
                    c = Color.Lerp(meadow, c, Mathf.SmoothStep(0f, 1f, (v - 0.18f) / 0.14f)); // foot = hazy lawn
                    c.a = 1f;
                    pixels[y * width + x] = c;
                }
            }

            return WriteTexture("T_Preview_Backdrop", pixels, width, height, false, false, TextureWrapMode.Clamp);
        }

        // ------------------------------------------------------------------ platform

        /// <summary>Bevelled sci-fi display platform, slightly sunk into the earth ring: dark metal skirt, a step with a
        /// glowing cyan band, small cyan lights on the skirt, a panelled light-metal top plate, and soft contact shading
        /// on the plate and on the ground. The renderer scales it (x/z) to the tower's footprint.</summary>
        private static Transform BuildPlatform(Transform root)
        {
            Transform platformRoot = Child(root, "PlatformRoot");
            Transform pad = Child(platformRoot, "TowerPlatform");

            Material body = LitMaterial("MAT_Preview_PadBody", Hex("#3A4352"), 0.35f, 0.55f, null);
            Material top = LitMaterial("MAT_Preview_PadTop", Color.white, 0.3f, 0.5f, PaintPadTop());
            Material glow = UnlitColorMaterial("MAT_Preview_PadGlow", Hex("#4FE9FF"));
            Material lamps = UnlitColorMaterial("MAT_Preview_PadLights", Hex("#B6F7FF"));

            Vector2[] bodyProfile =
            {
                new Vector2(1.14f, -0.06f), new Vector2(1.14f, 0.02f), new Vector2(1.1f, 0.062f), new Vector2(1.0f, 0.072f),
                new Vector2(0.985f, 0.088f), new Vector2(0.985f, 0.14f), new Vector2(0.955f, 0.168f), new Vector2(0.9f, 0.172f),
                new Vector2(0.88f, 0.185f), new Vector2(0.88f, 0.196f), new Vector2(0.86f, PadTop),
            };
            MeshPart("Body", pad, SaveMesh(Lathe("M_Preview_PadBody", bodyProfile, 72), "M_Preview_PadBody"), body, true);
            MeshPart("TopPlate", pad, SaveMesh(Disc("M_Preview_PadTop", 0.861f, PadTop, 72), "M_Preview_PadTop"), top, true);
            MeshPart("GlowBand", pad, SaveMesh(Lathe("M_Preview_PadGlow", new[] { new Vector2(0.989f, 0.101f), new Vector2(0.989f, 0.121f) }, 72), "M_Preview_PadGlow"), glow, false);
            MeshPart("GlowRing", pad, SaveMesh(Lathe("M_Preview_PadGlowRing", new[] { new Vector2(0.94f, 0.1705f), new Vector2(0.915f, 0.1705f) }, 72), "M_Preview_PadGlowRing"), glow, false);
            MeshPart("RimLights", pad, SaveMesh(RimLamps(), "M_Preview_PadLamps"), lamps, false);

            // Soft contact shading: under the tower on the plate, and round the pad's foot on the ground.
            GameObject plateShade = Primitive(PrimitiveType.Quad, "ContactShadow", pad, Vector3.up * (PadTop + 0.003f), new Vector3(1.55f, 1.55f, 1f));
            plateShade.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            plateShade.GetComponent<Renderer>().sharedMaterial = BlobMaterial("MAT_Preview_BlobShadow", 0.42f);
            GameObject groundShade = Primitive(PrimitiveType.Quad, "GroundContactShadow", pad, Vector3.up * 0.006f, new Vector3(2.95f, 2.95f, 1f));
            groundShade.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            groundShade.GetComponent<Renderer>().sharedMaterial = BlobMaterial("MAT_Preview_GroundShadow", 0.5f);
            return pad;
        }

        private static void MeshPart(string name, Transform parent, Mesh mesh, Material material, bool castShadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.Off;
        }

        /// <summary>A surface of revolution with hard edges between profile segments (crisp bevels).</summary>
        private static Mesh Lathe(string name, Vector2[] profile, int segments)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int p = 0; p < profile.Length - 1; p++)
            {
                Vector2 p0 = profile[p], p1 = profile[p + 1];
                Vector2 along = (p1 - p0).normalized;
                Vector2 n2 = new Vector2(along.y, -along.x); // outward for a profile running outside -> inside / bottom -> top
                int start = vertices.Count;
                for (int s = 0; s <= segments; s++)
                {
                    float angle = s * Mathf.PI * 2f / segments;
                    float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                    vertices.Add(new Vector3(cos * p0.x, p0.y, sin * p0.x));
                    vertices.Add(new Vector3(cos * p1.x, p1.y, sin * p1.x));
                    Vector3 normal = new Vector3(cos * n2.x, n2.y, sin * n2.x).normalized;
                    normals.Add(normal);
                    normals.Add(normal);
                    uvs.Add(new Vector2(s / (float)segments, p / (float)profile.Length));
                    uvs.Add(new Vector2(s / (float)segments, (p + 1) / (float)profile.Length));
                }

                for (int s = 0; s < segments; s++)
                {
                    int a = start + s * 2, b = a + 2, c = a + 1, d = a + 3;
                    AddQuad(vertices, normals[a], triangles, a, b, c, d);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Two triangles (a b c) (b d c) wound so their face points along <paramref name="facing"/>.</summary>
        private static void AddQuad(List<Vector3> v, Vector3 facing, List<int> triangles, int a, int b, int c, int d)
        {
            bool flip = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), facing) < 0f;
            if (flip)
            {
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
            else
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
            }
        }

        /// <summary>Flat disc facing up with planar UVs (the painted top plate).</summary>
        private static Mesh Disc(string name, float radius, float y, int segments)
        {
            var vertices = new List<Vector3> { new Vector3(0f, y, 0f) };
            var uvs = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var triangles = new List<int>();
            for (int s = 0; s <= segments; s++)
            {
                float angle = s * Mathf.PI * 2f / segments;
                vertices.Add(new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(angle) * 0.5f, 0.5f + Mathf.Sin(angle) * 0.5f));
            }

            for (int s = 1; s <= segments; s++)
            {
                bool up = Vector3.Cross(vertices[s] - vertices[0], vertices[s + 1] - vertices[0]).y > 0f;
                triangles.Add(0);
                triangles.Add(up ? s : s + 1);
                triangles.Add(up ? s + 1 : s);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Twelve small lamp blocks on the skirt, merged into one mesh (one draw).</summary>
        private static Mesh RimLamps()
        {
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            const int count = 12;
            var combine = new CombineInstance[count];
            for (int i = 0; i < count; i++)
            {
                float angle = (i + 0.5f) * 360f / count;
                Quaternion turn = Quaternion.Euler(0f, angle, 0f);
                Vector3 position = turn * new Vector3(0f, 0.07f, 1.055f);
                combine[i] = new CombineInstance
                {
                    mesh = cube,
                    transform = Matrix4x4.TRS(position, turn * Quaternion.Euler(-6f, 0f, 0f), new Vector3(0.085f, 0.022f, 0.04f)),
                };
            }

            var mesh = new Mesh { name = "M_Preview_PadLamps" };
            mesh.CombineMeshes(combine, true, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Texture2D PaintPadTop()
        {
            const int size = 512;
            var pixels = new Color32[size * size];
            Color centre = Hex("#6E7787"), edge = Hex("#565F6E"), groove = Hex("#2B313B"), bolt = Hex("#A9B1BE"), inner = Hex("#636C7C");
            Color accent = Hex("#53D8F0");
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float angle = Mathf.Atan2(v, u);
                    Color c = Color.Lerp(centre, edge, Mathf.SmoothStep(0f, 1f, r));
                    if (r < 0.6f)
                    {
                        c = Color.Lerp(inner, centre, r / 0.6f);
                        c *= 0.97f + 0.03f * Mathf.Sin(r * 260f); // brushed rings
                    }

                    // Grooves: two rings and eight panel seams between them.
                    float ring = Mathf.Min(Mathf.Abs(r - 0.6f), Mathf.Abs(r - 0.9f));
                    float seamAngle = Mathf.Abs(Mathf.Repeat(angle / (Mathf.PI * 2f) * 8f, 1f) - 0.5f) * 2f; // 1 at a seam
                    float seam = r > 0.6f && r < 0.9f ? Mathf.Clamp01((seamAngle - 0.985f) / 0.015f) : 0f;
                    c = Color.Lerp(c, groove, Mathf.Max(Mathf.Clamp01(1f - ring / 0.012f), seam));

                    // Thin cyan inlay just inside the inner groove.
                    c = Color.Lerp(c, accent, Mathf.Clamp01(1f - Mathf.Abs(r - 0.575f) / 0.008f) * 0.8f);

                    // Bolts round the outer band.
                    float boltAngle = Mathf.Repeat(angle / (Mathf.PI * 2f) * 16f, 1f) - 0.5f;
                    float bx = boltAngle * (Mathf.PI * 2f / 16f) * 0.95f, by = r - 0.95f;
                    float bd = Mathf.Sqrt(bx * bx + by * by);
                    if (bd < 0.02f)
                    {
                        c = Color.Lerp(groove, bolt, Mathf.Clamp01((0.02f - bd) / 0.008f));
                    }

                    c *= 0.95f + 0.08f * Mathf.PerlinNoise(u * 9f + 3f, v * 9f + 5f); // light wear
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }

            return WriteTexture("T_Preview_PadTop", pixels, size, size, false, true, TextureWrapMode.Clamp);
        }

        // ------------------------------------------------------------------ props

        private struct Placement
        {
            public string Path;
            public float Right, Away, Yaw, Scale;
            public bool Far;
            public float Sink;
        }

        private static Placement N(string name, float right, float away, float yaw, float scale, float sink = 0f)
        {
            return new Placement { Path = Nature + name + ".fbx", Right = right, Away = away, Yaw = yaw, Scale = scale, Sink = sink };
        }

        private static Placement Far(Placement p)
        {
            p.Far = true;
            return p;
        }

        /// <summary>Composed in clusters, never touching the tower (nothing inside ~2.1 m of the pad centre, nothing
        /// tall straight behind it): a couple of tiny details at the bottom corners, a tool corner on the left, rocks
        /// and a bush on the right, low bushes along the path, trees framing the sides far behind.</summary>
        private static void BuildProps(Transform root)
        {
            Transform foreground = Child(root, "ForegroundProps");
            foreach (Placement p in new[]
            {
                N("Grass_Small", -2.55f, -1.05f, 30f, 1.2f), N("Grass_Large", -2.15f, -1.6f, 120f, 0.9f),
                N("Flower_4_Clump", -2.95f, -0.7f, 0f, 0.95f), N("Grass_Small", 2.8f, -1.25f, 200f, 1.15f),
                N("Rock_2", 2.4f, -1.7f, 40f, 0.17f, 0.03f), N("Grass_Small", 3.25f, -0.55f, 90f, 0.9f),
            })
            {
                Place(p, foreground);
            }

            Transform midground = Child(root, "MidgroundProps");
            Prop(Construction + "Toolbox.fbx", midground, -2.35f, 0.85f, 35f, 0.8f);
            Prop(Construction + "Fuel Can.fbx", midground, -3.0f, 1.55f, -20f, 0.62f);
            foreach (Placement p in new[]
            {
                // left: tool corner dressing
                N("Grass_Large", -1.95f, 1.5f, 60f, 1.0f), N("Flower_2_Clump", -2.8f, 0.3f, 0f, 1.0f), N("Grass_Small", -3.4f, 1.1f, 10f, 1.1f),
                // right: rock + bush cluster
                N("Rock_5", 2.7f, 1.05f, 40f, 0.5f, 0.05f), N("Rock_1", 3.25f, 1.6f, 100f, 0.38f, 0.03f), N("Bush_Small_Flowers", 3.75f, 2.7f, 0f, 0.7f),
                N("Grass_Small", 2.2f, 1.55f, 0f, 1.1f), N("Grass_Large", 3.1f, 0.35f, 0f, 0.9f), N("Flower_1_Clump", 2.05f, 0.55f, 0f, 0.8f),
                // along the path
                N("Bush", -3.7f, 3.3f, 0f, 0.85f), N("Grass_Large", -1.3f, 2.45f, 40f, 0.9f), N("Grass_Small", 1.2f, 2.85f, 0f, 1.0f),
                N("Rock_3", -4.6f, 4.6f, 70f, 0.55f, 0.05f), N("Plant_1", 1.9f, 5.2f, 0f, 0.8f), N("Bush_Flowers", 5.0f, 6.0f, 0f, 1.0f),
                N("Rock_2", 3.0f, 5.9f, 0f, 0.32f, 0.03f), N("Grass_Small", -2.4f, 4.2f, 0f, 1.1f), N("Flower_3_Clump", 0.4f, 4.6f, 0f, 1.0f),
            })
            {
                Place(p, midground);
            }

            Transform background = Child(root, "BackgroundProps");
            foreach (Placement p in new[]
            {
                // The low camera sees only ~2 m up this far back, so the background is a soft wall of foliage: big
                // overlapping bush masses (no bare trunks), lower straight behind the tower so its silhouette stays clean.
                Far(N("Bush_Large", -9.5f, 12.5f, 0f, 1.9f, 0.3f)), Far(N("Bush_Large", -6.4f, 11.2f, 70f, 1.6f, 0.25f)),
                Far(N("Bush_Large_Flowers", -3.6f, 12.8f, 140f, 1.7f, 0.3f)), Far(N("Bush_Large", -1.2f, 14.5f, 20f, 1.8f, 0.4f)),
                Far(N("Bush_Large", 1.9f, 13.6f, 200f, 1.5f, 0.35f)), Far(N("Bush_Large", 4.6f, 12.0f, 100f, 1.7f, 0.25f)),
                Far(N("Bush_Large_Flowers", 7.6f, 11.4f, 30f, 1.6f, 0.25f)), Far(N("Bush_Large", 10.4f, 13.2f, 300f, 1.9f, 0.3f)),
                Far(N("Bush", -4.9f, 9.0f, 0f, 1.1f)), Far(N("Bush", 0.3f, 10.6f, 50f, 1.0f)),
                Far(N("Bush_Small", 3.0f, 9.4f, 0f, 0.9f)), Far(N("Bush", 6.3f, 9.6f, 120f, 1.1f)),
                Far(N("PineTree_1", -11.5f, 15.5f, 0f, 1.3f)), Far(N("PineTree_1", 12.5f, 16.0f, 60f, 1.3f)),
            })
            {
                Place(p, background);
            }

            BuildPollen(midground);
        }

        private static void Place(Placement p, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p.Path);
            if (prefab == null)
            {
                Debug.LogWarning("[TowerPreviewWorldBuilder] Missing " + p.Path);
                return;
            }

            GameObject go = Instance(prefab, parent);
            go.transform.localRotation = Quaternion.Euler(0f, p.Yaw, 0f) * prefab.transform.localRotation;
            go.transform.localScale = prefab.transform.localScale * p.Scale;
            // Nature pieces have their pivot on the ground (roots / rock bottoms dip below it on purpose).
            go.transform.localPosition = At(p.Right, p.Away, GroundHeight(p.Right, p.Away) - p.Sink);

            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = p.Far ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.receiveShadows = true;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                Material[] materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material owned = NatureMaterial(materials[i] != null ? materials[i].name : "");
                    if (owned != null)
                    {
                        materials[i] = p.Far ? FarMaterial(owned) : MidMaterial(owned);
                    }
                }

                r.sharedMaterials = materials;
            }

            MakeStatic(go);
        }

        /// <summary>A non-nature prop (tool box, fuel can): stood on the ground by its bounds.</summary>
        private static void Prop(string path, Transform parent, float right, float away, float yaw, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning("[TowerPreviewWorldBuilder] Missing " + path);
                return;
            }

            GameObject go = Instance(prefab, parent);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
            go.transform.localScale = prefab.transform.localScale * scale;
            go.transform.localPosition = At(right, away);
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer r in renderers)
                {
                    bounds.Encapsulate(r.bounds);
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    FixMaterials(r);
                }

                go.transform.position += Vector3.up * (parent.position.y + GroundHeight(right, away) - bounds.min.y);
            }

            MakeStatic(go);
        }

        private static GameObject Instance(GameObject prefab, Transform parent)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (MonoBehaviour behaviour in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                Object.DestroyImmediate(behaviour);
            }

            foreach (Collider collider in go.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(collider);
            }

            return go;
        }

        /// <summary>A dozen slow pollen motes drifting over the lawn - barely there, never busier than the tower.</summary>
        private static void BuildPollen(Transform parent)
        {
            var go = new GameObject("AmbientPollen");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = At(0f, 2.2f, 1.2f);
            go.transform.localRotation = Quaternion.LookRotation(_far, Vector3.up);
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = particles.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
            main.startColor = new Color(1f, 0.97f, 0.82f, 0.85f);
            main.maxParticles = 12;
            main.gravityModifier = -0.004f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 1.5f;
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(7f, 1.6f, 4f);
            ParticleSystem.NoiseModule noise = particles.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 0.3f;
            ParticleSystem.ColorOverLifetimeModule fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = BlobMaterial("MAT_Preview_Pollen", 1f, true);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // ------------------------------------------------------------------ lights, camera, volume

        private static void BuildLighting(Transform root, out Light key, out Light rim)
        {
            Transform lighting = Child(root, "LightingRoot");
            // Key: warm sun from the upper front-left - the one shadow caster (the renderer makes it the main light).
            key = AddLight(lighting, "KeyLight", (_far * 0.4f + _right * 0.78f + Vector3.down * 0.85f).normalized, Hex("#FFF0D8"), 1.12f);
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.72f;
            // Fill: cool and weak from the right, lifts the shadow side.
            AddLight(lighting, "FillLight", (_far * 0.25f - _right * 0.9f + Vector3.down * 0.35f).normalized, Hex("#BCD2FF"), 0.32f);
            // Rim: low from behind - a bright edge that separates the tower from the background (tinted per element).
            rim = AddLight(lighting, "RimLight", (-_far * 0.9f - _right * 0.2f + Vector3.down * 0.28f).normalized, Hex("#FFF4E2"), 0.85f);
        }

        private static Camera BuildCamera(Transform root)
        {
            var cameraObject = new GameObject("PreviewCamera");
            cameraObject.transform.SetParent(root, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 30f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Hex("#CFE2E6");
            camera.cullingMask = 1 << _layer;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 60f;
            camera.allowHDR = false;
            // NO MSAA: on Vulkan (Android) an MSAA render texture + URP post-processing broke the render pass
            // ("Blit Post Processing: Attachment 0 was created with 1 samples but 2 samples were requested") and the
            // preview showed garbage. Edges are smoothed by FXAA + a screen-sized texture (TowerPreviewRenderer).
            camera.allowMSAA = false;
            camera.enabled = false;
            var cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true; // only the showcase's own volume (its layer) applies
            cameraData.volumeLayerMask = 1 << _layer;
            cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing; // post AA: the RT is single-sample
            cameraData.dithering = true;
            cameraData.renderShadows = true;
            cameraData.requiresColorOption = CameraOverrideOption.Off;
            cameraData.requiresDepthOption = CameraOverrideOption.Off;
            cameraObject.transform.SetPositionAndRotation(root.position + At(0f, -7f, 2.6f), Quaternion.Euler(CameraPitch, 180f + CameraYaw, 0f));
            return camera;
        }

        /// <summary>Light grading for the showcase only (a global volume on the showcase layer, which only its camera
        /// listens to): subtle bloom on the cyan pad lights, a little contrast and saturation, a faint vignette.</summary>
        private static void BuildVolume(Transform root)
        {
            EditorFolderUtility.EnsureFolder(Path.GetDirectoryName(VolumePath).Replace('\\', '/'));
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumePath);
            }

            Bloom bloom = Component<Bloom>(profile);
            bloom.threshold.Override(0.88f);
            bloom.intensity.Override(0.32f);
            bloom.scatter.Override(0.55f);
            ColorAdjustments grade = Component<ColorAdjustments>(profile);
            grade.contrast.Override(9f);
            grade.saturation.Override(6f);
            grade.postExposure.Override(0f);
            Vignette vignette = Component<Vignette>(profile);
            vignette.intensity.Override(0.13f);
            vignette.smoothness.Override(0.5f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var go = new GameObject("PreviewVolume");
            go.transform.SetParent(root, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 5f;
            volume.sharedProfile = profile;
        }

        private static T Component<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component))
            {
                return component;
            }

            component = profile.Add<T>(false);
            component.name = typeof(T).Name;
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        // ------------------------------------------------------------------ helpers

        private static Vector3 At(float screenRight, float away, float height = 0f) => _right * screenRight + _far * away + Vector3.up * height;

        private static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 scale)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        private static void MakeStatic(GameObject go)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            }
        }

        private static Light AddLight(Transform parent, string name, Vector3 direction, Color color, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.cullingMask = 1 << _layer; // lights the showcase and nothing else in the menu
            return light;
        }

        private static void SetLayer(Transform root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = _layer;
            }
        }

        private static int CountTriangles(GameObject root)
        {
            int triangles = 0;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null)
                {
                    for (int s = 0; s < filter.sharedMesh.subMeshCount; s++)
                    {
                        triangles += (int)filter.sharedMesh.GetIndexCount(s) / 3;
                    }
                }
            }

            return triangles;
        }

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = MeshFolder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            EditorUtility.CopySerialized(mesh, existing); // same asset, same GUID
            existing.name = name;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        // ------------------------------------------------------------------ materials

        private static readonly Dictionary<string, Material> NatureCache = new Dictionary<string, Material>();

        /// <summary>The nature pack's FBX materials import without textures: use the project's URP copies (the ones
        /// Level 03 made, Art/Level03/Materials/MAT3_Nature_*), creating any that are missing alongside them.</summary>
        private static Material NatureMaterial(string sourceName)
        {
            string textureName = sourceName == "Rock" ? "Rocks" : sourceName == "Lit" ? "Grass" : sourceName;
            if (string.IsNullOrEmpty(textureName) || !File.Exists(NatureTextures + textureName + ".png"))
            {
                return null;
            }

            if (NatureCache.TryGetValue(textureName, out Material cached) && cached != null)
            {
                return cached;
            }

            string path = Level03Materials + "MAT3_Nature_" + textureName + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "MAT3_Nature_" + textureName, enableInstancing = true };
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(NatureTextures + textureName + ".png"));
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_Smoothness", 0.08f);
                material.SetFloat("_Metallic", 0f);
                if (textureName.Contains("Leaves") || textureName == "Flowers" || textureName == "Grass")
                {
                    material.SetFloat("_AlphaClip", 1f);
                    material.SetFloat("_Cutoff", 0.45f);
                    material.SetFloat("_Cull", 0f);
                    material.EnableKeyword("_ALPHATEST_ON");
                    material.renderQueue = (int)RenderQueue.AlphaTest;
                }

                EditorFolderUtility.EnsureFolder(Level03Materials.TrimEnd('/'));
                AssetDatabase.CreateAsset(material, path);
            }

            NatureCache[textureName] = material;
            return material;
        }

        /// <summary>Near / mid copy: the pack's leaf greens are very saturated; pulled a little towards olive so the
        /// scenery stays under the tower's colours. The pack and the Level 03 materials stay untouched.</summary>
        private static Material MidMaterial(Material source)
        {
            string path = ArtFolder + "/MAT_PreviewMid_" + source.name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.CopyPropertiesFromMaterial(source);
                material.shader = source.shader;
            }

            material.name = "MAT_PreviewMid_" + source.name;
            // Rocks: the pack's rock texture is near-black; lifted to a soft grey-beige stone.
            material.SetColor("_BaseColor", source.name.Contains("Rocks") ? new Color(1.55f, 1.48f, 1.36f) : new Color(0.86f, 0.76f, 0.8f));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Hazed copy for the background: lighter, flatter and a touch bluer (cheap aerial perspective).</summary>
        private static Material FarMaterial(Material source)
        {
            string path = ArtFolder + "/MAT_PreviewFar_" + source.name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.CopyPropertiesFromMaterial(source);
                material.shader = source.shader;
            }

            material.name = "MAT_PreviewFar_" + source.name;
            material.SetColor("_BaseColor", Color.Lerp(Color.white, HazeColor, 0.55f) * 0.62f);
            material.SetColor("_EmissionColor", HazeColor * 0.42f);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Props whose materials are not URP (they would render magenta) get a project-owned URP Lit copy.</summary>
        private static void FixMaterials(Renderer renderer)
        {
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                Material source = materials[i];
                if (source == null || source.shader == null || source.shader.name.StartsWith("Universal Render Pipeline")
                    || source.shader.name.StartsWith("AlienDefense") || source.shader.name.StartsWith("Shader Graphs"))
                {
                    continue;
                }

                string path = ArtFolder + "/MAT_Preview_" + source.name.Replace(' ', '_') + ".mat";
                var owned = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (owned == null)
                {
                    owned = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    Color color = source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
                    Texture texture = source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : null;
                    owned.SetColor("_BaseColor", color);
                    owned.SetTexture("_BaseMap", texture);
                    owned.SetFloat("_Smoothness", 0.2f);
                    AssetDatabase.CreateAsset(owned, path);
                }

                materials[i] = owned;
                changed = true;
            }

            if (changed)
            {
                renderer.sharedMaterials = materials;
            }
        }

        private static Material LitMaterial(string name, Color color, float metallic, float smoothness, Texture2D texture)
        {
            string path = ArtFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material UnlitMaterial(string name, Texture2D texture)
        {
            string path = ArtFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material UnlitColorMaterial(string name, Color color)
        {
            string path = ArtFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_BaseMap", null);
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Soft round blob (plain alpha blend, no depth write): contact shading, or a pollen mote.</summary>
        private static Material BlobMaterial(string name, float opacity, bool light = false)
        {
            string path = ArtFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.mainTexture = light ? PaintBlob("T_Preview_Mote", Color.white, 1f, 1.6f) : PaintBlob("T_Preview_BlobShadow", Hex("#0B140B"), 1f, 2f);
            material.color = new Color(1f, 1f, 1f, opacity);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D PaintBlob(string name, Color colour, float opacity, float falloff)
        {
            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)), falloff);
                    pixels[y * size + x] = new Color(colour.r, colour.g, colour.b, a * opacity);
                }
            }

            return WriteTexture(name, pixels, size, size, true, false, TextureWrapMode.Clamp);
        }

        private static Texture2D WriteTexture(string name, Color32[] pixels, int width, int height, bool alpha, bool mipmaps, TextureWrapMode wrap)
        {
            string path = ArtFolder + "/" + name + ".png";
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = alpha;
            importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.mipmapEnabled = mipmaps;
            importer.wrapMode = wrap;
            importer.maxTextureSize = Mathf.Max(width, height);
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = Mathf.Max(width, height),
                format = alpha ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6,
            });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static int EnsureLayer()
        {
            int existing = LayerMask.NameToLayer(LayerName);
            if (existing >= 0)
            {
                return existing;
            }

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                SerializedProperty layer = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(layer.stringValue))
                {
                    layer.stringValue = LayerName;
                    tagManager.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssets();
                    return i;
                }
            }

            Debug.LogError("[TowerPreviewWorldBuilder] No free layer for " + LayerName + ".");
            return 0;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color color);
            return color;
        }
    }
}
