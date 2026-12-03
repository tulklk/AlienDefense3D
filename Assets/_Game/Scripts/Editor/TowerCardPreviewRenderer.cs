using System;
using System.Collections.Generic;
using AlienDefense.Towers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools
{
    /// <summary>Photographs tower models for the Choose Tower cards, in the Editor only. A studio (empty scene, one
    /// camera, key / fill / rim lights) is opened once for a whole batch and the user's scenes are reopened afterwards.
    /// Each shot poses a CLONE of the model under a PreviewRoot (TowerCardPreviewSettings: yaw, turret / gun pose),
    /// switches off everything that is not a mesh (scripts, colliders, particles, lines, audio - nothing can fire),
    /// fits the model's real vertices into the frame, renders on a transparent background with 8x MSAA and adds a soft
    /// contact shadow under the base.</summary>
    internal sealed class TowerCardPreviewRenderer : IDisposable
    {
        private const int Layer = 31;

        /// <summary>Share of the picture the model may fill (height / width) at Scale 1; the rest is margin so
        /// barrels, antennas and the base are never cropped.</summary>
        private const float FillHeight = 0.84f;
        private const float FillWidth = 0.9f;

        private readonly SceneSetup[] _before;
        private readonly Camera _camera;
        private readonly List<Vector3> _points = new List<Vector3>(4096);

        public TowerCardPreviewRenderer()
        {
            EditorSceneManager.SaveOpenScenes();
            _before = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.84f, 0.95f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.32f, 0.4f);
            RenderSettings.fog = false;

            // Camera looks along +Z; lights are placed relative to that view.
            Light("Key", new Vector3(35f, -30f, 0f), new Color(1f, 0.95f, 0.86f), 1.45f);
            Light("Fill", new Vector3(15f, 45f, 0f), new Color(0.55f, 0.85f, 1f), 0.6f);
            Light("Rim", new Vector3(25f, 160f, 0f), new Color(0.35f, 0.85f, 1f), 1.6f);
            Light("Rim2", new Vector3(20f, 210f, 0f), new Color(0.45f, 0.75f, 1f), 0.9f);

            var go = new GameObject("PreviewCamera");
            _camera = go.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _camera.cullingMask = 1 << Layer;
            _camera.allowHDR = false;
            _camera.allowMSAA = true;
            _camera.aspect = 1f;
        }

        /// <summary>One transparent square picture of <paramref name="model"/>; null if it has no visible mesh.</summary>
        public Texture2D Render(GameObject model, TowerCardPreviewSettings settings, int size, bool shadow)
        {
            var root = new GameObject("PreviewRoot");
            GameObject clone = Object.Instantiate(model, root.transform);
            clone.transform.localPosition = Vector3.zero;
            try
            {
                MakeVisualOnly(clone);
                Pose(clone.transform, settings.TurretPath, settings.TurretEuler);
                Pose(clone.transform, settings.GunPath, settings.GunEuler);
                root.transform.rotation = Quaternion.Euler(0f, settings.Yaw, 0f);

                CollectPoints(clone);
                if (_points.Count == 0)
                {
                    return null;
                }

                Frame(settings);
                Texture2D texture = Shoot(size);
                if (shadow)
                {
                    AddContactShadow(texture);
                }

                return texture;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        public void Dispose()
        {
            if (_before != null && _before.Length > 0)
            {
                EditorSceneManager.RestoreSceneManagerSetup(_before);
            }
            else
            {
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            }
        }

        // ------------------------------------------------------------------------------------------------ posing

        /// <summary>Only meshes stay: no script runs, nothing targets, fires, collides or plays sound.</summary>
        private static void MakeVisualOnly(GameObject clone)
        {
            foreach (Transform t in clone.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = Layer;
            }

            foreach (MonoBehaviour behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))
            {
                behaviour.enabled = false;
            }

            foreach (Collider collider in clone.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
            }

            foreach (AudioSource audio in clone.GetComponentsInChildren<AudioSource>(true))
            {
                audio.enabled = false;
            }

            foreach (Renderer renderer in clone.GetComponentsInChildren<Renderer>(true))
            {
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer))
                {
                    renderer.enabled = false; // particles, lines, trails
                }
            }
        }

        private static void Pose(Transform root, string path, Vector3 euler)
        {
            if (string.IsNullOrEmpty(path) || euler == Vector3.zero)
            {
                return;
            }

            Transform pivot = root.Find(path);
            if (pivot == null)
            {
                Debug.LogWarning("[TowerCardPreview] No child '" + path + "' under " + root.name);
                return;
            }

            pivot.localRotation *= Quaternion.Euler(euler);
        }

        private void CollectPoints(GameObject clone)
        {
            _points.Clear();
            foreach (MeshRenderer renderer in clone.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (!renderer.enabled || filter == null || filter.sharedMesh == null)
                {
                    continue;
                }

                AddVertices(filter.sharedMesh, renderer.transform.localToWorldMatrix);
            }

            foreach (SkinnedMeshRenderer skinned in clone.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skinned.enabled || skinned.sharedMesh == null)
                {
                    continue;
                }

                var baked = new Mesh();
                skinned.BakeMesh(baked, true);
                AddVertices(baked, skinned.transform.localToWorldMatrix);
                Object.DestroyImmediate(baked);
            }
        }

        private void AddVertices(Mesh mesh, Matrix4x4 matrix)
        {
            Vector3[] vertices = mesh.vertices;
            int step = Mathf.Max(1, vertices.Length / 6000);
            for (int i = 0; i < vertices.Length; i += step)
            {
                _points.Add(matrix.MultiplyPoint3x4(vertices[i]));
            }
        }

        // ------------------------------------------------------------------------------------------------ framing

        /// <summary>Auto framing on the real silhouette (not the pivot, not the bounds box): the camera keeps its tilt
        /// and moves back / sideways until the projected vertices fill the safe box, centred (+ Offset).</summary>
        private void Frame(TowerCardPreviewSettings settings)
        {
            var bounds = new Bounds(_points[0], Vector3.zero);
            for (int i = 1; i < _points.Count; i++)
            {
                bounds.Encapsulate(_points[i]);
            }

            _camera.fieldOfView = settings.FieldOfView;
            _camera.transform.rotation = Quaternion.Euler(settings.Pitch, 0f, 0f);
            float radius = Mathf.Max(0.01f, bounds.extents.magnitude);
            float distance = radius / Mathf.Sin(settings.FieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 target = bounds.center;
            float scale = Mathf.Clamp(settings.Scale, 0.3f, 1.5f);
            float fillH = FillHeight * scale;
            float fillW = FillWidth * scale;
            var desired = new Vector2(0.5f + settings.Offset.x, 0.5f + settings.Offset.y);

            for (int iteration = 0; iteration < 8; iteration++)
            {
                _camera.transform.position = target - _camera.transform.forward * distance;
                _camera.nearClipPlane = Mathf.Max(0.01f, distance - radius * 2f);
                _camera.farClipPlane = distance + radius * 4f;

                Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
                Vector2 max = new Vector2(float.MinValue, float.MinValue);
                for (int i = 0; i < _points.Count; i++)
                {
                    Vector3 v = _camera.WorldToViewportPoint(_points[i]);
                    min = Vector2.Min(min, v);
                    max = Vector2.Max(max, v);
                }

                Vector2 span = max - min;
                float ratio = Mathf.Max(span.y / fillH, span.x / fillW);
                Vector2 centre = (min + max) * 0.5f;
                float viewHeight = 2f * distance * Mathf.Tan(settings.FieldOfView * 0.5f * Mathf.Deg2Rad);
                target += _camera.transform.right * ((centre.x - desired.x) * viewHeight)
                    + _camera.transform.up * ((centre.y - desired.y) * viewHeight);
                distance *= ratio;
            }

            _camera.transform.position = target - _camera.transform.forward * distance;
        }

        private Texture2D Shoot(int size)
        {
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            _camera.targetTexture = rt;
            _camera.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            _camera.targetTexture = null;
            rt.Release();
            Object.DestroyImmediate(rt);
            return texture;
        }

        // ------------------------------------------------------------------------------------------------ shadow

        /// <summary>A soft navy ellipse (about 22% opacity at its heart) under the lowest row of the silhouette,
        /// composited behind the model.</summary>
        private static void AddContactShadow(Texture2D texture)
        {
            int w = texture.width;
            int h = texture.height;
            Color32[] px = texture.GetPixels32();

            int bottom = -1, top = -1;
            for (int y = 0; y < h && bottom < 0; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (px[y * w + x].a > 128)
                    {
                        bottom = y;
                        break;
                    }
                }
            }

            for (int y = h - 1; y >= 0 && top < 0; y--)
            {
                for (int x = 0; x < w; x++)
                {
                    if (px[y * w + x].a > 128)
                    {
                        top = y;
                        break;
                    }
                }
            }

            if (bottom < 0)
            {
                return;
            }

            // Width of the base: the bottom 12% of the silhouette.
            int band = Mathf.Max(2, (int)((top - bottom) * 0.12f));
            int left = w, right = 0;
            for (int y = bottom; y <= bottom + band && y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (px[y * w + x].a > 128)
                    {
                        left = Mathf.Min(left, x);
                        right = Mathf.Max(right, x);
                    }
                }
            }

            float cx = (left + right) * 0.5f;
            float rx = Mathf.Max(8f, (right - left) * 0.62f);
            float ry = rx * 0.2f;
            float cy = bottom + ry * 0.35f;
            var shade = new Color(0f, 0.03f, 0.12f);
            for (int y = Mathf.Max(0, (int)(cy - ry - 2)); y <= Mathf.Min(h - 1, (int)(cy + ry + 2)); y++)
            {
                for (int x = Mathf.Max(0, (int)(cx - rx - 2)); x <= Mathf.Min(w - 1, (int)(cx + rx + 2)); x++)
                {
                    float dx = (x - cx) / rx;
                    float dy = (y - cy) / ry;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 0.22f * (1f - Mathf.SmoothStep(0.15f, 1f, r));
                    if (a <= 0f)
                    {
                        continue;
                    }

                    Color m = px[y * w + x];
                    float outA = m.a + a * (1f - m.a);
                    Color c = (m * m.a + shade * a * (1f - m.a)) / Mathf.Max(outA, 1e-4f);
                    c.a = outA;
                    px[y * w + x] = c;
                }
            }

            texture.SetPixels32(px);
            texture.Apply();
        }

        private static void Light(string name, Vector3 euler, Color color, float intensity)
        {
            var go = new GameObject(name);
            go.transform.rotation = Quaternion.Euler(euler);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.cullingMask = 1 << Layer;
        }
    }
}
