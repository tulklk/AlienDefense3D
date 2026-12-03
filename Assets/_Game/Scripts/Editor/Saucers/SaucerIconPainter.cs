using System;
using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>Small 3D motif library for the 45 saucer ability icons: each icon is a composition of lit, bevelled
    /// motifs (magnet, shield, bolt, flame, missile, crystal, gear, saucer, tower, reactor...) built with ProcMesh in a
    /// temporary Editor scene, rendered to a transparent texture and framed by SaucerArt. Icon space: x right, y up,
    /// the camera looks along +Z, composition within about +-1.5 units. Meshes live only for the render.</summary>
    public sealed class SaucerIconPainter
    {
        private readonly SaucerKit _kit;
        private readonly Scene _scene;
        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<UnityEngine.Mesh> _meshes = new List<UnityEngine.Mesh>();

        public SaucerIconPainter(SaucerKit kit, Scene scene)
        {
            _kit = kit;
            _scene = scene;
        }

        public void Clear()
        {
            foreach (GameObject go in _objects) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            foreach (UnityEngine.Mesh m in _meshes) if (m != null) UnityEngine.Object.DestroyImmediate(m);
            _objects.Clear();
            _meshes.Clear();
        }

        // ------------------------------------------------------------------ materials

        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b)));
        public Material Paint(Color c) => _kit.Lit("Icon_Paint_" + Hex(c), c, 0.25f, 0.72f, default, false);
        public Material Metal(Color c) => _kit.Lit("Icon_Metal_" + Hex(c), c, 0.9f, 0.78f, default, false);
        public Material Glow(Color c, float intensity = 2.2f) => _kit.Glow("Icon_Glow_" + Hex(c) + "_" + Mathf.RoundToInt(intensity * 10), c * intensity, 0f, 1f);
        public Material Additive(Color c) => _kit.Glow("Icon_Add_" + Hex(c), c * 1.6f, 0f, 1f, true);
        public Material Glass(Color c) => _kit.Glass("Icon_Glass_" + Hex(c), c, c * 1.6f, 0.25f, 0.8f, 0.7f);

        // ------------------------------------------------------------------ core

        public Transform Add(ProcMesh pm, Vector3 pos, Vector3 euler, float scale)
        {
            var go = new GameObject("Motif");
            SceneManager.MoveGameObjectToScene(go, _scene);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
            go.transform.localScale = Vector3.one * scale;
            UnityEngine.Mesh mesh = pm.ToMesh("IconMotif");
            _meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = pm.Materials;
            r.shadowCastingMode = ShadowCastingMode.Off;
            _objects.Add(go);
            return go.transform;
        }

        /// <summary>A 2D outline extruded toward the camera with a bevelled front face. (x, y) = screen.</summary>
        private static void FlatInto(ProcMesh pm, Material mat, IList<Vector2> poly, float depth, float bevel)
        {
            using (pm.At(Vector3.zero, new Vector3(-90f, 0f, 0f))) pm.Extrude(mat, poly, depth, bevel);
        }

        public Transform Flat(IList<Vector2> poly, Material face, Vector3 pos, float rotZ = 0f, float scale = 1f, float depth = 0.22f, Material rim = null)
        {
            ProcMesh pm = new ProcMesh();
            if (rim != null)
            {
                var outline = new List<Vector2>();
                Vector2 c = Vector2.zero;
                foreach (Vector2 p in poly) c += p / poly.Count;
                foreach (Vector2 p in poly) outline.Add(c + (p - c) * 1.12f);
                using (pm.At(new Vector3(0f, 0f, 0.05f))) FlatInto(pm, rim, outline, depth, 0.02f);
            }

            FlatInto(pm, face, poly, depth + 0.04f, 0.06f);
            return Add(pm, pos, new Vector3(0f, 0f, rotZ), scale);
        }

        public static List<Vector2> Polar(int n, Func<float, float> radius, float phase = 0f)
        {
            var list = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                float a = phase + i * Mathf.PI * 2f / n;
                float r = radius(a);
                list.Add(new Vector2(Mathf.Sin(a) * r, Mathf.Cos(a) * r));
            }

            return list;
        }

        // ------------------------------------------------------------------ flat motifs

        public Transform Shield(Vector3 pos, float scale, Color face, Color rim) => Flat(new List<Vector2>
        {
            new Vector2(0f, 1f), new Vector2(0.8f, 0.78f), new Vector2(0.76f, 0.05f), new Vector2(0.5f, -0.55f), new Vector2(0f, -1f),
            new Vector2(-0.5f, -0.55f), new Vector2(-0.76f, 0.05f), new Vector2(-0.8f, 0.78f),
        }, Paint(face), pos, 0f, scale, 0.25f, Metal(rim));

        public Transform Bolt(Vector3 pos, float scale, Color c, float rotZ = 0f) => Flat(new List<Vector2>
        {
            new Vector2(0.18f, 1f), new Vector2(-0.48f, 0.02f), new Vector2(-0.06f, 0.02f), new Vector2(-0.26f, -1f),
            new Vector2(0.5f, 0.12f), new Vector2(0.08f, 0.12f), new Vector2(0.38f, 1f),
        }, Glow(c), pos, rotZ, scale, 0.2f, Metal(new Color(1f, 0.95f, 0.8f)));

        public Transform Flame(Vector3 pos, float scale, Color outer, Color inner)
        {
            var shape = new List<Vector2>();
            for (int i = 0; i < 32; i++)
            {
                float t = i / 32f * Mathf.PI * 2f;
                float x = Mathf.Sin(t) * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 0.5f)), 1.2f) * 0.72f * (1f + 0.08f * Mathf.Sin(5f * t));
                float y = Mathf.Cos(t) * 1f;
                shape.Add(new Vector2(x, y));
            }

            Transform t1 = Flat(shape, Glow(outer, 2f), pos, 0f, scale, 0.2f);
            Flat(shape.ConvertAll(p => new Vector2(p.x * 0.55f, p.y * 0.6f - 0.32f)), Glow(inner, 2.6f), pos + new Vector3(0f, 0f, -0.08f), 0f, scale, 0.2f);
            return t1;
        }

        public Transform Star(Vector3 pos, float scale, Color c, int points = 5, float inner = 0.45f, Material rim = null) =>
            Flat(Polar(points * 2, a => Mathf.RoundToInt(a / (Mathf.PI / points)) % 2 == 0 ? 1f : inner), Glow(c, 1.8f), pos, 0f, scale, 0.18f, rim);

        public Transform Burst(Vector3 pos, float scale, Color c) => Flat(Polar(24, a => Mathf.RoundToInt(a / (Mathf.PI / 12f)) % 2 == 0 ? 1f : 0.55f), Additive(c), pos, 0f, scale, 0.05f);

        public Transform Chevrons(Vector3 pos, float scale, Color c, int count = 3, float rotZ = 0f)
        {
            var chev = new List<Vector2> { new Vector2(-0.35f, 0.5f), new Vector2(-0.05f, 0.5f), new Vector2(0.35f, 0f), new Vector2(-0.05f, -0.5f), new Vector2(-0.35f, -0.5f), new Vector2(0.05f, 0f) };
            Transform first = null;
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, 0f, rotZ) * new Vector3((i - (count - 1) * 0.5f) * 0.42f, 0f, 0f) * scale;
                Transform t = Flat(chev, Glow(c, 1.6f + i * 0.3f), pos + offset, rotZ, scale * (0.8f + 0.1f * i), 0.15f);
                if (first == null) first = t;
            }

            return first;
        }

        public Transform Plus(Vector3 pos, float scale, Color c)
        {
            const float w = 0.3f, l = 0.9f;
            return Flat(new List<Vector2>
            {
                new Vector2(-w, l), new Vector2(w, l), new Vector2(w, w), new Vector2(l, w), new Vector2(l, -w), new Vector2(w, -w),
                new Vector2(w, -l), new Vector2(-w, -l), new Vector2(-w, -w), new Vector2(-l, -w), new Vector2(-l, w), new Vector2(-w, w),
            }, Paint(c), pos, 0f, scale, 0.22f, Metal(Color.white));
        }

        public Transform Wing(Vector3 pos, float scale, Color c, bool mirror = false)
        {
            var feather = new List<Vector2>();
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f;
                feather.Add(new Vector2(t * 1.6f - 0.4f, 0.25f + Mathf.Sin(t * Mathf.PI) * 0.55f - t * 0.2f));
            }

            for (int i = 4; i >= 0; i--)
            {
                float x = -0.4f + i * 0.4f;
                feather.Add(new Vector2(x + 0.15f, -0.2f - (i % 2) * 0.12f));
                feather.Add(new Vector2(x, 0.02f));
            }

            if (mirror) feather = feather.ConvertAll(p => new Vector2(-p.x, p.y));
            if (mirror) feather.Reverse();
            return Flat(feather, Paint(c), pos, 0f, scale, 0.12f, Metal(new Color(1f, 0.82f, 0.4f)));
        }

        public void Flower(Vector3 pos, float scale, Color petal, Color core, int petals = 8)
        {
            var leaf = Polar(16, a => 1f).ConvertAll(p => new Vector2(p.x * 0.32f, p.y * 0.62f + 0.62f));
            for (int i = 0; i < petals; i++) Flat(leaf, Paint(petal), pos + new Vector3(0f, 0f, 0.04f), i * 360f / petals, scale, 0.12f, Glow(core, 1.4f));
            Orb(pos + new Vector3(0f, 0f, -0.15f), 0.36f * scale, core);
        }

        public void Snowflake(Vector3 pos, float scale, Color c)
        {
            ProcMesh pm = new ProcMesh();
            Material m = Glow(c, 1.6f);
            for (int i = 0; i < 6; i++)
            {
                using (pm.At(Vector3.zero, new Vector3(0f, 0f, i * 60f)))
                {
                    using (pm.At(new Vector3(0f, 0.5f, 0f))) pm.BevelBox(m, new Vector3(0.14f, 1f, 0.14f), 0.04f);
                    foreach (float s in new[] { -1f, 1f })
                        using (pm.At(new Vector3(s * 0.13f, 0.68f, 0f), new Vector3(0f, 0f, s * 45f))) pm.BevelBox(m, new Vector3(0.1f, 0.36f, 0.1f), 0.03f);
                }
            }

            Add(pm, pos, Vector3.zero, scale);
        }

        // ------------------------------------------------------------------ solid motifs

        public Transform Orb(Vector3 pos, float radius, Color c, float intensity = 2f)
        {
            ProcMesh pm = new ProcMesh();
            pm.Sphere(Glow(c, intensity), 1f, 24, 16);
            return Add(pm, pos, Vector3.zero, radius);
        }

        public void Dots(Vector3 center, float spread, int count, float size, Color c, int seed)
        {
            var rnd = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, r = spread * (0.4f + 0.6f * (float)rnd.NextDouble());
                Orb(center + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -0.2f), size * (0.6f + 0.6f * (float)rnd.NextDouble()), c, 2.4f);
            }
        }

        public Transform Ring(Vector3 pos, Vector3 euler, float radius, float tube, Color c, bool glow = true)
        {
            ProcMesh pm = new ProcMesh();
            pm.Torus(glow ? Glow(c, 1.8f) : Metal(c), radius, tube, 48, 10);
            return Add(pm, pos, euler, 1f);
        }

        public Transform Magnet(Vector3 pos, float scale, float rotZ = 0f)
        {
            ProcMesh pm = new ProcMesh();
            var arc = new List<Vector3>();
            for (int i = 0; i <= 16; i++)
            {
                float a = Mathf.PI * i / 16f;
                arc.Add(new Vector3(Mathf.Cos(a) * 0.55f, -Mathf.Sin(a) * 0.55f, 0f));
            }

            pm.Tube(Paint(new Color(0.9f, 0.15f, 0.15f)), arc, 0.2f, 14);
            foreach (float s in new[] { -1f, 1f })
                using (pm.At(new Vector3(s * 0.55f, 0.18f, 0f))) pm.BevelBox(Metal(new Color(0.85f, 0.88f, 0.92f)), new Vector3(0.42f, 0.36f, 0.42f), 0.05f);
            return Add(pm, pos, new Vector3(0f, 0f, rotZ), scale);
        }

        public Transform Missile(Vector3 pos, float scale, float rotZ, Color body, Color tip)
        {
            ProcMesh pm = new ProcMesh();
            using (pm.At(new Vector3(0f, -0.7f, 0f))) pm.Cylinder(Paint(body), 0.2f, 0.2f, 1.1f, 16);
            using (pm.At(new Vector3(0f, 0.4f, 0f))) pm.Cylinder(Paint(tip), 0.2f, 0.01f, 0.45f, 16);
            using (pm.At(new Vector3(0f, -0.72f, 0f))) pm.Cylinder(Glow(new Color(1f, 0.6f, 0.2f), 2.6f), 0.14f, 0.04f, -0.3f, 12);
            for (int i = 0; i < 3; i++)
                using (pm.At(Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0.24f, -0.55f, 0f), new Vector3(0f, -i * 120f, 0f))) pm.BevelBox(Metal(Color.white), new Vector3(0.22f, 0.32f, 0.04f), 0.015f);
            return Add(pm, pos, new Vector3(0f, 0f, rotZ), scale);
        }

        public Transform Crystal(Vector3 pos, float scale, Color c, float rotZ = 0f)
        {
            ProcMesh pm = new ProcMesh();
            pm.Crystal(Glass(c), 0.45f, 1f, 0.55f, 6, 0.3f);
            pm.Crystal(Glow(c, 1.3f), 0.22f, 0.65f, 0.3f, 6);
            return Add(pm, pos, new Vector3(-12f, 20f, rotZ), scale);
        }

        public Transform Gear(Vector3 pos, float scale, Color c)
        {
            ProcMesh pm = new ProcMesh();
            using (pm.At(new Vector3(0f, -0.12f, 0f))) pm.Gear(Metal(c), 0.9f, 0.24f, 10, 0.22f, 0.3f, Paint(new Color(0.2f, 0.22f, 0.28f)));
            return Add(pm, pos, new Vector3(-90f, 0f, 0f), scale);
        }

        public Transform Saucer(Vector3 pos, float scale, Color hull, Color dome, float tiltX = 18f)
        {
            ProcMesh pm = new ProcMesh();
            pm.Lathe(Metal(hull), new[] { new Vector2(0.01f, -0.18f), new Vector2(0.45f, -0.16f), new Vector2(1f, 0f), new Vector2(0.95f, 0.08f), new Vector2(0.45f, 0.16f), new Vector2(0.01f, 0.18f) }, 36);
            using (pm.At(new Vector3(0f, 0.15f, 0f))) pm.Lathe(Glass(dome), new[] { new Vector2(0.42f, 0f), new Vector2(0.38f, 0.2f), new Vector2(0.24f, 0.36f), new Vector2(0.01f, 0.42f) }, 28);
            using (pm.At(new Vector3(0f, 0.3f, 0f))) pm.Sphere(Paint(new Color(0.45f, 0.9f, 0.35f)), 0.16f, 12, 8);
            using (pm.At(new Vector3(0f, 0.02f, 0f))) pm.Torus(Glow(new Color(0.3f, 1f, 0.5f), 1.8f), 0.98f, 0.035f, 40, 6);
            return Add(pm, pos, new Vector3(tiltX, 0f, 0f), scale);
        }

        public Transform Beam(Vector3 pos, float scale)
        {
            ProcMesh pm = new ProcMesh();
            pm.Cylinder(Additive(new Color(0.3f, 1f, 0.45f)), 0.55f, 0.18f, 1.2f, 24, true, false, false);
            return Add(pm, pos, Vector3.zero, scale);
        }

        public Transform Tower(Vector3 pos, float scale, Color accent)
        {
            ProcMesh pm = new ProcMesh();
            pm.Cylinder(Metal(new Color(0.55f, 0.6f, 0.68f)), 0.55f, 0.45f, 0.35f, 8, false);
            using (pm.At(new Vector3(0f, 0.35f, 0f))) pm.Cylinder(Paint(accent), 0.35f, 0.3f, 0.5f, 16);
            using (pm.At(new Vector3(0f, 0.95f, 0f))) pm.Sphere(Paint(accent * 0.9f), 0.36f, 18, 12);
            using (pm.At(new Vector3(0.25f, 0.98f, -0.25f), new Vector3(-60f, 0f, -45f))) pm.Cylinder(Metal(new Color(0.3f, 0.32f, 0.38f)), 0.09f, 0.08f, 0.55f, 10);
            using (pm.At(new Vector3(0f, 0.5f, -0.34f))) pm.Sphere(Glow(accent, 2.2f), 0.08f, 10, 8);
            return Add(pm, pos, new Vector3(-10f, 25f, 0f), scale);
        }

        public Transform RoboArm(Vector3 pos, float scale)
        {
            ProcMesh pm = new ProcMesh();
            Material y = Paint(new Color(1f, 0.78f, 0.12f)), s = Metal(new Color(0.75f, 0.78f, 0.82f)), d = Paint(new Color(0.15f, 0.16f, 0.2f));
            pm.Cylinder(d, 0.4f, 0.35f, 0.2f, 16);
            pm.Tube(y, new[] { new Vector3(0f, 0.2f, 0f), new Vector3(-0.2f, 0.9f, 0f) }, 0.12f, 10);
            using (pm.At(new Vector3(-0.2f, 0.9f, 0f))) pm.Sphere(s, 0.17f, 12, 8);
            pm.Tube(y, new[] { new Vector3(-0.2f, 0.9f, 0f), new Vector3(0.45f, 1.15f, 0f) }, 0.1f, 10);
            using (pm.At(new Vector3(0.45f, 1.15f, 0f))) pm.Sphere(s, 0.13f, 12, 8);
            pm.Tube(s, new[] { new Vector3(0.45f, 1.15f, 0f), new Vector3(0.72f, 1.05f, 0.08f), new Vector3(0.82f, 0.88f, 0.05f) }, 0.04f, 6);
            pm.Tube(s, new[] { new Vector3(0.45f, 1.15f, 0f), new Vector3(0.75f, 1.25f, -0.06f), new Vector3(0.9f, 1.12f, -0.05f) }, 0.04f, 6);
            return Add(pm, pos, new Vector3(0f, 0f, 0f), scale);
        }

        public Transform Reactor(Vector3 pos, float scale, Color liquid)
        {
            ProcMesh pm = new ProcMesh();
            Material dark = Paint(new Color(0.16f, 0.14f, 0.22f));
            pm.Cylinder(dark, 0.5f, 0.5f, 0.2f, 20);
            using (pm.At(new Vector3(0f, 1.2f, 0f))) pm.Cylinder(dark, 0.5f, 0.42f, 0.2f, 20);
            using (pm.At(new Vector3(0f, 0.2f, 0f))) pm.Cylinder(Glow(liquid, 1.8f), 0.3f, 0.3f, 0.85f, 20);
            using (pm.At(new Vector3(0f, 0.2f, 0f))) pm.Cylinder(Glass(Color.Lerp(liquid, Color.white, 0.5f)), 0.42f, 0.42f, 1f, 24, true, false, false);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.4f;
                pm.Tube(Metal(new Color(0.7f, 0.72f, 0.78f)), new[] { new Vector3(Mathf.Cos(a) * 0.46f, 0.2f, Mathf.Sin(a) * 0.46f), new Vector3(Mathf.Cos(a) * 0.46f, 1.2f, Mathf.Sin(a) * 0.46f) }, 0.04f, 6);
            }

            return Add(pm, pos, new Vector3(-12f, 20f, 0f), scale);
        }

        public Transform Crosshair(Vector3 pos, float scale, Color c)
        {
            ProcMesh pm = new ProcMesh();
            Material m = Glow(c, 1.8f);
            using (pm.At(Vector3.zero, new Vector3(-90f, 0f, 0f))) pm.Torus(m, 0.8f, 0.07f, 40, 8);
            for (int i = 0; i < 4; i++)
                using (pm.At(Quaternion.Euler(0f, 0f, i * 90f) * new Vector3(0f, 0.85f, 0f), new Vector3(0f, 0f, i * 90f))) pm.BevelBox(m, new Vector3(0.1f, 0.42f, 0.1f), 0.03f);
            using (pm.At(Vector3.zero)) pm.Sphere(m, 0.1f, 10, 8);
            return Add(pm, pos, Vector3.zero, scale);
        }

        public Transform Coin(Vector3 pos, float scale, Color c)
        {
            ProcMesh pm = new ProcMesh();
            pm.Cylinder(Metal(c), 0.8f, 0.8f, 0.18f, 32);
            using (pm.At(new Vector3(0f, 0.18f, 0f))) pm.Torus(Metal(c * 0.85f), 0.68f, 0.05f, 32, 8);
            Transform t = Add(pm, pos, new Vector3(-70f, 0f, 0f), scale);
            Star(pos + new Vector3(0f, 0f, -0.2f * scale), scale * 0.42f, new Color(1f, 0.95f, 0.6f));
            return t;
        }

        public Transform Base(Vector3 pos, float scale, Color accent)
        {
            ProcMesh pm = new ProcMesh();
            pm.Cylinder(Metal(new Color(0.6f, 0.64f, 0.72f)), 1f, 0.95f, 0.22f, 8, false);
            using (pm.At(new Vector3(0f, 0.22f, 0f))) pm.Lathe(Paint(new Color(0.82f, 0.86f, 0.92f)), new[] { new Vector2(0.7f, 0f), new Vector2(0.62f, 0.3f), new Vector2(0.4f, 0.55f), new Vector2(0.01f, 0.65f) }, 28);
            using (pm.At(new Vector3(0f, 0.85f, 0f))) pm.Cylinder(Metal(Color.white), 0.04f, 0.03f, 0.4f, 6);
            using (pm.At(new Vector3(0f, 1.27f, 0f))) pm.Sphere(Glow(accent, 2.4f), 0.09f, 10, 8);
            using (pm.At(new Vector3(0f, 0.3f, 0f))) pm.Torus(Glow(accent, 1.8f), 0.68f, 0.035f, 36, 6);
            return Add(pm, pos, new Vector3(-14f, 0f, 0f), scale);
        }

        public Transform Clock(Vector3 pos, float scale, Color c)
        {
            ProcMesh pm = new ProcMesh();
            using (pm.At(Vector3.zero, new Vector3(-90f, 0f, 0f)))
            {
                pm.Cylinder(Paint(new Color(0.12f, 0.16f, 0.28f)), 0.75f, 0.75f, 0.1f, 32);
                pm.Torus(Metal(c), 0.78f, 0.09f, 36, 8);
            }

            using (pm.At(new Vector3(0f, 0.25f, -0.12f))) pm.BevelBox(Glow(c, 2f), new Vector3(0.08f, 0.5f, 0.06f), 0.02f);
            using (pm.At(new Vector3(0.18f, 0f, -0.12f), new Vector3(0f, 0f, -90f))) pm.BevelBox(Glow(c, 2f), new Vector3(0.07f, 0.36f, 0.06f), 0.02f);
            return Add(pm, pos, Vector3.zero, scale);
        }

        public Transform Pumpkin(Vector3 pos, float scale)
        {
            ProcMesh pm = new ProcMesh();
            var profile = new List<Vector2>();
            for (int i = 0; i <= 12; i++)
            {
                float t = -Mathf.PI * 0.5f + Mathf.PI * i / 12f;
                profile.Add(new Vector2(Mathf.Max(0.01f, Mathf.Cos(t) * 0.8f), Mathf.Sin(t) * 0.62f));
            }

            pm.Lathe(Paint(new Color(1f, 0.48f, 0.06f)), profile.ToArray(), 40, a => 1f + 0.07f * Mathf.Pow(Mathf.Abs(Mathf.Cos(5f * a)), 0.6f));
            pm.Tube(Paint(new Color(0.3f, 0.6f, 0.18f)), ProcMesh.Bezier(new Vector3(0f, 0.55f, 0f), new Vector3(0f, 0.8f, 0f), new Vector3(0.15f, 0.9f, 0f), new Vector3(0.3f, 0.82f, 0f), 8), 0.07f, 8, true, 0.04f);
            Transform t1 = Add(pm, pos, new Vector3(-8f, 0f, 0f), scale);
            Material face = Glow(new Color(1f, 0.8f, 0.2f), 2.6f);
            foreach (float s in new[] { -1f, 1f })
                Flat(new List<Vector2> { new Vector2(-0.12f, 0.1f), new Vector2(0.12f, 0.1f), new Vector2(0f, -0.1f) }, face, pos + new Vector3(s * 0.28f * scale, 0.12f * scale, -0.78f * scale), 0f, scale, 0.05f);
            Flat(new List<Vector2> { new Vector2(-0.4f, 0.05f), new Vector2(-0.2f, -0.02f), new Vector2(0f, 0.05f), new Vector2(0.2f, -0.02f), new Vector2(0.4f, 0.05f), new Vector2(0.25f, -0.2f), new Vector2(-0.25f, -0.2f) },
                face, pos + new Vector3(0f, -0.2f * scale, -0.78f * scale), 0f, scale, 0.05f);
            return t1;
        }

        public Transform Vortex(Vector3 pos, float scale, Color c)
        {
            ProcMesh pm = new ProcMesh();
            var path = new List<Vector3>();
            for (int i = 0; i <= 60; i++)
            {
                float t = i / 60f, a = t * Mathf.PI * 5f, r = 0.1f + t * 0.85f;
                path.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, t * 0.3f));
            }

            pm.Tube(Glow(c, 1.8f), path, 0.07f, 6, true, 0.02f);
            return Add(pm, pos, Vector3.zero, scale);
        }

        /// <summary>Jagged lightning tube through the given screen points.</summary>
        public Transform Arc(IList<Vector3> points, Color c, float radius = 0.06f, int seed = 1)
        {
            ProcMesh pm = new ProcMesh();
            var rnd = new System.Random(seed);
            var path = new List<Vector3>();
            for (int i = 0; i < points.Count - 1; i++)
            {
                for (int k = 0; k < 4; k++)
                {
                    Vector3 p = Vector3.Lerp(points[i], points[i + 1], k / 4f);
                    if (k > 0) p += new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f, 0f) * 0.25f;
                    path.Add(p);
                }
            }

            path.Add(points[points.Count - 1]);
            pm.Tube(Glow(c, 2.4f), path, radius, 6);
            return Add(pm, Vector3.zero, Vector3.zero, 1f);
        }

        public Transform Zombie(Vector3 pos, float scale)
        {
            ProcMesh pm = new ProcMesh();
            pm.Sphere(Paint(new Color(0.48f, 0.72f, 0.36f)), 0.6f, 20, 14);
            foreach (float s in new[] { -1f, 1f })
                using (pm.At(new Vector3(s * 0.22f, 0.08f, -0.5f))) pm.Sphere(Paint(new Color(0.95f, 0.35f, 0.25f)), 0.12f, 10, 8);
            using (pm.At(new Vector3(0f, -0.25f, -0.48f))) pm.BevelBox(Paint(new Color(0.15f, 0.12f, 0.12f)), new Vector3(0.36f, 0.08f, 0.06f), 0.02f);
            return Add(pm, pos, Vector3.zero, scale);
        }

        public Transform Pad(Vector3 pos, float scale, Color glow)
        {
            ProcMesh pm = new ProcMesh();
            pm.NGon(Metal(new Color(0.5f, 0.55f, 0.62f)), 1f, 0.2f, 6, 0.06f);
            using (pm.At(new Vector3(0f, 0.21f, 0f))) pm.Torus(Glow(glow, 2f), 0.7f, 0.04f, 6, 4);
            return Add(pm, pos, new Vector3(-62f, 0f, 0f), scale);
        }

        public Transform SpeedLines(Vector3 pos, float scale, Color c, int count = 4)
        {
            ProcMesh pm = new ProcMesh();
            for (int i = 0; i < count; i++)
                using (pm.At(new Vector3(-0.15f * (i % 2), (i - (count - 1) * 0.5f) * 0.28f, 0f))) pm.BevelBox(Glow(c, 1.6f), new Vector3(0.9f - 0.15f * (i % 2), 0.07f, 0.07f), 0.03f);
            return Add(pm, pos, Vector3.zero, scale);
        }
    }
}
