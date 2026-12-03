using System;
using System.Collections.Generic;
using System.IO;
using AlienDefense.Meta.Saucers;
using AlienDefense.UI;
using AlienDefense.Vfx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>AlienDefense/Setup/56. Build Saucer Takeoff FX + Joysticks. Visual only. Builds, per non-default saucer:
    /// - the level-start takeoff extras (TakeoffFx prefab on SaucerBeamProfile; UFOTakeoffVFX recolours the authored
    ///   takeoff from the beam colours at runtime). Rare = pad motes + lift spiral; Epic = + elemental burst;
    ///   Legendary = + pad seal + rim shockwave; Mythic = + light pillar + star burst + second seal;
    /// - the movement joystick skin (SaucerJoystickSkin): procedural base + knob sprites in the saucer's colours with
    ///   its icon on the knob; Rare = + rotating ring; Epic = + halo; Legendary = + rune ring + 2 orbiting sparks;
    ///   Mythic = + 3 sparks + knob light sweep;
    /// - review sheets. Galactic Scout keeps the authored green takeoff and joystick. Idempotent; refuses in Play mode.
    /// Run after 54 (it reads the beam colours, seals and rims); menu 54 also calls TakeoffFx itself.</summary>
    public static class SaucerTakeoffJoystickBuilder
    {
        public const string TakeoffDir = "Assets/_Game/Prefabs/Player/Saucers/TakeoffFx";
        public const string JoystickDir = "Assets/_Game/Art/UI/Joystick/Saucers";
        private const string GlowTemplate = "Assets/_Game/Art/VFX/BaseDamage/Materials/M_BD_Glow.mat";

        [MenuItem("AlienDefense/Setup/56. Build Saucer Takeoff FX + Joysticks")]
        private static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[SaucerTakeoffJoystick] exit Play mode first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Build());
        }

        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORT: exit Play mode first";
            var catalog = AssetDatabase.LoadAssetAtPath<SaucerCatalog>(SaucerBuilder.CatalogPath);
            if (catalog == null || catalog.Count != 15) return "ABORT: run menu 51 first";
            Directory.CreateDirectory(TakeoffDir);
            Directory.CreateDirectory(JoystickDir);
            var report = new List<string>();
            Shared shared = SharedSprites();
            for (int i = 0; i < catalog.Count; i++)
            {
                SaucerDefinition def = catalog.Saucers[i];
                if (def.Beam != null && def.Beam.Enabled)
                {
                    def.Beam.TakeoffFx = TakeoffFx(i, def, def.Beam);
                }

                SaucerJoystickSkin skin = Joystick(i, def, shared);
                def.EditorSetJoystick(skin);
                EditorUtility.SetDirty(def);
                report.Add(def.Id + " " + def.DisplayName + " (" + def.Rarity + "): " + (skin.Enabled
                    ? "takeoff " + (def.Beam.TakeoffFx != null ? CountSystems(def.Beam.TakeoffFx) + " extra systems" : "recoloured") +
                      ", joystick" + (skin.Ring != null ? " +ring" : "") + (skin.Halo != null ? " +halo" : "") +
                      (skin.Runes != null ? " +runes" : "") + (skin.Orbiters > 0 ? " +" + skin.Orbiters + " sparks" : "") + (skin.Sweep != null ? " +sweep" : "")
                    : "authored green takeoff + joystick"));
            }

            AssetDatabase.SaveAssets();
            report.Add(CaptureJoysticks(catalog));
            report.Add(CaptureTakeoffs(catalog));
            return "[SaucerTakeoffJoystick]\n  " + string.Join("\n  ", report);
        }

        private static int CountSystems(GameObject fx) => fx.GetComponentsInChildren<ParticleSystem>(true).Length;

        // ================================================================== takeoff FX

        private static Material BeamMat(string name)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(SaucerBeamBuilder.BeamDir + "/M_Beam_" + name + ".mat");
            return m != null ? m : AssetDatabase.LoadAssetAtPath<Material>(SaucerBeamBuilder.BeamDir + "/M_Beam_Mote.mat");
        }

        private struct Fx
        {
            public string Name;
            public Material Mat;
            public Color A, B;
            public int Burst;
            public float Rate, Duration, Delay, Life, SizeMin, SizeMax, SpeedMin, SpeedMax, Radius, Thickness, Rise, Orbit, Radial, Spin;
            public ParticleSystemRenderMode Mode;
            public Vector3 Size3D;
            public float Lift;
            public bool Grow;
            public int Max;
        }

        /// <summary>The saucer's takeoff extras (null for Common / the default saucer). Units are metres on the
        /// landing pad: the authored pad ring is ~2 m in radius, the shockwave ~3 m.</summary>
        public static GameObject TakeoffFx(int i, SaucerDefinition def, SaucerBeamProfile p)
        {
            if (p == null || !p.Enabled || def.Rarity < SaucerRarity.Rare) return null;
            Color ring = new Color(p.Ring.r, p.Ring.g, p.Ring.b, 1f);
            Color ripple = new Color(p.Ripple.r, p.Ripple.g, p.Ripple.b, 1f);
            Color light = Color.Lerp(ring, Color.white, 0.5f);
            Material mote = BeamMat("Mote");
            Material streak = BeamMat("Streak");
            var list = new List<Fx>
            {
                new Fx { Name = "Startup_PadMotes", Mat = mote, A = ring, B = light, Rate = 14f, Duration = 1.6f, Life = 1.2f, SizeMin = 0.12f, SizeMax = 0.22f,
                    Radius = 2.1f, Thickness = 0f, Rise = 0.8f, Orbit = 1.2f, Max = 20 },
                new Fx { Name = "LiftSpiral", Mat = streak, A = light, B = ripple, Burst = 16, Duration = 0.5f, Life = 0.9f, SizeMin = 0.16f, SizeMax = 0.28f,
                    Radius = 1.6f, Thickness = 0f, Rise = 6f, Orbit = 3f, Radial = -0.6f, Max = 16 },
            };

            if (def.Rarity >= SaucerRarity.Epic)
            {
                Material theme = ThemeMaterial(p) ?? mote;
                list.Add(new Fx { Name = "LiftElement", Mat = theme, A = Color.Lerp(ring, Color.white, 0.2f), B = ripple, Burst = 14, Duration = 0.5f, Delay = 0.05f,
                    Life = 1.2f, SizeMin = 0.25f, SizeMax = 0.45f, Radius = 1.2f, Thickness = 1f, Rise = 5f, Radial = 2f, Spin = 120f, Max = 14 });
            }

            if (def.Rarity >= SaucerRarity.Legendary)
            {
                if (p.Seal != null)
                {
                    list.Add(new Fx { Name = "Startup_Seal", Mat = p.Seal, A = Color.white, B = Color.white, Burst = 1, Duration = 0.3f, Life = 2.2f,
                        SizeMin = 5.2f, SizeMax = 5.2f, Mode = ParticleSystemRenderMode.HorizontalBillboard, Spin = 50f, Grow = true, Lift = 0.06f, Max = 1 });
                }

                if (p.Rim != null)
                {
                    list.Add(new Fx { Name = "LiftRimWave", Mat = p.Rim, A = Color.white, B = Color.white, Burst = 1, Duration = 0.3f, Delay = 0.1f, Life = 0.8f,
                        SizeMin = 3f, SizeMax = 3f, Mode = ParticleSystemRenderMode.HorizontalBillboard, Spin = -90f, Lift = 0.08f, Max = 1 });
                }
            }

            if (def.Rarity >= SaucerRarity.Mythic)
            {
                list.Add(new Fx { Name = "LiftPillar", Mat = streak, A = light, B = light, Burst = 1, Duration = 0.3f, Life = 1.1f,
                    Mode = ParticleSystemRenderMode.VerticalBillboard, Size3D = new Vector3(1.8f, 11f, 1f), Lift = 4.5f, Max = 1 });
                list.Add(new Fx { Name = "LiftStarburst", Mat = BeamMat("Star4"), A = Color.white, B = Color.Lerp(ripple, Color.white, 0.3f), Burst = 18, Duration = 0.4f,
                    Life = 0.9f, SizeMin = 0.2f, SizeMax = 0.38f, SpeedMin = 4f, SpeedMax = 8f, Radius = 0.6f, Thickness = 1f, Rise = 2f, Spin = 200f, Max = 18 });
                if (p.SealInner != null)
                {
                    list.Add(new Fx { Name = "Startup_SealInner", Mat = p.SealInner, A = Color.white, B = Color.white, Burst = 1, Duration = 0.3f, Delay = 0.15f,
                        Life = 2f, SizeMin = 3.1f, SizeMax = 3.1f, Mode = ParticleSystemRenderMode.HorizontalBillboard, Spin = -80f, Grow = true, Lift = 0.1f, Max = 1 });
                }
            }

            string name = "TakeoffFx_" + (i + 1).ToString("00") + "_" + def.DisplayName.Replace(" ", "");
            var root = new GameObject(name);
            try
            {
                foreach (Fx fx in list) AddSystem(root.transform, fx);
                return PrefabUtility.SaveAsPrefabAsset(root, TakeoffDir + "/" + name + ".prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Material ThemeMaterial(SaucerBeamProfile p)
        {
            if (p.ThemeFx == null) return null;
            foreach (ParticleSystemRenderer r in p.ThemeFx.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (r.sharedMaterial != null) return r.sharedMaterial;
            }

            return null;
        }

        private static void AddSystem(Transform parent, Fx f)
        {
            var go = new GameObject(f.Name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = Mathf.Max(0.1f, f.Duration);
            main.startDelay = f.Delay;
            main.startLifetime = new ParticleSystem.MinMaxCurve(f.Life * 0.85f, f.Life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(f.SpeedMin, f.SpeedMax);
            if (f.Size3D != Vector3.zero)
            {
                main.startSize3D = true;
                main.startSizeX = f.Size3D.x;
                main.startSizeY = f.Size3D.y;
                main.startSizeZ = f.Size3D.z;
            }
            else
            {
                main.startSize = new ParticleSystem.MinMaxCurve(f.SizeMin, f.SizeMax);
            }

            main.startColor = new ParticleSystem.MinMaxGradient(f.A, f.B);
            main.startRotation = f.Mode == ParticleSystemRenderMode.VerticalBillboard ? 0f : new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = f.Max;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = f.Rate;
            emission.SetBursts(f.Burst > 0 ? new[] { new ParticleSystem.Burst(0f, (short)f.Burst) } : Array.Empty<ParticleSystem.Burst>());

            ParticleSystem.ShapeModule shape = ps.shape;
            if (f.Radius > 0f)
            {
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.rotation = new Vector3(90f, 0f, 0f);
                shape.radius = f.Radius;
                shape.radiusThickness = f.Thickness;
                shape.position = new Vector3(0f, f.Lift, 0f);
            }
            else
            {
                shape.enabled = f.Lift != 0f;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.001f;
                shape.position = new Vector3(0f, f.Lift, 0f);
            }

            if (f.Rise != 0f || f.Orbit != 0f || f.Radial != 0f)
            {
                ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.y = new ParticleSystem.MinMaxCurve(f.Rise * 0.8f, f.Rise * 1.15f);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(f.Orbit, f.Orbit * 1.2f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.radial = new ParticleSystem.MinMaxCurve(f.Radial, f.Radial * 1.2f);
            }

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.8f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = f.Grow
                ? new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.25f, 1f), new Keyframe(1f, 1.08f)))
                : f.Mode == ParticleSystemRenderMode.HorizontalBillboard && f.Burst == 1
                    ? new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 3f)) // expanding wave
                    : new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.4f));

            if (f.Spin != 0f)
            {
                ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(f.Spin * Mathf.Deg2Rad * 0.8f, f.Spin * Mathf.Deg2Rad);
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = f.Mat;
            r.renderMode = f.Mode;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.maxParticleSize = f.Mode == ParticleSystemRenderMode.Billboard ? 0.2f : 5f;
            if (f.Mode == ParticleSystemRenderMode.Billboard && f.Mat != null && f.Mat.name.Contains("Streak"))
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.12f;
                r.lengthScale = 1.6f;
            }
        }

        // ================================================================== joystick sprites

        private sealed class Shared
        {
            public Sprite[] Rings = new Sprite[3];
            public Sprite Halo, RunesA, RunesB, Spark, Sweep;
        }

        private static float S(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }
        private static float Band(float r, float r0, float w, float aa) => S(r0 - w - aa, r0 - w, r) * (1f - S(r0 + w, r0 + w + aa, r));
        private static float Ang01(float u, float v) => Mathf.Repeat(Mathf.Atan2(v, u) / (Mathf.PI * 2f), 1f);

        private static Sprite Save(string name, int n, Func<float, float, Color> pixel, int androidMax)
        {
            string path = JoystickDir + "/" + name + ".png";
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                Color c = pixel(u, v);
                c.r = Mathf.Clamp01(c.r);
                c.g = Mathf.Clamp01(c.g);
                c.b = Mathf.Clamp01(c.b);
                c.a = Mathf.Clamp01(c.a);
                px[x + y * n] = c;
            }

            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.SetPixels(px);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = n;
            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = androidMax;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Color Over(Color dst, Color src)
        {
            float a = src.a + dst.a * (1f - src.a);
            if (a <= 0.0001f) return new Color(0f, 0f, 0f, 0f);
            Color c = (src * src.a + dst * dst.a * (1f - src.a)) / a;
            c.a = a;
            return c;
        }

        private static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

        private static Shared SharedSprites()
        {
            var s = new Shared();
            for (int style = 0; style < 3; style++)
            {
                int st = style;
                s.Rings[style] = Save("JS_Ring" + style, 512, (u, v) =>
                {
                    float r = Mathf.Sqrt(u * u + v * v), t = Ang01(u, v), aa = 0.008f;
                    float a = 0f;
                    int dashes = st == 0 ? 24 : st == 1 ? 32 : 40;
                    float duty = Mathf.Repeat(t * dashes, 1f) < 0.55f ? 1f : 0f;
                    a += Band(r, 0.9f, 0.016f, aa) * duty;
                    a += Band(r, 0.855f, 0.004f, aa) * 0.6f;
                    if (st >= 1) a += (Mathf.Repeat(t * 12f, 1f) < 0.06f ? 1f : 0f) * Band(r, 0.955f, 0.022f, aa);
                    if (st >= 2)
                    {
                        float along = Mathf.Abs(Mathf.Repeat(t * 8f + 0.5f, 1f) - 0.5f) * (Mathf.PI * 2f * r / 8f);
                        a += Mathf.Clamp01((1f - (along / 0.03f + Mathf.Abs(r - 0.8f) / 0.035f)) * 5f);
                        a += Band(r, 0.8f, 0.003f, aa) * 0.5f;
                    }

                    return new Color(1f, 1f, 1f, Mathf.Clamp01(a) * (r < 0.995f ? 1f : 0f));
                }, 512);
            }

            s.Halo = Save("JS_Halo", 256, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Exp(-Mathf.Pow((r - 0.74f) / 0.12f, 2f)) * 0.9f + Mathf.Exp(-Mathf.Pow((r - 0.74f) / 0.035f, 2f)) * 0.4f;
                return new Color(1f, 1f, 1f, a * (1f - S(0.94f, 1f, r)));
            }, 256);

            Func<int, Func<float, float, Color>> runes = seed => (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v), t = Ang01(u, v), aa = 0.008f;
                float a = Band(r, 0.94f, 0.006f, aa) + Band(r, 0.72f, 0.005f, aa) * 0.8f;
                int glyphs = 12;
                float cell = t * glyphs;
                int index = Mathf.FloorToInt(cell);
                float local = cell - index; // 0..1 across the glyph sector
                float y = Mathf.InverseLerp(0.75f, 0.91f, r); // 0..1 across the band
                if (r > 0.75f && r < 0.91f && local > 0.18f && local < 0.82f)
                {
                    var rnd = new System.Random(seed * 97 + index * 13);
                    float lx = (local - 0.18f) / 0.64f;
                    for (int k = 0; k < 3; k++)
                    {
                        // a short bar from (x0,y0) to (x1,y1) inside the glyph cell
                        float x0 = (float)rnd.NextDouble(), y0 = (float)rnd.NextDouble(), x1 = (float)rnd.NextDouble(), y1 = (float)rnd.NextDouble();
                        Vector2 p0 = new Vector2(x0, y0), p1 = new Vector2(x1, y1), q = new Vector2(lx, y);
                        Vector2 d = p1 - p0;
                        float h = Mathf.Clamp01(Vector2.Dot(q - p0, d) / Mathf.Max(0.0001f, d.sqrMagnitude));
                        float dist = (q - (p0 + d * h)).magnitude;
                        a += 1f - S(0.06f, 0.1f, dist);
                    }
                }

                if (Mathf.Abs(local - 0.5f) > 0.47f && r > 0.78f && r < 0.88f) a += 0.8f; // separators
                return new Color(1f, 1f, 1f, Mathf.Clamp01(a) * (r < 0.99f ? 1f : 0f));
            };
            s.RunesA = Save("JS_RunesA", 512, runes(1), 512);
            s.RunesB = Save("JS_RunesB", 512, runes(2), 512);

            s.Spark = Save("JS_Spark", 64, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float cross = Mathf.Max((1f - S(0f, 0.12f, Mathf.Abs(u))) * (1f - S(0.2f, 1f, Mathf.Abs(v))),
                    (1f - S(0f, 0.12f, Mathf.Abs(v))) * (1f - S(0.2f, 1f, Mathf.Abs(u))));
                return new Color(1f, 1f, 1f, Mathf.Clamp01(cross + (1f - S(0f, 0.45f, r)) * 0.9f));
            }, 64);

            s.Sweep = Save("JS_Sweep", 256, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float t = Mathf.Atan2(v, u); // highlight centred on angle 0, fading over ~70 degrees
                float arc = Mathf.Exp(-Mathf.Pow(t / 0.55f, 2f));
                float band = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.06f, 2f));
                float star = (1f - S(0f, 0.07f, Mathf.Sqrt((u - 0.86f) * (u - 0.86f) + v * v)));
                return new Color(1f, 1f, 1f, Mathf.Clamp01(arc * band * 0.95f + star));
            }, 256);
            return s;
        }

        /// <summary>Saucer joystick base: dark glass plate, metal rim lit from the top-left in the saucer colour,
        /// direction chevrons, travel groove; richer trim per rarity.</summary>
        private static Sprite BaseSprite(string key, Color accent, Color second, SaucerRarity rarity)
        {
            return Save("JS_Base_" + key, 512, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v), t = Ang01(u, v), aa = 0.006f;
                Color c = new Color(0f, 0f, 0f, 0f);
                // outer glow
                c = Over(c, A(accent, Mathf.Exp(-Mathf.Pow((r - 0.965f) / 0.03f, 2f)) * 0.55f * (r > 0.95f ? 1f : 0f)));
                // plate
                float plate = 1f - S(0.875f - aa, 0.875f, r);
                Color glass = Color.Lerp(new Color(0.04f, 0.06f, 0.1f), accent * 0.35f, 0.15f + 0.35f * Mathf.Pow(r / 0.88f, 3f));
                c = Over(c, A(glass, plate * (0.5f + 0.25f * Mathf.Pow(r / 0.88f, 2f))));
                if (rarity >= SaucerRarity.Epic && r < 0.84f)
                {
                    // faint hex grid
                    float hx = u * 9f, hy = v * 9f * 1.1547f;
                    float gx = Mathf.Abs(Mathf.Repeat(hx + (Mathf.FloorToInt(hy) % 2 == 0 ? 0.5f : 0f), 1f) - 0.5f);
                    float gy = Mathf.Abs(Mathf.Repeat(hy, 1f) - 0.5f);
                    float edge = Mathf.Max(1f - S(0f, 0.06f, 0.5f - gx), 1f - S(0f, 0.06f, 0.5f - gy));
                    c = Over(c, A(accent, edge * 0.12f * S(0.25f, 0.84f, r)));
                }

                // travel groove + inner lip
                c = Over(c, A(Color.Lerp(accent, Color.white, 0.3f), Band(r, 0.56f, 0.006f, aa) * 0.7f));
                c = Over(c, A(new Color(0f, 0f, 0f), Band(r, 0.535f, 0.012f, aa) * 0.35f));
                // chevrons (4 directions), pointing outward
                for (int k = 0; k < 4; k++)
                {
                    float ang = k * Mathf.PI * 0.5f;
                    float pu = u * Mathf.Cos(-ang) - v * Mathf.Sin(-ang), pv = u * Mathf.Sin(-ang) + v * Mathf.Cos(-ang);
                    float chev = (pu - 0.74f) + Mathf.Abs(pv) * 1.3f; // apex outward
                    float body = (1f - S(0f, 0.012f, Mathf.Abs(chev - 0.05f) - 0.02f)) * (pu > 0.66f && pu < 0.8f && Mathf.Abs(pv) < 0.09f ? 1f : 0f);
                    c = Over(c, A(Color.Lerp(accent, Color.white, 0.35f), body));
                }

                // metal rim, lit from the top-left
                float rim = Band(r, 0.915f, 0.04f, aa);
                float lit = 0.5f + 0.5f * Vector2.Dot(new Vector2(u, v).normalized, new Vector2(-0.6f, 0.8f));
                Color rimCol = rarity >= SaucerRarity.Mythic ? Color.Lerp(accent, second, 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 4f)) : accent;
                Color metal = Color.Lerp(new Color(0.14f, 0.16f, 0.2f), rimCol, 0.45f) * (0.55f + 0.7f * lit);
                if (rarity >= SaucerRarity.Rare && Mathf.Repeat(t * 8f, 1f) < 0.03f) metal *= 0.35f; // panel seams
                c = Over(c, A(metal, rim));
                c = Over(c, A(Color.Lerp(rimCol, Color.white, 0.4f), Band(r, 0.952f, 0.004f, aa) * 0.9f));
                c = Over(c, A(rimCol, Band(r, 0.878f, 0.004f, aa)));
                if (rarity >= SaucerRarity.Legendary)
                {
                    c = Over(c, A(Color.Lerp(second, Color.white, 0.2f), Band(r, 0.845f, 0.006f, aa) * 0.9f)); // inner trim
                }

                if (rarity >= SaucerRarity.Mythic)
                {
                    for (int k = 0; k < 8; k++)
                    {
                        float ga = (k + 0.5f) / 8f * Mathf.PI * 2f;
                        float gd = new Vector2(u - Mathf.Cos(ga) * 0.915f, v - Mathf.Sin(ga) * 0.915f).magnitude;
                        c = Over(c, A(Color.Lerp(second, Color.white, 0.45f), 1f - S(0.018f, 0.026f, gd)));
                    }
                }

                return c;
            }, 512);
        }

        /// <summary>Glossy knob in the saucer colour with a dark centre for the saucer icon.</summary>
        private static Sprite HandleSprite(string key, Color accent, Color second, SaucerRarity rarity)
        {
            return Save("JS_Handle_" + key, 256, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v), aa = 0.012f;
                Color c = new Color(0f, 0f, 0f, 0f);
                c = Over(c, A(accent, Mathf.Exp(-Mathf.Pow((r - 0.94f) / 0.04f, 2f)) * 0.6f * (r > 0.9f ? 1f : 0f)));
                float body = 1f - S(0.9f - aa, 0.9f, r);
                float shade = 0.55f + 0.45f * Mathf.Clamp01(1f - new Vector2(u + 0.3f, v - 0.35f).magnitude / 1.3f);
                Color orb = Color.Lerp(accent * 0.35f, accent, shade);
                c = Over(c, A(orb, body));
                c = Over(c, A(Color.Lerp(accent, Color.white, 0.55f), Band(r, 0.86f, 0.022f, aa) * 0.9f));
                c = Over(c, A(new Color(0.05f, 0.06f, 0.1f), (1f - S(0.64f - aa, 0.64f, r)) * 0.82f)); // icon well
                c = Over(c, A(rarity >= SaucerRarity.Legendary ? second : Color.Lerp(accent, Color.white, 0.3f), Band(r, 0.655f, 0.012f, aa)));
                float gloss = Mathf.Exp(-Mathf.Pow(new Vector2((u + 0.28f) * 1.2f, (v - 0.58f) * 2.6f).magnitude / 0.32f, 2f));
                c = Over(c, A(Color.white, gloss * 0.55f * body));
                return c;
            }, 256);
        }

        private static SaucerJoystickSkin Joystick(int i, SaucerDefinition def, Shared shared)
        {
            var skin = new SaucerJoystickSkin { Enabled = def.Beam != null && def.Beam.Enabled };
            if (!skin.Enabled) return skin; // Galactic Scout: the authored joystick
            Color accent = new Color(def.Beam.Ring.r, def.Beam.Ring.g, def.Beam.Ring.b, 1f);
            Color second = new Color(def.Beam.Ripple.r, def.Beam.Ripple.g, def.Beam.Ripple.b, 1f);
            string key = (i + 1).ToString("00") + "_" + def.DisplayName.Replace(" ", "");
            skin.Accent = accent;
            skin.Secondary = second;
            skin.Base = BaseSprite(key, accent, second, def.Rarity);
            skin.Handle = HandleSprite(key, accent, second, def.Rarity);
            skin.Emblem = def.Icon;
            SaucerRarity rarity = def.Rarity;
            if (rarity >= SaucerRarity.Rare)
            {
                skin.Ring = shared.Rings[Mathf.Clamp((int)rarity - 1, 0, 2)];
                skin.RingSpin = -(30f + 8f * (int)rarity);
            }

            if (rarity >= SaucerRarity.Epic)
            {
                skin.Halo = shared.Halo;
                skin.HaloPulse = rarity == SaucerRarity.Mythic ? 0.5f : 0.35f;
            }

            if (rarity >= SaucerRarity.Legendary)
            {
                skin.Runes = rarity == SaucerRarity.Mythic ? shared.RunesB : shared.RunesA;
                skin.RuneSpin = rarity == SaucerRarity.Mythic ? 28f : 20f;
                skin.Spark = shared.Spark;
                skin.Orbiters = rarity == SaucerRarity.Mythic ? 3 : 2;
                skin.OrbitSpeed = rarity == SaucerRarity.Mythic ? 120f : 90f;
            }

            if (rarity >= SaucerRarity.Mythic) skin.Sweep = shared.Sweep;
            return skin;
        }

        // ================================================================== review sheets

        /// <summary>Real UI render: a copy of the level joystick (260 px ring + 120 px knob) dressed by
        /// SaucerJoystickSkinView for each saucer, knob pushed to show the drive boost.</summary>
        private static string CaptureJoysticks(SaucerCatalog catalog)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var tiles = new List<Texture2D>();
            var rt = new RenderTexture(300, 300, 24, RenderTextureFormat.ARGB32);
            try
            {
                var camGo = new GameObject("UiCam");
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.AddComponent<Camera>();
                cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.24f, 0.27f, 0.32f, 1f);
                cam.orthographic = true;
                cam.targetTexture = rt;
                var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                SceneManager.MoveGameObjectToScene(canvasGo, scene);
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 5f;
                var joy = new GameObject("MovementJoystick", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var joyRt = (RectTransform)joy.transform;
                joyRt.SetParent(canvasGo.transform, false);
                joyRt.sizeDelta = new Vector2(260f, 260f);
                var baseImg = joy.GetComponent<Image>();
                baseImg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Sprites/UI/Joystick/joystick-bg.png");
                baseImg.color = new Color(1f, 1f, 1f, 0.35f);
                var handle = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var handleRt = (RectTransform)handle.transform;
                handleRt.SetParent(joyRt, false);
                handleRt.sizeDelta = new Vector2(120f, 120f);
                handle.GetComponent<Image>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Sprites/UI/Joystick/joystick-handle.png");
                var view = joy.AddComponent<SaucerJoystickSkinView>();
                foreach (SaucerDefinition def in catalog.Saucers)
                {
                    view.Apply(def.Joystick);
                    handleRt.anchoredPosition = new Vector2(26f, 22f);
                    view.Pose(0.9f, 0.5f);
                    Canvas.ForceUpdateCanvases();
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(300, 300, TextureFormat.RGBA32, false);
                    tex.ReadPixels(new Rect(0, 0, 300, 300), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    tiles.Add(tex);
                }

                view.ResetSkin();
                SaucerBuilder.Sheet(tiles, 5, 300, SaucerBuilder.ReviewDir + "/Saucer_Joysticks_15.png", new Color(0.12f, 0.15f, 0.22f), 300);
            }
            finally
            {
                foreach (Texture2D t in tiles) UnityEngine.Object.DestroyImmediate(t);
                RenderTexture.active = null;
                EditorSceneManager.CloseScene(scene, true); // destroys the camera first, so the RT is no longer its target
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }

            return "joystick sheet " + SaucerBuilder.ReviewDir + "/Saucer_Joysticks_15.png";
        }

        /// <summary>The Level_01 landing pad's takeoff, recoloured + extras, simulated at lift-off for one saucer per
        /// rarity. The level scene is opened additively and closed without saving.</summary>
        private static string CaptureTakeoffs(SaucerCatalog catalog)
        {
            int[] pick = { 0, 1, 2, 4, 8, 14 };
            Scene scene = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Levels/Level_01.unity", OpenSceneMode.Additive);
            var tiles = new List<Texture2D>();
            try
            {
                UFOTakeoffVFX vfx = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    vfx = root.GetComponentInChildren<UFOTakeoffVFX>(true);
                    if (vfx != null) break;
                }

                if (vfx == null) return "takeoff sheet: no UFOTakeoffVFX in Level_01 - skipped";
                foreach (int i in pick)
                {
                    SaucerDefinition def = catalog.Saucers[i];
                    vfx.ApplyProfile(def.Beam);
                    foreach (ParticleSystem ps in vfx.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        ps.Simulate(ps.name.StartsWith("Startup", StringComparison.Ordinal) ? 0.9f : 0.35f, false, true, true);
                    }

                    Renderer glow = null;
                    foreach (Renderer r in vfx.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.name == "GroundGlow") glow = r;
                    }

                    if (glow != null)
                    {
                        glow.enabled = true;
                        var block = new MaterialPropertyBlock();
                        Color g = new Color(def.Beam.Enabled ? def.Beam.Ring.r * 1.4f : 0.91f, def.Beam.Enabled ? def.Beam.Ring.g * 1.4f : 1.4f,
                            def.Beam.Enabled ? def.Beam.Ring.b * 1.4f : 0.98f, 0.5f);
                        block.SetColor("_BaseColor", g);
                        glow.SetPropertyBlock(block);
                    }

                    tiles.Add(SaucerBuilder.Render(scene, vfx.transform.position + Vector3.up * 2.2f, Quaternion.Euler(38f, 0f, 0f), 13f, 40f, 360, 360, false));
                }

                vfx.ApplyProfile(null);
                SaucerBuilder.Sheet(tiles, 3, 360, SaucerBuilder.ReviewDir + "/Level01_Takeoff_ByRarity.png", new Color(0.12f, 0.15f, 0.22f), 360);
            }
            finally
            {
                foreach (Texture2D t in tiles) UnityEngine.Object.DestroyImmediate(t);
                EditorSceneManager.CloseScene(scene, true); // never saved
            }

            return "takeoff sheet " + SaucerBuilder.ReviewDir + "/Level01_Takeoff_ByRarity.png";
        }
    }
}
