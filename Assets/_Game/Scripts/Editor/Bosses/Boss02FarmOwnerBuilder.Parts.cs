using System.Collections.Generic;
using AlienDefense.EditorTools.TowerModels;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlienDefense.EditorTools.Bosses
{
    /// <summary>Boss02FarmOwnerBuilder, part 2: farm armour, face, hat dressing, the Cursed Harvest Hoe and the
    /// intro idle.</summary>
    public static partial class Boss02FarmOwnerBuilder
    {
        // ------------------------------------------------------------------ palettes (8 x 8 px cells, 64 x 64 texture)

        private const int Straw = 0, StrawLight = 1, StrawDark = 2, Wood = 3, WoodDark = 4, Rust = 5, RustDark = 6, Leather = 7,
            Rope = 8, Iron = 9, Sack = 10, SkinMid = 11, SkinDark = 12, Spike = 13, Linen = 14, Socket = 15;

        private static readonly Color[] PropsPalette =
        {
            Hex(0xCBA14A), Hex(0xE7BC62), Hex(0x9C7632), Hex(0x795235), Hex(0x4F3422), Hex(0x8A5942), Hex(0x5E3A2B), Hex(0x4B3223),
            Hex(0xB28B57), Hex(0x55565C), Hex(0x9C8565), Hex(0x8B9A78), Hex(0x4C5F50), Hex(0x5B4A6E), Hex(0xC2B089), Hex(0x14110F),
        };

        private const int EyeAmber = 0, EyeNecro = 1, Medallion = 2, HoeLine = 3, Seeds = 4, SpikeTip = 5, HatRot = 6;

        // phase one: one amber eye + one necro eye, sickly green weapon/seed energy
        private static readonly Color[] EnergyCalm =
        {
            Hex(0xFFB238), Hex(0xB45CF0), Hex(0xA346DD), Hex(0xB6E94B), Hex(0xB6E94B), Hex(0xA346DD), Hex(0x9BD43C),
        };

        // phase two "Necro Harvest Rage": everything flips to necro purple / magenta
        private static readonly Color[] EnergyRage =
        {
            Hex(0xD86BFF), Hex(0xE88CFF), Hex(0xF06BFF), Hex(0xB34BFF), Hex(0xC35CFF), Hex(0xF06BFF), Hex(0xB34BFF),
        };

        private static readonly Dictionary<Material, Vector2Int> KeyMap = new Dictionary<Material, Vector2Int>();
        private static readonly Dictionary<int, Material> PropKeys = new Dictionary<int, Material>();
        private static readonly Dictionary<int, Material> EnergyKeys = new Dictionary<int, Material>();

        private static Material P(int cell) => Key(PropKeys, 1, cell);
        private static Material E(int cell) => Key(EnergyKeys, 2, cell);

        private static Material Key(Dictionary<int, Material> cache, int subMesh, int cell)
        {
            if (!cache.TryGetValue(cell, out Material m) || m == null)
            {
                m = new Material(Shader.Find("Hidden/InternalErrorShader")) { name = "key_" + subMesh + "_" + cell };
                cache[cell] = m;
                KeyMap[m] = new Vector2Int(subMesh, cell);
            }

            return m;
        }

        private static void KeyInfo(Material key, out int subMesh, out int cell)
        {
            Vector2Int v = KeyMap.TryGetValue(key, out Vector2Int found) ? found : new Vector2Int(1, Wood);
            subMesh = v.x;
            cell = v.y;
        }

        private static int StrawCell(int i) => (i * 7 + 3) % 5 < 2 ? Straw : (i * 7 + 3) % 5 < 4 ? StrawLight : StrawDark;

        /// <summary>A thin tapered straw / spike: a 4-sided open cone from root along dir.</summary>
        private static void Strand(ProcMesh pm, Material key, Vector3 root, Vector3 dir, float length, float r0, float r1 = 0.005f, int sides = 4)
        {
            using (pm.At(root, Quaternion.FromToRotation(Vector3.up, dir.normalized), Vector3.one))
            {
                pm.Cylinder(key, r0, r1, length, sides, true, false, false);
            }
        }

        private static float Hash(int i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + 78.233f) * 43758.5453f, 1f);

        // ------------------------------------------------------------------ armour

        private static List<Piece> BuildArmor(Frame f, Body body)
        {
            var pieces = new List<Piece>();
            foreach (string side in new[] { "Left", "Right" })
            {
                BuildShoulder(f, body, side, pieces);
                BuildKnee(f, body, side, pieces);
            }

            BuildChest(f, body, pieces);
            BuildBelt(f, body, pieces);
            BuildBack(f, body, pieces);
            BuildHead(f, body, pieces);
            return pieces;
        }

        /// <summary>Conformal shell around a limb axis: grid of (theta, t) -> point lifted off the sampled skin.</summary>
        private static Vector3[,] LimbShell(Body body, Vector3 a, Vector3 dir, Vector3 up, HashSet<int> bones, float t0, float t1,
            float arcDeg, int nu, int nv, float lift, float fallback)
        {
            var rad = new float[nu + 1, nv + 1];
            for (int i = 0; i <= nu; i++)
            {
                for (int j = 0; j <= nv; j++)
                {
                    float th = Mathf.Lerp(-arcDeg, arcDeg, i / (float)nu) * Mathf.Deg2Rad;
                    rad[i, j] = body.RadialMax(a, dir, up, Mathf.Lerp(t0, t1, j / (float)nv), th, bones, fallback) + lift;
                }
            }

            for (int pass = 0; pass < 2; pass++)
            {
                var copy = (float[,])rad.Clone();
                for (int i = 0; i <= nu; i++)
                {
                    for (int j = 0; j <= nv; j++)
                    {
                        float sum = 0f;
                        int n = 0;
                        for (int di = -1; di <= 1; di++)
                        {
                            for (int dj = -1; dj <= 1; dj++)
                            {
                                int x = i + di, y = j + dj;
                                if (x < 0 || y < 0 || x > nu || y > nv) continue;
                                sum += copy[x, y];
                                n++;
                            }
                        }

                        rad[i, j] = Mathf.Max(copy[i, j], sum / n); // smooth upward only - never sink into the skin
                    }
                }
            }

            Vector3 bi = Vector3.Cross(dir, up);
            var g = new Vector3[nu + 1, nv + 1];
            for (int i = 0; i <= nu; i++)
            {
                for (int j = 0; j <= nv; j++)
                {
                    float th = Mathf.Lerp(-arcDeg, arcDeg, i / (float)nu) * Mathf.Deg2Rad;
                    g[i, j] = a + dir * Mathf.Lerp(t0, t1, j / (float)nv) + (Mathf.Cos(th) * up + Mathf.Sin(th) * bi) * rad[i, j];
                }
            }

            return g;
        }

        private static Vector3 ShellPoint(Vector3[,] g, float u, float v)
        {
            int nu = g.GetLength(0) - 1, nv = g.GetLength(1) - 1;
            float x = Mathf.Clamp01(u) * nu, y = Mathf.Clamp01(v) * nv;
            int i = Mathf.Min((int)x, nu - 1), j = Mathf.Min((int)y, nv - 1);
            float fx = x - i, fy = y - j;
            return Vector3.Lerp(Vector3.Lerp(g[i, j], g[i + 1, j], fx), Vector3.Lerp(g[i, j + 1], g[i + 1, j + 1], fx), fy);
        }

        private static void ShellSurface(ProcMesh pm, Material key, Vector3[,] g, float thickness)
        {
            int nu = g.GetLength(0) - 1, nv = g.GetLength(1) - 1;
            pm.Surface(key, (u, v) => g[Mathf.RoundToInt(u * nu), Mathf.RoundToInt(v * nv)], nu, nv, thickness);
        }

        private static Vector3[] Ring(Body body, Vector3 a, Vector3 dir, Vector3 up, HashSet<int> bones, float t, float topLift, float lowLift, float fallback)
        {
            const int n = 14;
            Vector3 bi = Vector3.Cross(dir, up);
            var path = new Vector3[n + 1];
            for (int k = 0; k <= n; k++)
            {
                float th = k / (float)n * Mathf.PI * 2f;
                float r = body.RadialMax(a, dir, up, t, th, bones, fallback, 0.09f) + Mathf.Lerp(lowLift, topLift, Mathf.Clamp01(Mathf.Cos(th) * 0.5f + 0.5f));
                path[k] = a + dir * t + (Mathf.Cos(th) * up + Mathf.Sin(th) * bi) * r;
            }

            return path;
        }

        /// <summary>Thatched straw shoulder armour on the upper arm (the bind pose is a T-pose, so "up" here is the
        /// outside of the arm once it hangs in the walk). Left: straw sheaves over two old boards, rope-tied. Right:
        /// a short straw collar under a rusted, riveted plate with two wooden slats.</summary>
        private static void BuildShoulder(Frame f, Body body, string side, List<Piece> pieces)
        {
            bool left = side == "Left";
            Vector3 arm = f.Pos(side + "Arm"), fore = f.Pos(side + "ForeArm");
            Vector3 dir = (fore - arm).normalized;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, dir).normalized;
            Vector3 bi = Vector3.Cross(dir, up);
            HashSet<int> bones = Bones(f, side + "Arm", side + "Shoulder");
            float len = Vector3.Distance(arm, fore);
            float t0 = -0.26f, t1 = len * 0.92f;
            const float arc = 88f;
            var pm = new ProcMesh();
            Vector3[,] cap = LimbShell(body, arm, dir, up, bones, t0, t1, arc, 8, 3, 0.05f, 0.45f);
            ShellSurface(pm, P(StrawDark), cap, 0.05f);

            int rows = left ? 3 : 2;
            int seed = left ? 11 : 97;
            for (int r = 0; r < rows; r++)
            {
                float v = r / (left ? 3.2f : 4f);
                for (int k = 0; k < 12; k++)
                {
                    int id = seed + r * 31 + k;
                    float u = (k + 0.5f + (Hash(id) - 0.5f) * 0.6f) / 12f;
                    Vector3 p = ShellPoint(cap, u, v);
                    float th = Mathf.Lerp(-arc, arc, u) * Mathf.Deg2Rad;
                    Vector3 outward = Mathf.Cos(th) * up + Mathf.Sin(th) * bi;
                    Vector3 sdir = dir * 0.86f + outward * (0.3f + 0.15f * Hash(id + 5)) + bi * ((Hash(id + 9) - 0.5f) * 0.25f);
                    Strand(pm, P(StrawCell(id)), p + outward * 0.02f, sdir, 0.42f + 0.16f * Hash(id + 3), 0.05f);
                }
            }

            // rope ties
            pm.Tube(P(Rope), Ring(body, arm, dir, up, bones, t0 + (t1 - t0) * 0.42f, 0.13f, 0.03f, 0.45f), 0.03f, 4, false);
            pm.Tube(P(Rope), Ring(body, arm, dir, up, bones, t1 - 0.06f, left ? 0.15f : 0.2f, 0.03f, 0.45f), 0.03f, 4, false);

            if (left)
            {
                // two old boards strapped under the straw, sticking out at the lower edge
                foreach (float thDeg in new[] { -58f, 52f })
                {
                    float th = thDeg * Mathf.Deg2Rad;
                    Vector3 outward = Mathf.Cos(th) * up + Mathf.Sin(th) * bi;
                    float tm = (t0 + t1) * 0.5f + 0.16f;
                    float r = body.RadialMax(arm, dir, up, tm, th, bones, 0.45f) + 0.09f;
                    using (pm.At(arm + dir * tm + outward * r, Quaternion.LookRotation(dir, outward), Vector3.one))
                    {
                        pm.Box(P(thDeg < 0f ? Wood : WoodDark), new Vector3(0.2f, 0.05f, 0.82f));
                    }
                }
            }
            else
            {
                // rusted plate over the outer half + rivets + two slats, straw spilling out under its lower edge
                Vector3[,] plate = LimbShell(body, arm, dir, up, bones, t0 + 0.2f, t1 + 0.06f, 55f, 6, 3, 0.12f, 0.45f);
                for (int k = 0; k < 12; k++)
                {
                    int sid = 500 + k;
                    float u = (k + 0.5f) / 12f;
                    float th = Mathf.Lerp(-55f, 55f, u) * Mathf.Deg2Rad;
                    Vector3 outward = Mathf.Cos(th) * up + Mathf.Sin(th) * bi;
                    Strand(pm, P(StrawCell(sid)), ShellPoint(plate, u, 0.85f) - outward * 0.05f, dir * 0.9f + outward * 0.25f,
                        0.32f + 0.12f * Hash(sid), 0.045f);
                }

                ShellSurface(pm, P(Rust), plate, 0.05f);
                var rim = new Vector3[7];
                for (int i = 0; i <= 6; i++) rim[i] = plate[i, 3];
                pm.Tube(P(RustDark), rim, 0.03f, 5);
                foreach (Vector2 c in new[] { new Vector2(0.1f, 0.15f), new Vector2(0.9f, 0.15f), new Vector2(0.1f, 0.85f), new Vector2(0.9f, 0.85f) })
                {
                    using (pm.At(ShellPoint(plate, c.x, c.y)))
                    {
                        pm.Sphere(P(Iron), 0.04f, 6, 4);
                    }
                }

                foreach (float thDeg in new[] { -30f, 30f })
                {
                    float th = thDeg * Mathf.Deg2Rad;
                    Vector3 outward = Mathf.Cos(th) * up + Mathf.Sin(th) * bi;
                    Vector3 pc = ShellPoint(plate, Mathf.InverseLerp(-55f, 55f, thDeg), 0.55f) + outward * 0.05f;
                    using (pm.At(pc, Quaternion.LookRotation(dir, outward), Vector3.one))
                    {
                        pm.Box(P(Wood), new Vector3(0.13f, 0.05f, 0.66f));
                    }
                }
            }

            pieces.Add(new Piece { Mesh = pm, Bone = f.Bone[side + "Arm"] });
        }

        /// <summary>Wooden knee pad (two slats on a leather strap) and a riveted rusted shin plate.</summary>
        private static void BuildKnee(Frame f, Body body, string side, List<Piece> pieces)
        {
            Vector3 knee = f.Pos(side + "Leg"), foot = f.Pos(side + "Foot");
            Vector3 dir = (foot - knee).normalized;
            Vector3 front = Vector3.ProjectOnPlane(Vector3.forward, dir).normalized;
            HashSet<int> bones = Bones(f, side + "Leg", side + "UpLeg");
            float len = Vector3.Distance(knee, foot);
            var pm = new ProcMesh();
            // below the joint only: rigid on the shin bone, anything above the knee would flap out when it bends
            Vector3[,] padL = LimbShell(body, knee, dir, front, bones, -0.02f, 0.26f, 58f, 4, 3, 0.05f, 0.35f);
            // two slats with a gap
            for (int s = 0; s < 2; s++)
            {
                float u0 = s == 0 ? 0f : 0.53f, u1 = s == 0 ? 0.47f : 1f;
                var g = new Vector3[4, 4];
                for (int i = 0; i < 4; i++)
                {
                    for (int j = 0; j < 4; j++)
                    {
                        g[i, j] = ShellPoint(padL, Mathf.Lerp(u0, u1, i / 3f), j / 3f);
                    }
                }

                ShellSurface(pm, P(s == 0 ? Wood : WoodDark), g, 0.06f);
            }


            Vector3[,] shin = LimbShell(body, knee, dir, front, bones, 0.38f, len * 0.7f, 55f, 6, 3, 0.04f, 0.32f);
            ShellSurface(pm, P(Rust), shin, 0.045f);
            var rim = new Vector3[7];
            for (int i = 0; i <= 6; i++) rim[i] = shin[i, 3];
            pm.Tube(P(RustDark), rim, 0.025f, 4);
            foreach (float u in new[] { 0.15f, 0.85f })
            {
                using (pm.At(ShellPoint(shin, u, 0.12f)))
                {
                    pm.Sphere(P(Iron), 0.035f, 6, 4);
                }
            }

            pieces.Add(new Piece { Mesh = pm, Bone = f.Bone[side + "Leg"] });
        }

        /// <summary>Wooden chest plate of three boards with rusted side plates, crossed leather straps and the
        /// Corrupted Farm Medallion at the crossing.</summary>
        private static void BuildChest(Frame f, Body body, List<Piece> pieces)
        {
            HashSet<int> torso = Bones(f, "Spine2", "Spine1", "LeftShoulder", "RightShoulder", "Neck");
            var pm = new ProcMesh();
            const float halfW = 0.52f;
            float y0 = 3.3f, y1 = 3.86f;
            const int nx = 10, ny = 6;
            var grid = new float[nx + 1, ny + 1];
            for (int i = 0; i <= nx; i++)
            {
                for (int j = 0; j <= ny; j++)
                {
                    grid[i, j] = body.FrontZ(Mathf.Lerp(-halfW, halfW, i / (float)nx), Mathf.Lerp(y0, y1, j / (float)ny), 0.14f, torso, 0.7f);
                }
            }

            for (int pass = 0; pass < 3; pass++)
            {
                var c = (float[,])grid.Clone();
                for (int i = 0; i <= nx; i++)
                {
                    for (int j = 0; j <= ny; j++)
                    {
                        float sum = 0f;
                        int n = 0;
                        for (int di = -1; di <= 1; di++)
                        {
                            for (int dj = -1; dj <= 1; dj++)
                            {
                                int x = i + di, y = j + dj;
                                if (x < 0 || y < 0 || x > nx || y > ny) continue;
                                sum += c[x, y];
                                n++;
                            }
                        }

                        grid[i, j] = Mathf.Max(c[i, j], sum / n);
                    }
                }
            }

            System.Func<float, float, float> z = (x, y) =>
            {
                float u = Mathf.Clamp01((x + halfW) / (2f * halfW)) * nx, v = Mathf.Clamp01((y - y0) / (y1 - y0)) * ny;
                int i = Mathf.Min((int)u, nx - 1), j = Mathf.Min((int)v, ny - 1);
                float fu = u - i, fv = v - j;
                return Mathf.Lerp(Mathf.Lerp(grid[i, j], grid[i + 1, j], fu), Mathf.Lerp(grid[i, j + 1], grid[i + 1, j + 1], fu), fv);
            };

            for (int b = 0; b < 3; b++)
            {
                float by0 = Mathf.Lerp(y0, y1, b / 3f) + 0.012f, by1 = Mathf.Lerp(y0, y1, (b + 1) / 3f) - 0.012f;
                float w = halfW - 0.04f * Mathf.Abs(b - 1);
                pm.Surface(P(b == 1 ? WoodDark : Wood), (u, v) =>
                {
                    float x = Mathf.Lerp(-w, w, u), y = Mathf.Lerp(by0, by1, v);
                    return new Vector3(x, y, z(x, y) + 0.05f);
                }, 8, 1, 0.06f);
            }

            foreach (float s in new[] { -1f, 1f })
            {
                float x0 = s * (halfW - 0.13f), x1 = s * (halfW + 0.02f);
                pm.Surface(P(Rust), (u, v) =>
                {
                    float x = Mathf.Lerp(x0, x1, u), y = Mathf.Lerp(y0 - 0.02f, y1 + 0.02f, v);
                    return new Vector3(x, y, z(Mathf.Clamp(x, -halfW, halfW), y) + 0.1f);
                }, 2, 3, 0.04f, flip: s < 0f);
                foreach (float yy in new[] { y0 + 0.08f, y1 - 0.08f })
                {
                    float xx = s * (halfW - 0.06f);
                    using (pm.At(new Vector3(xx, yy, z(xx, yy) + 0.14f)))
                    {
                        pm.Sphere(P(Iron), 0.035f, 6, 4);
                    }
                }
            }

            // crossed leather straps over the plate
            foreach (float s in new[] { -1f, 1f })
            {
                var path = new Vector3[9];
                for (int k = 0; k <= 8; k++)
                {
                    float tt = k / 8f;
                    float x = Mathf.Lerp(s * 0.62f, -s * 0.5f, tt), y = Mathf.Lerp(4.12f, 3.12f, tt);
                    float zz = Mathf.Max(body.FrontZ(x, y, 0.14f, torso, 0.7f) + 0.06f, Mathf.Abs(x) < halfW && y > y0 && y < y1 ? z(x, y) + 0.12f : -9f);
                    path[k] = new Vector3(x, y, zz);
                }

                pm.Tube(P(Leather), path, 0.05f, 4);
            }

            // Corrupted Farm Medallion
            float my = (y0 + y1) * 0.5f;
            float mz = z(0f, my) + 0.17f;
            using (pm.At(new Vector3(0f, my, mz), new Vector3(90f, 0f, 0f)))
            {
                pm.Torus(P(Rust), 0.17f, 0.045f, 18, 6);
                for (int k = 0; k < 6; k++)
                {
                    float a = k * 60f;
                    using (pm.At(Quaternion.Euler(0f, a, 0f) * new Vector3(0.23f, 0f, 0f), new Vector3(0f, -a, 90f)))
                    {
                        pm.Cylinder(P(Iron), 0.035f, 0f, 0.1f, 4, false, false, false);
                    }
                }
            }

            using (pm.At(new Vector3(0f, my, mz + 0.01f), Vector3.zero, new Vector3(1f, 1f, 0.45f)))
            {
                pm.Sphere(E(Medallion), 0.13f, 12, 8);
            }

            // wheat-sheaf sigil: three short necro strokes over the core
            for (int k = -1; k <= 1; k++)
            {
                Vector3 a = new Vector3(k * 0.045f, my - 0.08f, mz + 0.07f), b = new Vector3(k * 0.07f, my + 0.08f, mz + 0.07f);
                pm.Tube(E(Medallion), new[] { a, b }, 0.016f, 4);
            }

            pieces.Add(new Piece { Mesh = pm, Bone = f.Bone["Spine2"] });
        }

        /// <summary>Leather belt hugging the waist, with straw tufts, two tool pouches and the big barn key.</summary>
        private static void BuildBelt(Frame f, Body body, List<Piece> pieces)
        {
            HashSet<int> waist = Bones(f, "Hips", "Spine");
            var pm = new ProcMesh();
            const float y = 2.06f;
            Vector3 c = new Vector3(0f, y, 0.15f);
            var ring = new Vector3[25];
            var outward = new Vector3[25];
            for (int k = 0; k <= 24; k++)
            {
                float phi = k * 15f;
                float r = body.RingRadius(c.x, c.z, y, phi, 0.09f, waist, 0.9f) + 0.05f;
                Vector3 o = new Vector3(Mathf.Sin(phi * Mathf.Deg2Rad), 0f, Mathf.Cos(phi * Mathf.Deg2Rad));
                ring[k] = c + o * r;
                outward[k] = o;
            }

            pm.Tube(P(Leather), ring, 0.075f, 6, false);
            using (pm.At(ring[0] + outward[0] * 0.07f))
            {
                pm.Box(P(Iron), new Vector3(0.24f, 0.2f, 0.06f));
            }

            System.Func<float, (Vector3, Vector3)> at = phi =>
            {
                float r = body.RingRadius(c.x, c.z, y, phi, 0.09f, waist, 0.9f) + 0.05f;
                Vector3 o = new Vector3(Mathf.Sin(phi * Mathf.Deg2Rad), 0f, Mathf.Cos(phi * Mathf.Deg2Rad));
                return (c + o * r, o);
            };

            // pouches
            foreach (float phi in new[] { -52f, 48f })
            {
                (Vector3 p, Vector3 o) = at(phi);
                Quaternion rot = Quaternion.LookRotation(o, Vector3.up);
                using (pm.At(p + o * 0.13f - Vector3.up * 0.16f, rot, Vector3.one))
                {
                    pm.Box(P(Leather), new Vector3(0.32f, 0.34f, 0.2f));
                    using (pm.At(new Vector3(0f, 0.15f, 0.02f)))
                    {
                        pm.Box(P(WoodDark), new Vector3(0.34f, 0.09f, 0.22f));
                    }

                    using (pm.At(new Vector3(0f, 0.08f, 0.12f)))
                    {
                        pm.Sphere(P(Iron), 0.035f, 6, 4);
                    }
                }
            }

            // straw tufts tucked in the belt
            int id = 300;
            foreach (float phi in new[] { -105f, 165f, -28f })
            {
                (Vector3 p, Vector3 o) = at(phi);
                for (int s = 0; s < 8; s++, id++)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, o);
                    Vector3 root = p + o * 0.05f + side * ((Hash(id) - 0.5f) * 0.18f) + Vector3.up * 0.04f;
                    Vector3 d = -Vector3.up * 0.9f + o * (0.25f + 0.2f * Hash(id + 1)) + side * ((Hash(id + 2) - 0.5f) * 0.5f);
                    Strand(pm, P(StrawCell(id)), root, d, 0.38f + 0.18f * Hash(id + 3), 0.04f);
                }

                pm.Tube(P(Rope), new[] { p + o * 0.07f - Vector3.Cross(Vector3.up, o) * 0.1f, p + o * 0.1f, p + o * 0.07f + Vector3.Cross(Vector3.up, o) * 0.1f }, 0.022f, 4);
            }

            // the barn key on the right hip
            {
                (Vector3 p, Vector3 o) = at(96f);
                Vector3 ringCentre = p + o * 0.12f - Vector3.up * 0.2f;
                pm.Tube(P(Rope), new[] { p + o * 0.07f, ringCentre + Vector3.up * 0.12f }, 0.02f, 4);
                using (pm.At(ringCentre, Quaternion.FromToRotation(Vector3.up, o), Vector3.one))
                {
                    pm.Torus(P(Iron), 0.11f, 0.03f, 14, 5);
                }

                using (pm.At(ringCentre - Vector3.up * 0.1f, Quaternion.FromToRotation(Vector3.up, -Vector3.up), Vector3.one))
                {
                    pm.Cylinder(P(Iron), 0.035f, 0.035f, 0.5f, 6);
                }

                foreach (float dy in new[] { 0.46f, 0.56f })
                {
                    Vector3 side = Vector3.Cross(Vector3.up, o);
                    using (pm.At(ringCentre - Vector3.up * dy + side * 0.06f, Quaternion.LookRotation(o, Vector3.up), Vector3.one))
                    {
                        pm.Box(P(Iron), new Vector3(0.12f, 0.05f, 0.05f));
                    }
                }
            }

            pieces.Add(new Piece { Mesh = pm, Bone = f.Bone["Hips"] });
        }

        /// <summary>Necro bio-spikes down the back and a torn seed sack with glowing mutant seeds.</summary>
        private static void BuildBack(Frame f, Body body, List<Piece> pieces)
        {
            HashSet<int> torso = Bones(f, "Spine2", "Spine1", "Spine", "Neck", "LeftShoulder", "RightShoulder");
            var upper = new ProcMesh();
            var lower = new ProcMesh();
            float[] ys = { 4.0f, 3.72f, 3.44f, 3.16f };
            for (int k = 0; k < ys.Length; k++)
            {
                float x = (k % 2 == 0 ? -1f : 1f) * 0.16f;
                float bz = body.BackZ(x, ys[k], 0.12f, torso, -0.9f);
                Vector3 root = new Vector3(x, ys[k], bz + 0.04f);
                Vector3 d = new Vector3(x * 0.6f, 0.5f, -1f).normalized;
                ProcMesh pm = ys[k] > 3.55f ? upper : lower;
                float s = 1f - k * 0.1f;
                Strand(pm, P(Spike), root, d, 0.24f * s, 0.1f * s, 0.035f * s, 5);
                Strand(pm, E(SpikeTip), root + d * 0.24f * s, d, 0.13f * s, 0.035f * s, 0.002f, 5);
            }

            pieces.Add(new Piece { Mesh = upper, Bone = f.Bone["Spine2"] });
            pieces.Add(new Piece { Mesh = lower, Bone = f.Bone["Spine1"] });

            var sack = new ProcMesh();
            HashSet<int> hips = Bones(f, "Hips", "Spine");
            float sx = -0.58f, sy = 2.42f;
            float sz = body.BackZ(sx, sy, 0.15f, hips, -0.95f) - 0.22f;
            Vector3 sc = new Vector3(sx, sy, sz);
            using (sack.At(sc, new Vector3(-8f, 0f, 10f), new Vector3(1f, 1.25f, 0.7f)))
            {
                sack.Sphere(P(Sack), 0.3f, 10, 7);
            }

            using (sack.At(sc + new Vector3(0.02f, 0.36f, 0f)))
            {
                sack.Torus(P(Rope), 0.11f, 0.03f, 12, 4);
                sack.Cylinder(P(Sack), 0.1f, 0.15f, 0.12f, 8, true, false, false);
            }

            for (int k = 0; k < 3; k++)
            {
                using (sack.At(sc + new Vector3(-0.05f + k * 0.05f, 0.47f + 0.02f * (k % 2), (k - 1) * 0.04f)))
                {
                    sack.Sphere(E(Seeds), 0.055f, 6, 4);
                }
            }

            // strap from the sack up over the belt
            sack.Tube(P(Rope), new[] { sc + new Vector3(0.05f, 0.33f, 0.05f), sc + new Vector3(0.2f, 0.0f, 0.25f), new Vector3(sx + 0.25f, 1.98f, sz + 0.32f) }, 0.025f, 4);
            pieces.Add(new Piece { Mesh = sack, Bone = f.Bone["Hips"] });
        }

        /// <summary>New upper face under the tilted brim (brow ridge, sockets, crooked nose, one amber and one necro
        /// eye), a rope band and loose straws on the hat, and necro rot creeping up the crown.</summary>
        private static void BuildHead(Frame f, Body body, List<Piece> pieces)
        {
            var hm = new ProcMesh();
            HashSet<int> face = Bones(f, "Head", "Neck");
            Vector3 headC = ScaleHead(f, f.Pos("Head"));
            float mouthTop = ScaleHead(f, new Vector3(0f, 4.58f, 0f)).y;
            float eyeY = ScaleHead(f, new Vector3(0f, 4.735f, 0f)).y;
            float topY = ScaleHead(f, new Vector3(0f, 4.88f, 0f)).y;
            float faceZ = body.FrontZ(0f, mouthTop, 0.12f, face, headC.z + 0.7f);
            // front of the forehead mass (an ellipsoid sunk into the crown under the brim): z on its surface
            Vector3 fc = new Vector3(0f, (eyeY + topY) * 0.5f, faceZ - 0.16f);
            Vector3 fr = new Vector3(0.4f, (topY - mouthTop) * 0.62f, 0.24f);
            System.Func<float, float, float> maskZ = (x, y) =>
            {
                float k = 1f - (x / fr.x) * (x / fr.x) - ((y - fc.y) / fr.y) * ((y - fc.y) / fr.y);
                return fc.z + fr.z * Mathf.Sqrt(Mathf.Max(0.05f, k));
            };

            using (hm.At(fc, Vector3.zero, fr))
            {
                hm.Sphere(P(SkinMid), 1f, 12, 8);
            }

            // heavy cheekbones joining the forehead to the jaw
            foreach (float s in new[] { -1f, 1f })
            {
                using (hm.At(new Vector3(s * 0.28f, mouthTop + 0.03f, faceZ - 0.1f), new Vector3(0f, 0f, s * 20f), new Vector3(0.11f, 0.075f, 0.1f)))
                {
                    hm.Sphere(P(SkinMid), 1f, 8, 6);
                }
            }

            foreach (float s in new[] { -1f, 1f })
            {
                float ex = s * 0.15f;
                float ez = maskZ(ex, eyeY);
                using (hm.At(new Vector3(ex, eyeY, ez - 0.01f), Vector3.zero, new Vector3(1.25f, 0.85f, 0.5f)))
                {
                    hm.Sphere(P(Socket), 0.1f, 8, 5);
                }

                using (hm.At(new Vector3(ex, eyeY - 0.005f, ez + 0.025f), new Vector3(0f, 0f, s * 10f), new Vector3(1.3f, 0.8f, 0.6f)))
                {
                    hm.Sphere(E(s < 0f ? EyeAmber : EyeNecro), 0.07f, 8, 6);
                }

                // angry V brow: high outside, low and thick at the nose
                Vector3 b0 = new Vector3(s * 0.33f, eyeY + 0.12f, maskZ(s * 0.33f, eyeY) + 0.02f);
                Vector3 b1 = new Vector3(s * 0.05f, eyeY + 0.035f, maskZ(0.05f, eyeY) + 0.08f);
                hm.Tube(P(SkinDark), ProcMesh.Bezier(b0, b0 + new Vector3(-s * 0.1f, 0.01f, 0.05f), b1 + new Vector3(s * 0.08f, 0.03f, 0.01f), b1, 7), 0.06f, 6);
            }

            // big crooked nose
            float nz = maskZ(0f, eyeY) + 0.06f;
            using (hm.At(new Vector3(0.02f, eyeY - 0.08f, nz), new Vector3(-12f, 0f, 12f), new Vector3(0.8f, 1.15f, 1f)))
            {
                hm.Sphere(P(SkinMid), 0.09f, 8, 6);
            }

            using (hm.At(new Vector3(0.035f, mouthTop + 0.03f, nz + 0.07f), Vector3.zero, new Vector3(1.2f, 0.8f, 1f)))
            {
                hm.Sphere(P(SkinDark), 0.075f, 8, 6);
            }

            // hat: brim edge per sector -> loose straws; crown band -> rope; rot veins
            Vector3 axis = new Vector3(0f, 0f, headC.z);
            var edge = new Vector3[12];
            var edgeOut = new Vector3[12];
            float brimTop = float.MinValue;
            for (int k = 0; k < 12; k++)
            {
                float phi = k * 30f;
                float best = 0f;
                Vector3 bp = headC;
                for (int i = 0; i < body.Count; i++)
                {
                    if (body.Hat(i) < 0.9f) continue;
                    Vector3 p = body.P(i);
                    float dx = p.x - axis.x, dz = p.z - axis.z;
                    float ang = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                    if (Mathf.Abs(Mathf.DeltaAngle(ang, phi)) > 15f) continue;
                    float r = Mathf.Sqrt(dx * dx + dz * dz);
                    if (r > best) { best = r; bp = p; }
                }

                edge[k] = bp;
                edgeOut[k] = new Vector3(Mathf.Sin(phi * Mathf.Deg2Rad), 0f, Mathf.Cos(phi * Mathf.Deg2Rad));
                brimTop = Mathf.Max(brimTop, bp.y);
            }

            int id = 700;
            for (int k = 0; k < 12; k++)
            {
                for (int s = 0; s < 2; s++, id++)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, edgeOut[k]);
                    Vector3 root = edge[k] - edgeOut[k] * 0.06f + side * ((Hash(id) - 0.5f) * 0.25f);
                    Vector3 d = edgeOut[k] * 0.9f - Vector3.up * (0.15f + 0.25f * Hash(id + 1)) + side * ((Hash(id + 2) - 0.5f) * 0.6f);
                    Strand(hm, P(StrawCell(id)), root, d, 0.22f + 0.2f * Hash(id + 4), 0.03f, 0.004f);
                }
            }

            // rope band around the crown just above the brim
            float bandY = 0f;
            int bandN = 0;
            foreach (Vector3 e in edge) { bandY += e.y; bandN++; }
            bandY = bandY / bandN + 0.16f;
            var band = new Vector3[17];
            for (int k = 0; k <= 16; k++)
            {
                float phi = k * 22.5f;
                float best = 0.3f;
                for (int i = 0; i < body.Count; i++)
                {
                    if (body.Hat(i) < 0.9f) continue;
                    Vector3 p = body.P(i);
                    if (Mathf.Abs(p.y - bandY) > 0.06f) continue;
                    float dx = p.x - axis.x, dz = p.z - axis.z;
                    float r = Mathf.Sqrt(dx * dx + dz * dz);
                    if (r > 0.85f) continue; // crown, not brim
                    float ang = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                    if (Mathf.Abs(Mathf.DeltaAngle(ang, phi)) > 14f) continue;
                    best = Mathf.Max(best, r);
                }

                Vector3 o = new Vector3(Mathf.Sin(phi * Mathf.Deg2Rad), 0f, Mathf.Cos(phi * Mathf.Deg2Rad));
                band[k] = axis + Vector3.up * bandY + o * (best + 0.02f);
            }

            hm.Tube(P(Rope), band, 0.035f, 5, false);
            for (int k = 1; k <= 3; k++)
            {
                Vector3 a = band[k + 1];
                Vector3 o = (a - (axis + Vector3.up * bandY)).normalized;
                hm.Tube(E(HatRot), ProcMesh.Bezier(a + o * 0.02f, a + o * 0.03f + Vector3.up * 0.1f + Vector3.right * 0.04f,
                    a + o * 0.0f + Vector3.up * 0.18f - Vector3.right * 0.03f, a - o * 0.04f + Vector3.up * 0.28f, 6), 0.022f, 4, true, 0.006f);
            }

            pieces.Add(new Piece { Mesh = hm, Bone = f.Bone["Head"] });
            Report.Add("face: eyes at y=" + eyeY.ToString("F2") + ", mouth top " + mouthTop.ToString("F2") + ", face z " + faceZ.ToString("F2")
                + ", brim edge top " + brimTop.ToString("F2"));
        }

        // ------------------------------------------------------------------ the Cursed Harvest Hoe

        /// <summary>Separate (non-skinned) hoe parented to the right-hand bone, posed so the handle runs through the
        /// fist in the walk and rises forward past the shoulder with the blade hooking forward.</summary>
        private static MeshRenderer BuildWeapon(GameObject root, SkinnedMeshRenderer smr, Material propsMat, Material energyMat)
        {
            Transform hand = null, index1 = null, thumb1 = null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "mixamorig:RightHand") hand = t;
                else if (t.name == "mixamorig:RightHandIndex1") index1 = t;
                else if (t.name == "mixamorig:RightHandThumb1") thumb1 = t;
            }

            if (hand == null)
            {
                Report.Add("WARNING: no RightHand bone - weapon skipped");
                return null;
            }

            Transform old = hand.Find(WeaponName);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            AnimationClip walk = WalkClip();
            Animator animator = root.GetComponentInChildren<Animator>(true);
            Transform[] all = animator.GetComponentsInChildren<Transform>(true);
            var snapPos = new Vector3[all.Length];
            var snapRot = new Quaternion[all.Length];
            var snapScale = new Vector3[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                snapPos[i] = all[i].localPosition;
                snapRot[i] = all[i].localRotation;
                snapScale[i] = all[i].localScale;
            }

            walk.SampleAnimation(animator.gameObject, 0.3f);
            Vector3 fist = (hand.position + index1.position + thumb1.position) / 3f;
            // near-upright, leaning a little forward: the head of the hoe stands above the right shoulder, inside the
            // intro's portrait framing (a 45 deg lean put the blade off-screen)
            Vector3 d = root.transform.TransformDirection(new Vector3(0f, 0.94f, 0.34f).normalized);
            // blade hooks mostly forward, a little outward: it stays inside the intro's portrait framing, points at
            // the player menacingly, and reads as an L from the top-down gameplay camera and the kill orbit
            Vector3 blade = Vector3.ProjectOnPlane(root.transform.right * 0.35f + root.transform.forward * 0.85f, d).normalized;

            var go = new GameObject(WeaponName, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(hand, false);
            go.transform.position = fist;
            go.transform.rotation = Quaternion.LookRotation(blade, d);
            Vector3 ls = hand.lossyScale;
            go.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
            Vector3 lp = go.transform.localPosition;
            Quaternion lr = go.transform.localRotation;

            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                all[i].localPosition = snapPos[i];
                all[i].localRotation = snapRot[i];
                all[i].localScale = snapScale[i];
            }

            go.transform.localPosition = lp;
            go.transform.localRotation = lr;

            Mesh mesh = BuildHoeMesh();
            Mesh saved = SaveMesh(mesh, OutDir + "/Boss02_CursedHarvestHoe_Mesh.asset", "Boss02_CursedHarvestHoe_Mesh");
            go.GetComponent<MeshFilter>().sharedMesh = saved;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { propsMat, energyMat };
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.lightProbeUsage = LightProbeUsage.BlendProbes;
            go.layer = smr.gameObject.layer;
            Report.Add("hoe: " + saved.triangles.Length / 3 + " tris, on RightHand bone");
            return mr;
        }

        private static AnimationClip WalkClip()
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(WalkFbx))
            {
                if (o is AnimationClip c && !c.name.StartsWith("__preview"))
                {
                    return c;
                }
            }

            return null;
        }

        /// <summary>Hoe in its own frame: origin = grip, +Y = up the handle to the head, +Z = blade side. Metres.</summary>
        private static Mesh BuildHoeMesh()
        {
            var pm = new ProcMesh();
            const float butt = -1.15f, top = 2.75f;
            using (pm.At(new Vector3(0f, butt, 0f)))
            {
                pm.Cylinder(P(Wood), 0.088f, 0.076f, top - butt, 8);
            }

            // wood grain knots
            foreach (float y in new[] { 0.9f, 1.6f })
            {
                using (pm.At(new Vector3(0.06f, y, 0.03f), new Vector3(0f, 0f, 0f), new Vector3(0.6f, 1.6f, 0.6f)))
                {
                    pm.Sphere(P(WoodDark), 0.04f, 6, 4);
                }
            }

            using (pm.At(new Vector3(0f, butt + 0.03f, 0f)))
            {
                pm.Torus(P(Iron), 0.09f, 0.03f, 12, 4);
            }

            pm.Tube(P(Rope), ProcMesh.Helix(0.092f, 0.42f, 0.8f, 3.5f, 18), 0.022f, 4);
            pm.Tube(P(Rope), ProcMesh.Helix(0.09f, 2.05f, 2.42f, 3.5f, 18), 0.022f, 4);

            // socket collar
            using (pm.At(new Vector3(0f, top - 0.18f, 0f)))
            {
                pm.Cylinder(P(Iron), 0.13f, 0.12f, 0.36f, 8);
            }

            foreach (float y in new[] { top - 0.12f, top + 0.12f })
            {
                using (pm.At(new Vector3(0f, y, 0f)))
                {
                    pm.Torus(P(Rust), 0.135f, 0.03f, 12, 4);
                }
            }

            // blade: from the socket forward and down, flaring, slightly dished
            Vector3 broot = new Vector3(0f, top + 0.02f, 0.12f);
            Vector3 bd = new Vector3(0f, -0.3f, 0.95f).normalized; // ~72 deg off the handle, a real hoe hook
            Vector3 bn = Vector3.Cross(Vector3.right, bd); // outward face normal after flip
            System.Func<float, float, Vector3> blade = (u, v) =>
            {
                // narrow at the socket, flaring to a curved cutting edge (trapezoid, not a plank)
                float x = Mathf.Lerp(-0.5f, 0.5f, u) * Mathf.Lerp(0.38f, 0.66f, v);
                float edgeCurve = 0.1f * (1f - 4f * (u - 0.5f) * (u - 0.5f)) * v;
                return broot + bd * (0.86f * v + edgeCurve) + Vector3.right * x - bn * (0.05f * Mathf.Sin(Mathf.PI * u));
            };
            pm.Surface(P(Rust), blade, 8, 6, 0.07f, flip: true);
            // worn bright cutting edge
            pm.Surface(P(Iron), (u, v) => blade(u, 0.9f + 0.12f * v) - bn * 0.005f, 8, 1, 0.075f, flip: true);
            // neck plate joining socket and blade
            using (pm.At(broot + bd * 0.05f, Quaternion.LookRotation(bd, -bn), Vector3.one))
            {
                pm.Box(P(RustDark), new Vector3(0.3f, 0.09f, 0.22f));
            }

            Vector3 faceOut = -bn; // the face pointing away from the handle
            // dark cracks
            pm.Tube(P(RustDark), new[] { blade(0.62f, 0.25f) + faceOut * 0.012f, blade(0.7f, 0.5f) + faceOut * 0.012f, blade(0.64f, 0.72f) + faceOut * 0.012f }, 0.012f, 3);
            // necro energy veins down the blade
            foreach (float u0 in new[] { 0.22f, 0.45f })
            {
                var path = new Vector3[6];
                for (int k = 0; k < 6; k++)
                {
                    float v = Mathf.Lerp(0.12f, 0.86f, k / 5f);
                    float u = u0 + ((k % 2 == 0) ? 0.04f : -0.04f);
                    path[k] = blade(u, v) + faceOut * 0.014f;
                }

                pm.Tube(E(HoeLine), path, 0.018f, 4);
            }

            // runes on the socket
            for (int k = 0; k < 3; k++)
            {
                float a = k * 120f + 30f;
                Vector3 o = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                using (pm.At(new Vector3(0f, top + 0.02f, 0f) + o * 0.13f, Quaternion.LookRotation(o, Vector3.up), Vector3.one))
                {
                    pm.Box(E(HoeLine), new Vector3(0.05f, 0.14f, 0.02f));
                }
            }

            // two sub-meshes: props palette + energy palette (same cell UVs as the body)
            Mesh m = pm.ToMesh("hoe");
            Material[] keys = pm.Materials;
            var subs = new[] { new List<int>(), new List<int>() };
            Vector2[] uv = new Vector2[m.vertexCount];
            for (int s = 0; s < m.subMeshCount; s++)
            {
                KeyInfo(keys[s], out int target, out int cell);
                int slot = target == 2 ? 1 : 0;
                foreach (int t in m.GetTriangles(s))
                {
                    subs[slot].Add(t);
                    uv[t] = CellUv(cell);
                }
            }

            var outMesh = new Mesh { name = "Boss02_CursedHarvestHoe_Mesh" };
            outMesh.SetVertices(m.vertices);
            outMesh.SetNormals(m.normals);
            outMesh.uv = uv;
            outMesh.subMeshCount = 2;
            outMesh.SetTriangles(subs[0], 0);
            outMesh.SetTriangles(subs[1], 1);
            outMesh.RecalculateBounds();
            outMesh.RecalculateTangents();
            Object.DestroyImmediate(m);
            return outMesh;
        }

        // ------------------------------------------------------------------ intro idle: breathing + a roar

        private static void BuildIdle(GameObject root)
        {
            AnimationClip walk = WalkClip();
            if (walk == null)
            {
                Report.Add("idle: walk clip not found");
                return;
            }

            const float length = 3.4f;
            const int keys = 35;

            // Bone rotations at the walk's first frame, in prefab-root space: the roar is authored as root-space
            // rotations (arch back, chin up, shrug) and converted to each bone's own axes, because this rig's local
            // axes are not a clean pitch/roll (a local-X "pitch" on the spine swung the 4 m hoe sideways).
            Animator animator = root.GetComponentInChildren<Animator>(true);
            Transform[] all = animator.GetComponentsInChildren<Transform>(true);
            var snapPos = new Vector3[all.Length];
            var snapRot = new Quaternion[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                snapPos[i] = all[i].localPosition;
                snapRot[i] = all[i].localRotation;
            }

            walk.SampleAnimation(animator.gameObject, 0f);
            var worldRot = new Dictionary<string, Quaternion>();
            foreach (Transform t in all)
            {
                worldRot[t.name.Replace("mixamorig:", "")] = Quaternion.Inverse(root.transform.rotation) * t.rotation;
            }

            for (int i = 0; i < all.Length; i++)
            {
                all[i].localPosition = snapPos[i];
                all[i].localRotation = snapRot[i];
            }
            var idle = new AnimationClip { name = "Boss02_FarmOwner_IdleRoar", frameRate = 30f };
            var rotationPaths = new HashSet<string>();
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(walk))
            {
                if (b.propertyName.StartsWith("m_LocalRotation"))
                {
                    rotationPaths.Add(b.path);
                    continue;
                }

                AnimationCurve source = AnimationUtility.GetEditorCurve(walk, b);
                float value = source.Evaluate(0f);
                var curve = new AnimationCurve();
                for (int k = 0; k < keys; k++)
                {
                    float t = k * length / (keys - 1);
                    float v = value;
                    if (b.path.EndsWith("mixamorig:Hips") && b.propertyName == "m_LocalPosition.y")
                    {
                        v += Mathf.Abs(value) * 0.012f * Mathf.Sin(t / length * Mathf.PI * 4f);
                    }

                    curve.AddKey(t, v);
                }

                AnimationUtility.SetEditorCurve(idle, b, curve);
            }

            foreach (string path in rotationPaths)
            {
                var q0 = new Quaternion(Eval(walk, path, "m_LocalRotation.x"), Eval(walk, path, "m_LocalRotation.y"),
                    Eval(walk, path, "m_LocalRotation.z"), Eval(walk, path, "m_LocalRotation.w"));
                string bone = path.Substring(path.LastIndexOf('/') + 1).Replace("mixamorig:", "");
                var cx = new AnimationCurve();
                var cy = new AnimationCurve();
                var cz = new AnimationCurve();
                var cw = new AnimationCurve();
                for (int k = 0; k < keys; k++)
                {
                    float t = k * length / (keys - 1);
                    Quaternion w = worldRot.TryGetValue(bone, out Quaternion found) ? found : Quaternion.identity;
                    Quaternion local = Quaternion.Inverse(w) * Quaternion.Euler(IdleOffset(bone, t / length)) * w;
                    Quaternion q = q0 * local;
                    cx.AddKey(t, q.x);
                    cy.AddKey(t, q.y);
                    cz.AddKey(t, q.z);
                    cw.AddKey(t, q.w);
                }

                AnimationUtility.SetEditorCurve(idle, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.x"), cx);
                AnimationUtility.SetEditorCurve(idle, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.y"), cy);
                AnimationUtility.SetEditorCurve(idle, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.z"), cz);
                AnimationUtility.SetEditorCurve(idle, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.w"), cw);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(idle);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(idle, settings);
            idle.EnsureQuaternionContinuity();

            string clipPath = OutDir + "/Boss02_FarmOwner_IdleRoar.anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(idle, clipPath);
                existing = idle;
            }
            else
            {
                EditorUtility.CopySerialized(idle, existing);
                Object.DestroyImmediate(idle);
            }

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState state = null;
            foreach (ChildAnimatorState child in sm.states)
            {
                if (child.state.name == "Idle") state = child.state;
            }

            if (state == null)
            {
                state = sm.AddState("Idle", new Vector3(300f, 200f, 0f));
            }

            state.motion = existing;
            state.writeDefaultValues = true;
            EditorUtility.SetDirty(controller);
            Report.Add("idle (breath + roar, " + length + " s loop): " + clipPath + ", state 'Idle' on " + ControllerPath);
        }

        private static float Eval(AnimationClip clip, string path, string property)
        {
            AnimationCurve c = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), property));
            return c != null ? c.Evaluate(0f) : (property.EndsWith("w") ? 1f : 0f);
        }

        /// <summary>Heavy breathing all loop long plus one roar per loop (u = 0.42..0.85): the back arches, the chin
        /// comes up, the shoulders shrug and the free (left) arm spreads. Degrees in PREFAB-ROOT space (X = pitch,
        /// negative = lean back; Z = roll, positive lifts the boss's right side); BuildIdle converts them per bone.</summary>
        public static Vector3 IdleOffset(string bone, float u)
        {
            float ph = u * Mathf.PI * 2f;
            float roar = Mathf.Pow(Mathf.Sin(Mathf.Clamp01((u - 0.42f) / 0.43f) * Mathf.PI), 2f);
            float breath = Mathf.Sin(ph * 2f);
            switch (bone)
            {
                case "Spine": return new Vector3(1.2f * breath - 3f * roar, 0f, 0f);
                case "Spine1": return new Vector3(1.2f * Mathf.Sin(ph * 2f - 0.3f) - 3f * roar, 0f, 0f);
                case "Spine2": return new Vector3(1.6f * Mathf.Sin(ph * 2f - 0.6f) - 4f * roar, 0f, 0f);
                case "Neck": return new Vector3(-1f * Mathf.Sin(ph * 2f - 0.9f) - 5f * roar, 0f, 0f);
                case "Head": return new Vector3(1.5f * Mathf.Sin(ph * 2f - 1.2f) - 12f * roar, 2.5f * Mathf.Sin(ph), 0f);
                case "LeftShoulder": return new Vector3(0f, 0f, -2f * Mathf.Sin(ph * 2f - 0.4f) - 5f * roar);
                case "RightShoulder": return new Vector3(0f, 0f, 1.5f * Mathf.Sin(ph * 2f - 0.4f) + 2f * roar);
                case "LeftArm": return new Vector3(0f, 0f, -2.5f * Mathf.Sin(ph * 2f - 0.6f) - 12f * roar);
                default: return Vector3.zero; // the hoe arm keeps its grip pose
            }
        }
    }
}
