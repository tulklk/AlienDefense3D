using System.Collections.Generic;
using System.IO;
using AlienDefense.EditorTools.TowerModels;
using AlienDefense.Enemies;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlienDefense.EditorTools.Bosses
{
    /// <summary>Level 01 boss redesign, "ALIEN OVERLORD - The Necro Bio-Titan" (2026-11-15).
    ///
    /// The boss is a Tripo mesh rigged on Mixamo (28 bones, Walk + Attack clips). There is no Blender here and no
    /// paid generation, so the redesign is done on that mesh, keeping its rig, skin weights and animations:
    ///  1. Body re-proportioned in the bind pose (real vertex edits, weighted by the skin so every joint stays
    ///     smooth): belly pulled in (no more ball), waist narrowed, chest and shoulders broadened, arms, forearms,
    ///     hands and legs bulked up, head enlarged.
    ///  2. Skin texture regenerated from the Tripo bake: washed-out grey + red smears become mutated grey-green skin
    ///     with dark organic shadows and violet bruising, the brown rags become dark alien cloth; the unused Tripo
    ///     normal bake is wired back in for skin folds.
    ///  3. Bio-mechanical armour built procedurally and merged INTO the skinned mesh, each piece rigidly skinned to
    ///     its bone: layered pauldrons, conformal chest plate with the Necro energy core, segmented abdomen plates,
    ///     forearm bracers, knee pads and shin guards, cyan conduits, curved horns, glowing eyes and a brow ridge.
    ///     One renderer, three materials (skin, armour palette, emissive energy).
    ///  4. A procedural breathing Idle for the boss intro (BossIntroController plays an "Idle" state when present).
    ///  5. BossOverlordVisuals pulses the energy and turns it enraged on BossController.PhaseChanged.
    /// Gameplay is untouched: same prefab, collider, stats, path, phases, minions.
    ///
    /// Re-runnable; sources are never modified (the old mesh / material stay where they were for rollback).</summary>
    public static class Boss01OverlordBuilder
    {
        private const string PrefabPath = "Assets/_Game/Prefabs/Enemies/Enemy_Boss.prefab";
        private const string SourceMeshPath = "Assets/_Game/Models/Zombie/LowPoly/Enemy_Boss_LowPoly.asset";
        private const string TripoFolder = "Assets/_Game/Models/Zombie/Prefabs/BossLevel1/bossmodel/tripo_convert_2b99b395-9234-465e-9cf3-2dd32c4de928.fbm/";
        private const string SourceBaseColor = TripoFolder + "tripo_node_040d9213-9636-4ca7-a663-79da9de6d74b_BaseColor.png";
        private const string SourceNormal = TripoFolder + "tripo_node_040d9213-9636-4ca7-a663-79da9de6d74b_Normal_Bake.png";
        private const string ControllerPath = "Assets/_Game/Models/Zombie/Prefabs/BossLevel1/BossVariant_Walk.controller";
        private const string WalkFbx = "Assets/_Game/Models/Zombie/Prefabs/BossLevel1/BossWalk.fbx";
        private const string OutDir = "Assets/_Game/Models/Zombie/Bosses/Boss01_Overlord";

        // palette cells (8 x 8 px each in a 64 x 64 texture)
        private const int CellDark = 0, CellTrim = 1, CellPanel = 2, CellHorn = 3, CellEnergyPurple = 4, CellEnergyCyan = 5, CellEye = 6, CellRed = 7;
        private static readonly Color[] Palette =
        {
            Hex(0x303550), Hex(0x8894B8), Hex(0x7A3FB8), Hex(0x4A4466), Hex(0xA64DF0), Hex(0x45D9F5), Hex(0xB98CFF), Hex(0xC9515D),
        };

        private static readonly List<string> Report = new List<string>();

        [MenuItem("AlienDefense/Setup/Bosses/Build Alien Overlord (Level 01)")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Boss01Overlord] Leave Play mode first.");
                return;
            }

            Report.Clear();
            EnsureFolder(OutDir);
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                var source = AssetDatabase.LoadAssetAtPath<Mesh>(SourceMeshPath);
                var frame = new Frame(root.transform, smr, source);

                Vector3[] body = DeformBody(frame, source);
                Mesh mesh = Combine(frame, source, body);
                Mesh saved = SaveMesh(mesh, OutDir + "/Boss01_Overlord_Mesh.asset");

                Texture2D skin = BuildSkinTexture();
                Texture2D palette = BuildPalette();
                Material bodyMat = MakeMaterial("MAT_Boss01_Overlord_Skin", skin, 0f, 0.22f, false);
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(SourceNormal);
                if (normal != null && IsNormalMap(SourceNormal))
                {
                    bodyMat.SetTexture("_BumpMap", normal);
                    bodyMat.SetFloat("_BumpScale", 0.7f);
                    bodyMat.EnableKeyword("_NORMALMAP");
                    Report.Add("skin normal map: Tripo Normal_Bake (strength 0.7)");
                }

                Material armorMat = MakeMaterial("MAT_Boss01_Overlord_Armor", palette, 0.55f, 0.58f, false);
                Material energyMat = MakeMaterial("MAT_Boss01_Overlord_Energy", palette, 0f, 0.7f, true);

                smr.sharedMesh = saved;
                smr.sharedMaterials = new[] { bodyMat, armorMat, energyMat };
                // The original Tripo renderer bounds (root bone Hips space) + 15% for the horns and pauldrons.
                // Fixed numbers, not "current bounds + 15%", so re-running the builder never inflates them.
                smr.localBounds = new Bounds(new Vector3(1.5182514f, 0.65579987f, 2.9285412f), new Vector3(36.747963f, 39.238136f, 28.311102f) * 2f * 1.15f);
                smr.shadowCastingMode = ShadowCastingMode.Off;

                var visuals = root.GetComponent<BossOverlordVisuals>() ?? root.AddComponent<BossOverlordVisuals>();
                visuals.EditorSetup(smr, 2, root.GetComponent<BossController>(), root.GetComponent<EnemyController>());

                BuildIdle(root);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Report.Add("mesh: " + saved.vertexCount + " verts, " + (saved.triangles.Length / 3) + " tris, 3 sub-meshes (skin "
                    + saved.GetTriangles(0).Length / 3 + ", armour " + saved.GetTriangles(1).Length / 3 + ", energy " + saved.GetTriangles(2).Length / 3 + ")");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Boss01Overlord] built\n" + string.Join("\n", Report));
        }

        // =================================================================== frames

        /// <summary>Bind-pose geometry in a friendly "std" frame: Y up, +Z = the way the boss faces, metres.
        /// (The mesh itself lies in a rotated, 0.07-scaled node space.)</summary>
        private sealed class Frame
        {
            public readonly Matrix4x4 ToRoot, FromRoot;
            public readonly Dictionary<string, int> Bone = new Dictionary<string, int>();
            public readonly Vector3[] BonePos;

            public Frame(Transform root, SkinnedMeshRenderer smr, Mesh source)
            {
                ToRoot = root.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                FromRoot = ToRoot.inverse;
                Matrix4x4[] bind = source.bindposes;
                BonePos = new Vector3[smr.bones.Length];
                for (int i = 0; i < smr.bones.Length; i++)
                {
                    Bone[smr.bones[i].name.Replace("mixamorig:", "")] = i;
                    BonePos[i] = ToStdPoint((ToRoot * bind[i].inverse).MultiplyPoint3x4(Vector3.zero), false);
                }
            }

            // root (Z up, -Y front) <-> std (Y up, +Z front)
            private static Vector3 RootToStd(Vector3 v) => new Vector3(v.x, v.z, -v.y);
            private static Vector3 StdToRootV(Vector3 s) => new Vector3(s.x, -s.z, s.y);

            public Vector3 ToStdPoint(Vector3 meshOrRoot, bool fromMesh = true) => RootToStd(fromMesh ? ToRoot.MultiplyPoint3x4(meshOrRoot) : meshOrRoot);
            public Vector3 ToMeshPoint(Vector3 std) => FromRoot.MultiplyPoint3x4(StdToRootV(std));
            public Vector3 ToMeshNormal(Vector3 std) => FromRoot.MultiplyVector(StdToRootV(std)).normalized;
            public Vector3 Pos(string bone) => BonePos[Bone[bone]];
        }

        // =================================================================== 1. body proportions

        private static Vector3[] DeformBody(Frame f, Mesh source)
        {
            Vector3[] verts = source.vertices;
            BoneWeight[] weights = source.boneWeights;
            var std = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                std[i] = f.ToStdPoint(verts[i]);
            }

            var perBone = new System.Func<Vector3, Vector3>[f.BonePos.Length];
            foreach (KeyValuePair<string, int> pair in f.Bone)
            {
                string n = pair.Key;
                if (n == "Hips" || n == "Spine" || n == "Spine1" || n == "Spine2" || n == "LeftShoulder" || n == "RightShoulder" || n == "Neck")
                {
                    perBone[pair.Value] = p => Chest(Belly(p));
                }
                else if (n == "Head")
                {
                    Vector3 pivot = new Vector3(0f, f.Pos("Neck").y + 0.08f, f.Pos("Head").z);
                    perBone[pair.Value] = p => pivot + (p - pivot) * 1.14f;
                }
                else if (n.EndsWith("ForeArm"))
                {
                    string side = n.StartsWith("Left") ? "Left" : "Right";
                    Vector3 a = f.Pos(side + "ForeArm"), b = f.Pos(side + "Hand");
                    perBone[pair.Value] = p => Radial(p, a, b, 1.18f);
                }
                else if (n.EndsWith("Arm"))
                {
                    string side = n.StartsWith("Left") ? "Left" : "Right";
                    Vector3 a = f.Pos(side + "Arm"), b = f.Pos(side + "ForeArm");
                    perBone[pair.Value] = p => Radial(p, a, b, 1.12f);
                }
                else if (n.Contains("Hand"))
                {
                    Vector3 c = f.Pos(n.StartsWith("Left") ? "LeftHand" : "RightHand");
                    perBone[pair.Value] = p => c + (p - c) * 1.12f;
                }
                else if (n.EndsWith("UpLeg"))
                {
                    string side = n.StartsWith("Left") ? "Left" : "Right";
                    Vector3 a = f.Pos(side + "UpLeg"), b = f.Pos(side + "Leg");
                    perBone[pair.Value] = p => Radial(p, a, b, 1.12f);
                }
                else if (n.EndsWith("Leg"))
                {
                    string side = n.StartsWith("Left") ? "Left" : "Right";
                    Vector3 a = f.Pos(side + "Leg"), b = f.Pos(side + "Foot");
                    perBone[pair.Value] = p => Radial(p, a, b, 1.15f);
                }
                else if (n.EndsWith("Foot") || n.EndsWith("ToeBase"))
                {
                    string side = n.StartsWith("Left") ? "Left" : "Right";
                    Vector3 a = f.Pos(side + "Foot"), b = f.Pos(side + "ToeBase");
                    perBone[pair.Value] = p => Radial(p, a, b, 1.08f);
                }
            }

            var result = new Vector3[verts.Length];
            float moved = 0f;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = std[i];
                BoneWeight w = weights[i];
                Vector3 q = Vector3.zero;
                q += w.weight0 * Apply(perBone, w.boneIndex0, p);
                q += w.weight1 * Apply(perBone, w.boneIndex1, p);
                q += w.weight2 * Apply(perBone, w.boneIndex2, p);
                q += w.weight3 * Apply(perBone, w.boneIndex3, p);
                float total = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                q = total > 0.0001f ? q / total : p;
                moved = Mathf.Max(moved, (q - p).magnitude);
                result[i] = q; // std space; converted back in Combine
            }

            Report.Add("body re-proportioned in bind pose, max vertex move " + moved.ToString("F2") + " m");
            return result;
        }

        private static Vector3 Apply(System.Func<Vector3, Vector3>[] perBone, int bone, Vector3 p)
        {
            return bone >= 0 && bone < perBone.Length && perBone[bone] != null ? perBone[bone](p) : p;
        }

        /// <summary>Pulls the front of the gut in toward the spine (strongest at belly height) and narrows the waist.</summary>
        private static Vector3 Belly(Vector3 p)
        {
            const float axisZ = 0.15f;
            float bell = Mathf.Exp(-Mathf.Pow((p.y - 2.95f) / 0.55f, 2f));
            if (p.z > axisZ)
            {
                p.z = axisZ + (p.z - axisZ) * (1f - 0.30f * bell);
            }

            p.x *= 1f - 0.08f * Mathf.Exp(-Mathf.Pow((p.y - 3.05f) / 0.45f, 2f));
            return p;
        }

        /// <summary>Broadens the chest and shoulders and lifts the pecs a little.</summary>
        private static Vector3 Chest(Vector3 p)
        {
            float bell = Mathf.Exp(-Mathf.Pow((p.y - 4.0f) / 0.42f, 2f));
            p.x *= 1f + 0.09f * bell;
            if (p.z > 0f)
            {
                p.z *= 1f + 0.06f * bell;
            }

            return p;
        }

        /// <summary>Scales a point's distance from the bone segment a-b (thickens a limb without lengthening it).</summary>
        private static Vector3 Radial(Vector3 p, Vector3 a, Vector3 b, float scale)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            Vector3 q = a + ab * t;
            return q + (p - q) * scale;
        }

        // =================================================================== 3. armour

        private sealed class Piece
        {
            public ProcMesh Mesh;
            public int Bone;
        }

        private static readonly Material KeyDark = new Material(Shader.Find("Hidden/InternalErrorShader")) { name = "dark" };
        private static readonly Material KeyTrim = new Material(KeyDark) { name = "trim" };
        private static readonly Material KeyPanel = new Material(KeyDark) { name = "panel" };
        private static readonly Material KeyHorn = new Material(KeyDark) { name = "horn" };
        private static readonly Material KeyCore = new Material(KeyDark) { name = "core" };
        private static readonly Material KeyCyan = new Material(KeyDark) { name = "cyan" };
        private static readonly Material KeyEye = new Material(KeyDark) { name = "eye" };

        private static void KeyInfo(Material key, out int subMesh, out int cell)
        {
            if (key == KeyCore) { subMesh = 2; cell = CellEnergyPurple; return; }
            if (key == KeyCyan) { subMesh = 2; cell = CellEnergyCyan; return; }
            if (key == KeyEye) { subMesh = 2; cell = CellEye; return; }
            subMesh = 1;
            cell = key == KeyTrim ? CellTrim : key == KeyPanel ? CellPanel : key == KeyHorn ? CellHorn : CellDark;
        }

        /// <summary>Body surface sampling on the re-proportioned body (std space): the outermost point in a direction.</summary>
        private sealed class Body
        {
            private readonly Vector3[] _p;
            private readonly BoneWeight[] _w;

            public Body(Vector3[] p, BoneWeight[] w)
            {
                _p = p;
                _w = w;
            }

            /// <summary>Front-most z of the body near (x, y), from vertices whose main bone is in the set.</summary>
            public float FrontZ(float x, float y, float radius, HashSet<int> bones, float fallback)
            {
                float best = float.MinValue;
                for (int i = 0; i < _p.Length; i++)
                {
                    if (bones != null && !bones.Contains(_w[i].boneIndex0))
                    {
                        continue;
                    }

                    Vector3 p = _p[i];
                    if (Mathf.Abs(p.x - x) < radius && Mathf.Abs(p.y - y) < radius && p.z > best)
                    {
                        best = p.z;
                    }
                }

                return best > float.MinValue ? best : fallback;
            }

            public float TopY(float x, float z, float radius, HashSet<int> bones, float fallback)
            {
                float best = float.MinValue;
                for (int i = 0; i < _p.Length; i++)
                {
                    if (bones != null && !bones.Contains(_w[i].boneIndex0))
                    {
                        continue;
                    }

                    Vector3 p = _p[i];
                    if (Mathf.Abs(p.x - x) < radius && Mathf.Abs(p.z - z) < radius && p.y > best)
                    {
                        best = p.y;
                    }
                }

                return best > float.MinValue ? best : fallback;
            }

            /// <summary>Outermost skin radius around a limb axis (origin a, unit dir, unit up) near the cylindrical
            /// coordinate (t along the axis, theta from up towards cross(dir, up)).</summary>
            public float RadialMax(Vector3 a, Vector3 dir, Vector3 up, float t, float theta, HashSet<int> bones, float fallback)
            {
                Vector3 bi = Vector3.Cross(dir, up);
                float best = float.MinValue;
                for (int i = 0; i < _p.Length; i++)
                {
                    if (!bones.Contains(_w[i].boneIndex0))
                    {
                        continue;
                    }

                    Vector3 d = _p[i] - a;
                    float along = Vector3.Dot(d, dir);
                    if (Mathf.Abs(along - t) > 0.07f)
                    {
                        continue;
                    }

                    Vector3 radial = d - dir * along;
                    float ang = Mathf.Atan2(Vector3.Dot(radial, bi), Vector3.Dot(radial, up));
                    if (Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, theta * Mathf.Rad2Deg)) > 12f)
                    {
                        continue;
                    }

                    best = Mathf.Max(best, radial.magnitude);
                }

                return best > float.MinValue ? best : fallback;
            }

            /// <summary>Average distance of the bone's vertices from the segment a-b (limb radius).</summary>
            public float LimbRadius(int bone, Vector3 a, Vector3 b)
            {
                float sum = 0f;
                int count = 0;
                Vector3 ab = b - a;
                for (int i = 0; i < _p.Length; i++)
                {
                    if (_w[i].boneIndex0 != bone)
                    {
                        continue;
                    }

                    float t = Mathf.Clamp01(Vector3.Dot(_p[i] - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                    sum += (_p[i] - (a + ab * t)).magnitude;
                    count++;
                }

                return count > 0 ? sum / count : 0.3f;
            }
        }

        private static HashSet<int> Bones(Frame f, params string[] names)
        {
            var set = new HashSet<int>();
            foreach (string n in names)
            {
                if (f.Bone.TryGetValue(n, out int i))
                {
                    set.Add(i);
                }
            }

            return set;
        }

        private static List<Piece> BuildArmor(Frame f, Body body)
        {
            var pieces = new List<Piece>();
            HashSet<int> chestBones = Bones(f, "Spine2", "Spine1", "LeftShoulder", "RightShoulder", "Neck");
            HashSet<int> bellyBones = Bones(f, "Spine", "Spine1", "Hips", "Spine2");
            HashSet<int> headBones = Bones(f, "Head");

            // ---- chest plate + Necro core (Spine2)
            {
                var pm = new ProcMesh();
                float y0 = 3.5f, y1 = 4.32f, halfW = 0.74f;
                var grid = SampleFront(body, chestBones, -halfW, halfW, y0, y1, 14, 10, 0.05f);
                pm.Surface(KeyDark, (u, v) => GridPoint(grid, u, v, halfW, y0, y1, taper: true), 14, 10, 0.07f);
                // trim along the top and bottom edges
                pm.Tube(KeyTrim, EdgePath(grid, halfW, y0, y1, top: true), 0.04f, 6);
                pm.Tube(KeyTrim, EdgePath(grid, halfW, y0, y1, top: false), 0.04f, 6);
                // purple side panels
                foreach (float s in new[] { -1f, 1f })
                {
                    float x0 = s * 0.38f, x1 = s * 0.66f;
                    pm.Surface(KeyPanel, (u, v) =>
                    {
                        float x = Mathf.Lerp(x0, x1, u), y = Mathf.Lerp(3.62f, 4.18f - 0.12f * u, v);
                        return new Vector3(x, y, Sample(grid, x, y, halfW, y0, y1) + 0.075f);
                    }, 4, 5, 0.03f, flip: s < 0f);
                }

                float coreY = 3.92f, coreZ = Sample(grid, 0f, coreY, halfW, y0, y1) + 0.08f;
                using (pm.At(new Vector3(0f, coreY, coreZ), new Vector3(90f, 0f, 0f)))
                {
                    pm.Torus(KeyTrim, 0.27f, 0.065f, 28, 8);
                    pm.Torus(KeyPanel, 0.38f, 0.035f, 28, 6);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f + 30f;
                        using (pm.At(Quaternion.Euler(0f, a, 0f) * new Vector3(0.38f, 0f, 0f), new Vector3(0f, -a, 0f)))
                        {
                            pm.Box(KeyTrim, new Vector3(0.12f, 0.08f, 0.07f));
                        }
                    }
                }

                using (pm.At(new Vector3(0f, coreY, coreZ + 0.02f), Vector3.zero, new Vector3(1f, 1f, 0.55f)))
                {
                    pm.Sphere(KeyCore, 0.22f, 16, 10);
                }

                // cyan conduits from the core up over the collarbones
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 a = new Vector3(s * 0.27f, coreY + 0.05f, coreZ - 0.02f);
                    Vector3 d = new Vector3(s * 0.95f, 4.32f, 0.15f);
                    pm.Tube(KeyCyan, ProcMesh.Bezier(a, a + new Vector3(s * 0.25f, 0.18f, 0.06f), d + new Vector3(-s * 0.15f, 0.05f, 0.3f), d, 12), 0.045f, 6);
                }

                pieces.Add(new Piece { Mesh = pm, Bone = f.Bone["Spine2"] });
            }

            // ---- segmented abdomen plates (Spine1 upper, Spine lower)
            foreach ((string bone, float y0, float y1, float halfW) in new[] { ("Spine1", 3.12f, 3.46f, 0.6f), ("Spine", 2.7f, 3.08f, 0.56f) })
            {
                var pm = new ProcMesh();
                var grid = SampleFront(body, bellyBones, -halfW, halfW, y0, y1, 12, 5, 0.04f);
                pm.Surface(KeyDark, (u, v) => GridPoint(grid, u, v, halfW, y0, y1, taper: true), 12, 5, 0.06f);
                pm.Tube(KeyTrim, EdgePath(grid, halfW, y0, y1, top: false), 0.032f, 6);
                // purple centre strip
                pm.Surface(KeyPanel, (u, v) =>
                {
                    float x = Mathf.Lerp(-0.13f, 0.13f, u), y = Mathf.Lerp(y0 + 0.05f, y1 - 0.05f, v);
                    return new Vector3(x, y, Sample(grid, x, y, halfW, y0, y1) + 0.065f);
                }, 3, 3, 0.02f);
                pieces.Add(new Piece { Mesh = pm, Bone = f.Bone[bone] });
            }

            // ---- pauldrons (upper arm), forearm bracers, knee pads, shin guards
            foreach (string side in new[] { "Left", "Right" })
            {
                float s = side == "Left" ? -1f : 1f;
                Vector3 arm = f.Pos(side + "Arm"), fore = f.Pos(side + "ForeArm"), hand = f.Pos(side + "Hand");
                HashSet<int> shoulderBones = Bones(f, side + "Arm", side + "Shoulder");
                float top = body.TopY(arm.x, arm.z, 0.35f, shoulderBones, arm.y + 0.4f);

                // Pauldron: three overlapping curved plates stepping down over the shoulder like a roof. Rigid to
                // the clavicle (Shoulder bone), so it stays ON the shoulder when the arm hangs in the walk instead
                // of swinging round to the side (a dome on the upper-arm bone read as a black egg).
                var pm = new ProcMesh();
                HashSet<int> capeBones = Bones(f, side + "Shoulder", side + "Arm", "Spine2", "Neck");
                Material[] layer = { KeyDark, KeyPanel, KeyDark };
                Vector3[,] topPlate = null;
                for (int k = 2; k >= 0; k--)
                {
                    // each plate hugs the real shoulder surface (sampled + smoothed) and is lifted clear of it,
                    // the lower ones further out and lower, so they overlap like roof tiles
                    const int Nu = 10, Nv = 5;
                    float halfZ = 0.52f - 0.05f * k, x0 = 0.74f + 0.16f * k, x1 = 1.2f + 0.12f * k, lift = 0.07f + 0.02f * k;
                    var grid = new Vector3[Nu + 1, Nv + 1];
                    for (int i = 0; i <= Nu; i++)
                    {
                        for (int j = 0; j <= Nv; j++)
                        {
                            float z = arm.z + Mathf.Lerp(-halfZ, halfZ, i / (float)Nu) * Mathf.Lerp(1f, 0.85f, j / (float)Nv);
                            float x = s * Mathf.Lerp(x0, x1, j / (float)Nv);
                            float design = top - 0.1f * k - 0.3f * Mathf.Pow(j / (float)Nv, 1.4f);
                            float skin = body.TopY(x, z, 0.1f, capeBones, design - lift);
                            grid[i, j] = new Vector3(x, Mathf.Max(design, skin + lift), z);
                        }
                    }

                    for (int pass = 0; pass < 2; pass++)
                    {
                        var copy = (Vector3[,])grid.Clone();
                        for (int i = 0; i <= Nu; i++)
                        {
                            for (int j = 0; j <= Nv; j++)
                            {
                                float sum = 0f;
                                int n = 0;
                                for (int di = -1; di <= 1; di++)
                                {
                                    for (int dj = -1; dj <= 1; dj++)
                                    {
                                        int a = i + di, b = j + dj;
                                        if (a < 0 || b < 0 || a > Nu || b > Nv) continue;
                                        sum += copy[a, b].y;
                                        n++;
                                    }
                                }

                                grid[i, j].y = Mathf.Max(copy[i, j].y, sum / n); // smooth upward only: never sink into the skin
                            }
                        }
                    }

                    var g = grid;
                    pm.Surface(layer[k], (u, v) => g[Mathf.RoundToInt(u * Nu), Mathf.RoundToInt(v * Nv)], Nu, Nv, 0.055f, flip: s < 0f);
                    var rim = new Vector3[Nu + 1];
                    for (int i = 0; i <= Nu; i++) rim[i] = g[i, Nv];
                    pm.Tube(KeyTrim, rim, 0.03f, 5);
                    if (k == 0) topPlate = g;
                }

                // cyan seam along the top plate (the spikes sit on the deltoid cap below)
                {
                    var seam = new Vector3[6];
                    for (int j = 0; j <= 5; j++) seam[j] = topPlate[5, j] + Vector3.up * 0.035f;
                    pm.Tube(KeyCyan, seam, 0.022f, 5);
                }

                pieces.Add(new Piece { Mesh = pm, Bone = f.Bone[side + "Shoulder"] });

                // Deltoid cap: two plates wrapped over the top of the upper arm (the outside once the arm hangs),
                // conformal to the sampled skin. Rigid to the Arm bone so it swings with the arm.
                {
                    var dm = new ProcMesh();
                    Vector3 adir = (fore - arm).normalized;
                    Vector3 aup = Vector3.ProjectOnPlane(Vector3.up, adir).normalized;
                    Vector3 abi = Vector3.Cross(adir, aup);
                    HashSet<int> upperArm = Bones(f, side + "Arm", side + "Shoulder");
                    float armLen = Vector3.Distance(arm, fore);
                    (float t0, float t1, float lift, Material mat, float arc)[] caps =
                    {
                        (0.3f * armLen, 0.72f * armLen, 0.05f, KeyPanel, 70f),
                        (-0.06f * armLen, 0.4f * armLen, 0.11f, KeyDark, 78f),
                    };
                    Vector3[,] outer = null;
                    foreach (var c in caps)
                    {
                        const int Nu = 10, Nv = 4;
                        var rad = new float[Nu + 1, Nv + 1];
                        float fallback = body.LimbRadius(f.Bone[side + "Arm"], arm, fore);
                        for (int i = 0; i <= Nu; i++)
                        {
                            for (int j = 0; j <= Nv; j++)
                            {
                                float th = Mathf.Lerp(-c.arc, c.arc, i / (float)Nu) * Mathf.Deg2Rad;
                                float t = Mathf.Lerp(c.t0, c.t1, j / (float)Nv);
                                rad[i, j] = body.RadialMax(arm, adir, aup, t, th, upperArm, fallback) + c.lift;
                            }
                        }

                        // smooth upward so the plate reads as one clean shell
                        for (int pass = 0; pass < 2; pass++)
                        {
                            var copy = (float[,])rad.Clone();
                            for (int i = 0; i <= Nu; i++)
                            {
                                for (int j = 0; j <= Nv; j++)
                                {
                                    float sum = 0f;
                                    int n = 0;
                                    for (int di = -1; di <= 1; di++)
                                    {
                                        for (int dj = -1; dj <= 1; dj++)
                                        {
                                            int a2 = i + di, b2 = j + dj;
                                            if (a2 < 0 || b2 < 0 || a2 > Nu || b2 > Nv) continue;
                                            sum += copy[a2, b2];
                                            n++;
                                        }
                                    }

                                    rad[i, j] = Mathf.Max(copy[i, j], sum / n);
                                }
                            }
                        }

                        var g = new Vector3[Nu + 1, Nv + 1];
                        for (int i = 0; i <= Nu; i++)
                        {
                            for (int j = 0; j <= Nv; j++)
                            {
                                float th = Mathf.Lerp(-c.arc, c.arc, i / (float)Nu) * Mathf.Deg2Rad;
                                float t = Mathf.Lerp(c.t0, c.t1, j / (float)Nv);
                                g[i, j] = arm + adir * t + (Mathf.Cos(th) * aup + Mathf.Sin(th) * abi) * rad[i, j];
                            }
                        }

                        var gg = g;
                        // u = theta, v = along: cross(dP/dtheta, dP/dt) points outward (see bracer note)
                        dm.Surface(c.mat, (u, v) => gg[Mathf.RoundToInt(u * Nu), Mathf.RoundToInt(v * Nv)], Nu, Nv, 0.05f);
                        var rim = new Vector3[Nu + 1];
                        for (int i = 0; i <= Nu; i++) rim[i] = g[i, Nv];
                        dm.Tube(KeyTrim, rim, 0.032f, 5);
                        outer = g;
                    }

                    var seam = new Vector3[5];
                    for (int j = 0; j <= 4; j++) seam[j] = outer[5, j] + aup * 0.03f;
                    dm.Tube(KeyCyan, seam, 0.022f, 5);
                    foreach (int i in new[] { 2, 8 })
                    {
                        Vector3 sp = outer[i, 2];
                        Vector3 outward = (sp - (arm + adir * Vector3.Dot(sp - arm, adir))).normalized;
                        using (dm.At(sp - outward * 0.02f, Quaternion.FromToRotation(Vector3.up, (outward + aup * 0.4f).normalized), Vector3.one))
                        {
                            dm.Cylinder(KeyHorn, 0.08f, 0f, 0.36f, 7);
                        }
                    }

                    pieces.Add(new Piece { Mesh = dm, Bone = f.Bone[side + "Arm"] });
                }

                // Bracer: an open shell over the back and sides of the forearm (not a closed barrel), hugging the limb.
                var br = new ProcMesh();
                float r = body.LimbRadius(f.Bone[side + "ForeArm"], fore, hand) * 0.96f + 0.03f;
                Vector3 dir = (hand - fore).normalized;
                Vector3 up = Vector3.ProjectOnPlane(Vector3.up, dir).normalized;
                Vector3 bi = Vector3.Cross(dir, up);
                Vector3 start = fore + dir * 0.1f;
                float len = Mathf.Min(0.34f, Vector3.Distance(fore, hand) * 0.5f);
                const float Arc = 125f * Mathf.Deg2Rad;
                System.Func<float, float, Vector3> shell = (u, v) =>
                {
                    float a = Mathf.Lerp(-Arc, Arc, u);
                    float rr = r * Mathf.Lerp(1f, 1.07f, v);
                    return start + dir * (len * v) + (Mathf.Cos(a) * up + Mathf.Sin(a) * bi) * rr;
                };
                br.Surface(KeyDark, shell, 12, 3, 0.04f);
                foreach (float v in new[] { 0f, 1f })
                {
                    var ring = new Vector3[13];
                    for (int i = 0; i <= 12; i++) ring[i] = shell(i / 12f, v);
                    br.Tube(KeyTrim, ring, 0.028f, 5);
                }

                br.Tube(KeyCyan, new[] { shell(0.5f, 0.12f) + up * 0.03f, shell(0.5f, 0.88f) + up * 0.03f }, 0.022f, 5);
                pieces.Add(new Piece { Mesh = br, Bone = f.Bone[side + "ForeArm"] });

                // knee pad + shin guard (Leg)
                Vector3 knee = f.Pos(side + "Leg"), foot = f.Pos(side + "Foot");
                HashSet<int> legBones = Bones(f, side + "Leg", side + "UpLeg");
                float kneeZ = body.FrontZ(knee.x, knee.y, 0.2f, legBones, knee.z + 0.35f);
                var kp = new ProcMesh();
                Vector2[] cap = { new Vector2(0.27f, 0f), new Vector2(0.255f, 0.07f), new Vector2(0.18f, 0.15f), new Vector2(0f, 0.19f) };
                using (kp.At(new Vector3(knee.x, knee.y + 0.05f, kneeZ - 0.08f), new Vector3(90f, 0f, 0f), new Vector3(0.9f, 1f, 1.25f)))
                {
                    kp.Lathe(KeyDark, cap, 16);
                    kp.Torus(KeyTrim, 0.265f, 0.035f, 18, 6);
                    using (kp.At(new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(1f, 0.6f, 1f))) kp.Sphere(KeyPanel, 0.1f, 10, 6);
                }

                HashSet<int> shinBones = Bones(f, side + "Leg");
                float sy0 = foot.y + 0.25f, sy1 = knee.y - 0.18f, halfW = 0.22f;
                var sgrid = SampleFront(body, shinBones, knee.x - halfW, knee.x + halfW, sy0, sy1, 6, 6, 0.03f, xCentre: knee.x);
                kp.Surface(KeyDark, (u, v) => GridPoint(sgrid, u, v, halfW, sy0, sy1, taper: false, xCentre: knee.x), 6, 6, 0.05f);
                kp.Tube(KeyCyan, new[]
                {
                    new Vector3(knee.x, sy0 + 0.05f, Sample(sgrid, knee.x, sy0 + 0.05f, halfW, sy0, sy1, knee.x) + 0.06f),
                    new Vector3(knee.x, sy1 - 0.05f, Sample(sgrid, knee.x, sy1 - 0.05f, halfW, sy0, sy1, knee.x) + 0.06f),
                }, 0.02f, 5);
                pieces.Add(new Piece { Mesh = kp, Bone = f.Bone[side + "Leg"] });
            }

            // ---- head: horns, eyes, brow ridge
            {
                var hm = new ProcMesh();
                Vector3 head = f.Pos("Head");
                float headTop = body.TopY(0f, head.z, 0.4f, headBones, head.y + 1f);
                float eyeY = head.y + (headTop - head.y) * 0.40f; // in the original eye sockets
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 root = new Vector3(s * 0.34f, headTop - 0.16f, head.z - 0.05f);
                    hm.Tube(KeyHorn, ProcMesh.Bezier(root, root + new Vector3(s * 0.25f, 0.18f, 0f), root + new Vector3(s * 0.45f, 0.42f, -0.18f), root + new Vector3(s * 0.38f, 0.62f, -0.36f), 10), 0.13f, 8, true, 0.01f);

                    float ex = s * 0.16f;
                    float ez = body.FrontZ(ex, eyeY, 0.1f, headBones, head.z + 0.5f);
                    using (hm.At(new Vector3(ex, eyeY, ez - 0.08f), new Vector3(0f, 0f, s * 14f), new Vector3(1.2f, 0.78f, 0.7f)))
                    {
                        hm.Sphere(KeyEye, 0.115f, 14, 8);
                    }

                    // brow: angled bar above each eye, low towards the middle (an angry V)
                    Vector3 b0 = new Vector3(s * 0.38f, eyeY + 0.17f, ez - 0.1f), b1 = new Vector3(s * 0.05f, eyeY + 0.08f, ez + 0.02f);
                    hm.Tube(KeyHorn, ProcMesh.Bezier(b0, b0 + new Vector3(-s * 0.1f, 0.0f, 0.06f), b1 + new Vector3(s * 0.08f, 0.02f, 0.02f), b1, 8), 0.055f, 6);
                }

                pieces.Add(new Piece { Mesh = hm, Bone = f.Bone["Head"] });
                Report.Add("eyes at y=" + eyeY.ToString("F2") + ", head top " + headTop.ToString("F2"));
            }

            return pieces;
        }

        /// <summary>Front surface heights on a grid (x across, y up), smoothed so plates sit as clean curved shells.</summary>
        private static float[,] SampleFront(Body body, HashSet<int> bones, float x0, float x1, float y0, float y1, int nx, int ny, float lift, float xCentre = 0f)
        {
            var g = new float[nx + 1, ny + 1];
            float fallback = 0.6f;
            for (int i = 0; i <= nx; i++)
            {
                for (int j = 0; j <= ny; j++)
                {
                    float x = Mathf.Lerp(x0, x1, i / (float)nx);
                    float y = Mathf.Lerp(y0, y1, j / (float)ny);
                    g[i, j] = body.FrontZ(x, y, 0.16f, bones, fallback) + lift;
                }
            }

            for (int pass = 0; pass < 3; pass++)
            {
                var s = (float[,])g.Clone();
                for (int i = 0; i <= nx; i++)
                {
                    for (int j = 0; j <= ny; j++)
                    {
                        float sum = 0f;
                        int c = 0;
                        for (int di = -1; di <= 1; di++)
                        {
                            for (int dj = -1; dj <= 1; dj++)
                            {
                                int a = i + di, b = j + dj;
                                if (a < 0 || b < 0 || a > nx || b > ny) continue;
                                sum += s[a, b];
                                c++;
                            }
                        }

                        g[i, j] = sum / c;
                    }
                }
            }

            return g;
        }

        private static float Sample(float[,] g, float x, float y, float halfW, float y0, float y1, float xCentre = 0f)
        {
            int nx = g.GetLength(0) - 1, ny = g.GetLength(1) - 1;
            float u = Mathf.Clamp01((x - (xCentre - halfW)) / (2f * halfW)) * nx;
            float v = Mathf.Clamp01((y - y0) / (y1 - y0)) * ny;
            int i = Mathf.Min((int)u, nx - 1), j = Mathf.Min((int)v, ny - 1);
            float fu = u - i, fv = v - j;
            return Mathf.Lerp(Mathf.Lerp(g[i, j], g[i + 1, j], fu), Mathf.Lerp(g[i, j + 1], g[i + 1, j + 1], fu), fv);
        }

        private static Vector3 GridPoint(float[,] g, float u, float v, float halfW, float y0, float y1, bool taper, float xCentre = 0f)
        {
            float x = xCentre + Mathf.Lerp(-halfW, halfW, u);
            float y = Mathf.Lerp(y0, y1, v);
            if (taper)
            {
                // corners pulled in: a shield shape rather than a rectangle
                float edge = Mathf.Abs(u - 0.5f) * 2f;
                y = Mathf.Lerp(y0 + 0.08f * edge * edge, y1 - 0.12f * edge * edge, v);
            }

            return new Vector3(x, y, Sample(g, x, y, halfW, y0, y1, xCentre));
        }

        private static Vector3[] EdgePath(float[,] g, float halfW, float y0, float y1, bool top)
        {
            var path = new Vector3[13];
            for (int i = 0; i < path.Length; i++)
            {
                float u = i / 12f;
                Vector3 p = GridPoint(g, u, top ? 1f : 0f, halfW, y0, y1, taper: true);
                path[i] = p + new Vector3(0f, 0f, 0.02f);
            }

            return path;
        }

        // =================================================================== combine into one skinned mesh

        private static Mesh Combine(Frame f, Mesh source, Vector3[] bodyStd)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var subs = new[] { new List<int>(), new List<int>(), new List<int>() };

            Vector3[] srcNormals = source.normals;
            Vector2[] srcUv = source.uv;
            BoneWeight[] srcW = source.boneWeights;
            for (int i = 0; i < bodyStd.Length; i++)
            {
                verts.Add(f.ToMeshPoint(bodyStd[i]));
                normals.Add(srcNormals.Length > i ? srcNormals[i] : Vector3.up);
                uvs.Add(srcUv.Length > i ? srcUv[i] : Vector2.zero);
                weights.Add(srcW[i]);
            }

            for (int s = 0; s < source.subMeshCount; s++)
            {
                subs[0].AddRange(source.GetTriangles(s));
            }

            var body = new Body(bodyStd, srcW);
            foreach (Piece piece in BuildArmor(f, body))
            {
                Mesh m = piece.Mesh.ToMesh("piece");
                Material[] keys = piece.Mesh.Materials;
                Vector3[] pv = m.vertices;
                Vector3[] pn = m.normals;
                int baseIndex = verts.Count;
                var cellOf = new int[pv.Length];
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    KeyInfo(keys[s], out int target, out int cell);
                    foreach (int t in m.GetTriangles(s))
                    {
                        cellOf[t] = cell;
                        subs[target].Add(baseIndex + t);
                    }
                }

                for (int i = 0; i < pv.Length; i++)
                {
                    verts.Add(f.ToMeshPoint(pv[i]));
                    normals.Add(f.ToMeshNormal(pn[i]));
                    int cell = cellOf[i];
                    uvs.Add(new Vector2(((cell % 8) * 8 + 4) / 64f, ((cell / 8) * 8 + 4) / 64f));
                    weights.Add(new BoneWeight { boneIndex0 = piece.Bone, weight0 = 1f });
                }

                Object.DestroyImmediate(m);
            }

            var mesh = new Mesh { name = "Boss01_Overlord_Mesh" };
            if (verts.Count > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = source.bindposes;
            mesh.subMeshCount = 3;
            for (int s = 0; s < 3; s++)
            {
                mesh.SetTriangles(subs[s], s);
            }

            mesh.RecalculateBounds();
            mesh.RecalculateTangents(); // the skin uses the Tripo normal bake
            return mesh;
        }

        private static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            // Rewrite through the Mesh API (not CopySerialized): when the vertex count changes, CopySerialized leaves
            // the live skinned renderers with stale GPU buffers ("mesh data size and vertex stride" errors).
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.vertices = mesh.vertices;
            existing.normals = mesh.normals;
            existing.tangents = mesh.tangents;
            existing.uv = mesh.uv;
            existing.boneWeights = mesh.boneWeights;
            existing.bindposes = mesh.bindposes;
            existing.subMeshCount = mesh.subMeshCount;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                existing.SetTriangles(mesh.GetTriangles(s), s);
            }

            existing.bounds = mesh.bounds;
            existing.name = "Boss01_Overlord_Mesh";
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        // =================================================================== 2. textures + materials

        /// <summary>Re-paints the Tripo bake into the Necro Bio-Titan palette: classifies each pixel as skin, blood or
        /// cloth by hue / saturation (soft weights, no hard seams) and maps its brightness onto a new colour ramp with
        /// more contrast.</summary>
        private static Texture2D BuildSkinTexture()
        {
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            src.LoadImage(File.ReadAllBytes(SourceBaseColor));
            Color[] px = src.GetPixels();
            Color skinDark = Hex(0x354B50), skinMid = Hex(0x869E93), skinLight = Hex(0xB9CEC2);
            Color bruise = Hex(0x4C3A66), red = Hex(0xC9515D);
            Color clothDark = Hex(0x1E2238), clothLight = Hex(0x5A6288);
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                Color.RGBToHSV(c, out float h, out float s, out float v);
                float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
                float t = Mathf.Clamp01((lum - 0.3f) / 0.55f);
                t = t * t * (3f - 2f * t);

                float redHue = Mathf.Clamp01(1f - Mathf.Min(Mathf.Abs(h), Mathf.Abs(h - 1f)) / 0.06f);
                float wRed = redHue * Mathf.Clamp01((s - 0.28f) / 0.2f);
                float brownHue = Mathf.Clamp01(1f - Mathf.Abs(h - 0.08f) / 0.06f);
                float wCloth = brownHue * Mathf.Clamp01((s - 0.12f) / 0.15f) * Mathf.Clamp01((0.8f - v) / 0.2f) * (1f - wRed);
                float wSkin = Mathf.Clamp01(1f - wRed - wCloth);

                Color skin = t < 0.5f ? Color.Lerp(skinDark, skinMid, t * 2f) : Color.Lerp(skinMid, skinLight, (t - 0.5f) * 2f);
                Color blood = Color.Lerp(Color.Lerp(bruise, skinDark, 0.35f), red, 0.18f) * Mathf.Lerp(0.8f, 1.1f, t);
                Color cloth = Color.Lerp(clothDark, clothLight, t);
                Color o = skin * wSkin + blood * wRed + cloth * wCloth;
                o.a = 1f;
                px[i] = o;
            }

            var dst = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
            dst.SetPixels(px);
            dst.Apply();
            string path = OutDir + "/T_Boss01_Overlord_Skin.png";
            File.WriteAllBytes(path, dst.EncodeToPNG());
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(dst);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
            Report.Add("skin texture: " + path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D BuildPalette()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            var px = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    int cell = (y / 8) * 8 + x / 8;
                    px[y * 64 + x] = cell < Palette.Length ? Palette[cell] : Palette[0];
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            string path = OutDir + "/T_Boss01_Overlord_Palette.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material MakeMaterial(string name, Texture2D baseMap, float metallic, float smoothness, bool energy)
        {
            string path = OutDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            // The energy parts (eyes, core, conduits) use URP Unlit with an HDR base colour instead of Lit + _EMISSION:
            // no shader keyword to lose (the Lit emission keyword was once found switched off in the Editor, which
            // would ship a boss with dead eyes if saved), no lighting cost, and >1 values still feed bloom.
            // BossOverlordVisuals drives that HDR colour per frame through a MaterialPropertyBlock.
            Shader shader = Shader.Find(energy ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.shader = shader;
            mat.shaderKeywords = new string[0];
            mat.SetTexture("_BaseMap", baseMap);
            if (energy)
            {
                mat.SetColor("_BaseColor", new Color(1.25f, 1.2f, 2.4f, 1f));
            }
            else
            {
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetTexture("_BumpMap", null);
                mat.SetColor("_EmissionColor", Color.black);
            }

            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static bool IsNormalMap(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                return false;
            }

            if (importer.textureType != TextureImporterType.NormalMap)
            {
                // the Tripo folder is the project's own generated asset; marking its normal bake as a normal map is safe
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }

            return true;
        }

        // =================================================================== 4. idle

        /// <summary>A breathing idle made from the walk's standing frame: heavy chest rise, shoulders and arms
        /// swaying, head bobbing - looped, and added to the boss controller as "Idle" (only used by the intro).</summary>
        private static void BuildIdle(GameObject root)
        {
            AnimationClip walk = null;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(WalkFbx))
            {
                if (o is AnimationClip c && !c.name.StartsWith("__preview"))
                {
                    walk = c;
                }
            }

            if (walk == null)
            {
                Report.Add("idle: walk clip not found");
                return;
            }

            const float length = 2.6f;
            const int keys = 27;
            var idle = new AnimationClip { name = "Boss01_Overlord_IdleBreath", frameRate = 30f };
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
                        v += 0.35f * Mathf.Sin(t / length * Mathf.PI * 4f); // breathing bob
                    }

                    curve.AddKey(t, v);
                }

                AnimationUtility.SetEditorCurve(idle, b, curve);
            }

            foreach (string path in rotationPaths)
            {
                var q0 = new Quaternion(
                    Eval(walk, path, "m_LocalRotation.x"), Eval(walk, path, "m_LocalRotation.y"),
                    Eval(walk, path, "m_LocalRotation.z"), Eval(walk, path, "m_LocalRotation.w"));
                string bone = path.Substring(path.LastIndexOf('/') + 1).Replace("mixamorig:", "");
                var cx = new AnimationCurve();
                var cy = new AnimationCurve();
                var cz = new AnimationCurve();
                var cw = new AnimationCurve();
                for (int k = 0; k < keys; k++)
                {
                    float t = k * length / (keys - 1);
                    float ph = t / length * Mathf.PI * 2f;
                    Quaternion q = q0 * Quaternion.Euler(Breath(bone, ph));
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

            string clipPath = OutDir + "/Boss01_Overlord_IdleBreath.anim";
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
                if (child.state.name == "Idle")
                {
                    state = child.state;
                }
            }

            if (state == null)
            {
                state = sm.AddState("Idle", new Vector3(300f, 200f, 0f));
            }

            state.motion = existing;
            state.writeDefaultValues = true;
            EditorUtility.SetDirty(controller);
            Report.Add("idle: " + clipPath + " (" + rotationPaths.Count + " bones), state 'Idle' on " + ControllerPath);
        }

        private static float Eval(AnimationClip clip, string path, string property)
        {
            AnimationCurve c = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), property));
            return c != null ? c.Evaluate(0f) : (property.EndsWith("w") ? 1f : 0f);
        }

        /// <summary>Per-bone breathing offsets (degrees, local), phase-shifted down the chain so the motion rolls.</summary>
        private static Vector3 Breath(string bone, float ph)
        {
            switch (bone)
            {
                case "Spine": return new Vector3(2.0f * Mathf.Sin(ph), 0f, 0f);
                case "Spine1": return new Vector3(1.6f * Mathf.Sin(ph - 0.3f), 0f, 0f);
                case "Spine2": return new Vector3(2.6f * Mathf.Sin(ph - 0.6f), 0f, 0f);
                case "Neck": return new Vector3(-1.4f * Mathf.Sin(ph - 0.9f), 0f, 0f);
                case "Head": return new Vector3(2.2f * Mathf.Sin(ph - 1.2f), 3f * Mathf.Sin(ph * 0.5f), 0f);
                case "LeftShoulder": return new Vector3(0f, 0f, 2.5f * Mathf.Sin(ph - 0.4f));
                case "RightShoulder": return new Vector3(0f, 0f, -2.5f * Mathf.Sin(ph - 0.4f));
                case "LeftArm": return new Vector3(0f, 0f, 4f * Mathf.Sin(ph - 0.6f));
                case "RightArm": return new Vector3(0f, 0f, -4f * Mathf.Sin(ph - 0.6f));
                case "LeftForeArm": return new Vector3(0f, 5f * Mathf.Sin(ph - 0.9f), 0f);
                case "RightForeArm": return new Vector3(0f, -5f * Mathf.Sin(ph - 0.9f), 0f);
                default: return Vector3.zero;
            }
        }

        // =================================================================== helpers

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
