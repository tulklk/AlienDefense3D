using System.Collections.Generic;
using System.IO;
using AlienDefense.EditorTools.TowerModels;
using AlienDefense.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlienDefense.EditorTools.Bosses
{
    /// <summary>Level 02 final boss redesign, "THE CURSED FARM OWNER" (2026-11-15). Cosmetic only: same prefab,
    /// collider, stats, path, phases, minions (display name unchanged until the user approves a new one).
    ///
    /// The boss is a Tripo mesh (49,992 tris, one 2K material) rigged on Mixamo (34 bones incl. thumb + index
    /// fingers) with Walk + Attack clips. No Blender and no paid generation here, so the redesign is done on that
    /// mesh, keeping its rig, skin weights and animations:
    ///  1. Unity's own mesh simplifier (MeshLodUtility) brings the body to LOD level BodyLod (~7k tris; the vertices
    ///     are the original ones, so UVs, normals and skin weights are untouched).
    ///  2. Proportions edited in the bind pose: the ball belly pulled in, chest/pecs and shoulders broadened, arms
    ///     and legs bulked up, head enlarged, the straw-hat brim tilted up off the face.
    ///  3. Texture re-painted per texel with the BODY POSITION known (UV rasteriser): blood becomes mud and necro
    ///     bruising, the scarf stays red, the hat becomes golden straw, denim overalls, linen shirt, zombie skin.
    ///  4. Farm armour built procedurally, rigidly skinned to its bone and merged into the body mesh: thatched
    ///     straw shoulder armour (left: straw + wooden boards, right: straw + rusted plate + slats), wooden chest
    ///     plate with the corrupted farm medallion, belt with straw tufts, pouches and the barn key, wooden knee
    ///     pads and rusted shin plates, back spikes, a seed sack, rope + strands on the hat, and a new upper face
    ///     (brow ridge, sockets, crooked nose, one amber + one necro eye).
    ///  5. THE CURSED HARVEST HOE - a separate mesh on the right-hand bone (not skinned).
    ///  6. A breathing + roaring Idle for the intro; BossOverlordVisuals drives the energy (calm palette / enraged
    ///     palette swapped on the real BossController phase change).
    /// Re-runnable; the source FBX, texture and old material are never modified (rollback = restore the prefab).</summary>
    public static partial class Boss02FarmOwnerBuilder
    {
        private const string PrefabPath = "Assets/_Game/Prefabs/Enemies/Enemy_Boss_Level2.prefab";
        private const string ModelDir = "Assets/_Game/Models/Zombie/Prefabs/BossLevel2/";
        private const string WalkFbx = ModelDir + "Walking.fbx";
        private const string ControllerPath = ModelDir + "BossLevel2_Walk.controller";
        private const string TripoDir = ModelDir + "ZombieBossLevel2/tripo_convert_42b72b79-3af6-4aa5-befc-d0f89badb640.fbm/";
        private const string SourceBaseColor = TripoDir + "tripo_node_18c710e5-2198-492f-bb3e-aaed7ae56bf3_BaseColor.png";
        private const string SourceNormal = TripoDir + "tripo_node_18c710e5-2198-492f-bb3e-aaed7ae56bf3_Normal_Bake.png";
        private const string OutDir = "Assets/_Game/Models/Zombie/Bosses/Boss02_FarmOwner";
        private const string WeaponName = "Weapon_CursedHarvestHoe";
        private const int BodyLod = 3;

        private static readonly List<string> Report = new List<string>();

        [MenuItem("AlienDefense/Setup/Bosses/Build Cursed Farm Owner (Level 02)")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Boss02FarmOwner] Leave Play mode first.");
                return;
            }

            Report.Clear();
            EnsureFolder(OutDir);
            Mesh source = LoadSourceMesh();
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                var frame = new Frame(root.transform, smr, source);

                Vector3[] orig = frame.StdVertices(source);
                float[] hatWeight = HatWeights(frame, source, orig);
                Vector3[] body = DeformBody(frame, source, orig, hatWeight);
                Mesh mesh = Combine(frame, source, body, hatWeight);
                Mesh saved = SaveMesh(mesh, OutDir + "/Boss02_FarmOwner_Mesh.asset", "Boss02_FarmOwner_Mesh");

                Texture2D skin = BuildSkinTexture(frame, source, orig);
                Texture2D props = BuildPalette(PropsPalette, OutDir + "/T_Boss02_Props_Palette.png");
                Texture2D energyCalm = BuildPalette(EnergyCalm, OutDir + "/T_Boss02_Energy_Calm.png");
                Texture2D energyRage = BuildPalette(EnergyRage, OutDir + "/T_Boss02_Energy_Rage.png");

                Material skinMat = MakeMaterial("MAT_Boss02_Skin", skin, 0f, 0.2f, false);
                var normal = LoadNormalMap();
                if (normal != null)
                {
                    skinMat.SetTexture("_BumpMap", normal);
                    skinMat.SetFloat("_BumpScale", 0.8f);
                    skinMat.EnableKeyword("_NORMALMAP");
                    Report.Add("skin normal map: Tripo Normal_Bake (restores the detail lost by the simplified body)");
                }

                Material propsMat = MakeMaterial("MAT_Boss02_Props", props, 0.15f, 0.32f, false);
                Material energyMat = MakeMaterial("MAT_Boss02_Energy", energyCalm, 0f, 0f, true);

                smr.sharedMesh = saved;
                smr.sharedMaterials = new[] { skinMat, propsMat, energyMat };
                smr.shadowCastingMode = ShadowCastingMode.Off;
                smr.localBounds = FixedBounds(smr);

                MeshRenderer weapon = BuildWeapon(root, smr, propsMat, energyMat);

                var visuals = root.GetComponent<BossOverlordVisuals>() ?? root.AddComponent<BossOverlordVisuals>();
                visuals.EditorSetup(smr, 2, root.GetComponent<BossController>(), root.GetComponent<EnemyController>());
                visuals.EditorSetupExtras(weapon != null ? new Renderer[] { weapon } : new Renderer[0], new[] { 1 }, energyRage,
                    new Color(1.6f, 1.6f, 1.6f, 1f), new Color(2.3f, 2.1f, 2.5f, 1f));

                BuildIdle(root);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Report.Add("body mesh: " + saved.vertexCount + " verts, " + saved.triangles.Length / 3 + " tris (skin "
                    + saved.GetTriangles(0).Length / 3 + ", props " + saved.GetTriangles(1).Length / 3 + ", energy " + saved.GetTriangles(2).Length / 3 + ")");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Boss02FarmOwner] built\n" + string.Join("\n", Report));
        }

        private static Mesh LoadSourceMesh()
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(WalkFbx))
            {
                if (o is Mesh m)
                {
                    return m;
                }
            }

            throw new System.Exception("[Boss02FarmOwner] no mesh in " + WalkFbx);
        }

        /// <summary>The original Tripo renderer bounds (root bone Hips space, read before the first build) + 25% for
        /// the hat strands and armour - fixed numbers, so re-running never inflates them.</summary>
        private static Bounds FixedBounds(SkinnedMeshRenderer smr)
        {
            return new Bounds(new Vector3(0.0105543137f, 0.021417439f, 0.04445207f),
                new Vector3(0.395030737f, 0.480665624f, 0.281280935f) * 2f * 1.25f);
        }

        // =================================================================== frame

        /// <summary>Bind-pose geometry in a "std" frame: Y up, +Z = facing, metres (prefab root space).</summary>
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
                    BonePos[i] = RootToStd((ToRoot * bind[i].inverse).MultiplyPoint3x4(Vector3.zero));
                }
            }

            private static Vector3 RootToStd(Vector3 v) => new Vector3(v.x, v.z, -v.y);
            private static Vector3 StdToRootV(Vector3 s) => new Vector3(s.x, -s.z, s.y);

            public Vector3 ToStd(Vector3 meshPoint) => RootToStd(ToRoot.MultiplyPoint3x4(meshPoint));
            public Vector3 ToMeshPoint(Vector3 std) => FromRoot.MultiplyPoint3x4(StdToRootV(std));
            public Vector3 ToMeshNormal(Vector3 std) => FromRoot.MultiplyVector(StdToRootV(std)).normalized;
            public Vector3 Pos(string bone) => BonePos[Bone[bone]];

            public Vector3[] StdVertices(Mesh m)
            {
                Vector3[] v = m.vertices;
                var o = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    o[i] = ToStd(v[i]);
                }

                return o;
            }

            public float WeightOf(BoneWeight w, string bone)
            {
                int b = Bone[bone];
                return (w.boneIndex0 == b ? w.weight0 : 0f) + (w.boneIndex1 == b ? w.weight1 : 0f)
                    + (w.boneIndex2 == b ? w.weight2 : 0f) + (w.boneIndex3 == b ? w.weight3 : 0f);
            }
        }

        // =================================================================== 1. proportions + hat

        private const float HatLow = 4.56f, HatHigh = 4.70f; // original bind heights: brim/crown above, face below
        private const float HeadScale = 1.12f;
        private const float HatTiltDegrees = -9f;

        private static float[] HatWeights(Frame f, Mesh source, Vector3[] orig)
        {
            BoneWeight[] w = source.boneWeights;
            var hat = new float[orig.Length];
            for (int i = 0; i < orig.Length; i++)
            {
                hat[i] = SmoothStep(HatLow, HatHigh, orig[i].y) * Mathf.Clamp01(f.WeightOf(w[i], "Head") * 1.5f);
            }

            return hat;
        }

        private static Vector3 HeadPivot(Frame f) => new Vector3(0f, f.Pos("Neck").y + 0.05f, f.Pos("Head").z);
        private static Vector3 ScaleHead(Frame f, Vector3 p) { Vector3 c = HeadPivot(f); return c + (p - c) * HeadScale; }
        private static Vector3 HatPivot(Frame f) => ScaleHead(f, new Vector3(0f, 4.72f, -0.35f));

        private static Vector3 TiltHat(Frame f, Vector3 p, float weight)
        {
            if (weight <= 0f)
            {
                return p;
            }

            Vector3 pivot = HatPivot(f);
            Vector3 tilted = pivot + Quaternion.Euler(HatTiltDegrees, 0f, 0f) * (p - pivot) + new Vector3(0f, 0.05f, 0f);
            return Vector3.Lerp(p, tilted, weight);
        }

        private static Vector3[] DeformBody(Frame f, Mesh source, Vector3[] orig, float[] hat)
        {
            BoneWeight[] weights = source.boneWeights;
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
                    perBone[pair.Value] = p => ScaleHead(f, p);
                }
                else if (n.EndsWith("ForeArm"))
                {
                    string side = n.StartsWith("Left") ? "Left" : "Right";
                    Vector3 a = f.Pos(side + "ForeArm"), b = f.Pos(side + "Hand");
                    perBone[pair.Value] = p => Radial(p, a, b, 1.12f);
                }
                else if (n.EndsWith("Arm"))
                {
                    string side = n.StartsWith("Left") ? "Left" : "Right";
                    Vector3 a = f.Pos(side + "Arm"), b = f.Pos(side + "ForeArm");
                    perBone[pair.Value] = p => Radial(p, a, b, 1.1f);
                }
                else if (n.Contains("Hand"))
                {
                    Vector3 c = f.Pos(n.StartsWith("Left") ? "LeftHand" : "RightHand");
                    perBone[pair.Value] = p => c + (p - c) * 1.1f;
                }
                else if (n.EndsWith("UpLeg"))
                {
                    string side = n.StartsWith("Left") ? "Left" : "Right";
                    Vector3 a = f.Pos(side + "UpLeg"), b = f.Pos(side + "Leg");
                    perBone[pair.Value] = p => Radial(p, a, b, 1.08f);
                }
                else if (n.EndsWith("Leg"))
                {
                    string side = n.StartsWith("Left") ? "Left" : "Right";
                    Vector3 a = f.Pos(side + "Leg"), b = f.Pos(side + "Foot");
                    perBone[pair.Value] = p => Radial(p, a, b, 1.06f);
                }
            }

            var result = new Vector3[orig.Length];
            float moved = 0f;
            for (int i = 0; i < orig.Length; i++)
            {
                Vector3 p = orig[i];
                BoneWeight w = weights[i];
                Vector3 q = w.weight0 * Apply(perBone, w.boneIndex0, p) + w.weight1 * Apply(perBone, w.boneIndex1, p)
                    + w.weight2 * Apply(perBone, w.boneIndex2, p) + w.weight3 * Apply(perBone, w.boneIndex3, p);
                float total = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                q = total > 0.0001f ? q / total : p;
                q = TiltHat(f, q, hat[i]);
                moved = Mathf.Max(moved, (q - p).magnitude);
                result[i] = q;
            }

            Report.Add("proportions edited in bind pose (belly in, chest/arms/legs up, head x" + HeadScale + ", hat brim tilted "
                + (-HatTiltDegrees) + " deg), max vertex move " + moved.ToString("F2") + " m");
            return result;
        }

        private static Vector3 Apply(System.Func<Vector3, Vector3>[] perBone, int bone, Vector3 p)
        {
            return bone >= 0 && bone < perBone.Length && perBone[bone] != null ? perBone[bone](p) : p;
        }

        /// <summary>The ball belly (front 1.8 m ahead of the spine vs 0.75 for the chest) pulled back ~38% at its
        /// fullest and narrowed - still heavy, no longer a sphere.</summary>
        private static Vector3 Belly(Vector3 p)
        {
            const float axisZ = 0.35f;
            float bell = Mathf.Exp(-Mathf.Pow((p.y - 2.4f) / 0.8f, 2f));
            if (p.z > axisZ)
            {
                p.z = axisZ + (p.z - axisZ) * (1f - 0.38f * bell);
            }

            p.x *= 1f - 0.1f * bell;
            return p;
        }

        /// <summary>Broader chest with pec mass, so chest and belly read as two shapes.</summary>
        private static Vector3 Chest(Vector3 p)
        {
            float bell = Mathf.Exp(-Mathf.Pow((p.y - 3.85f) / 0.42f, 2f));
            p.x *= 1f + 0.1f * bell;
            if (p.z > 0f)
            {
                p.z = p.z * (1f + 0.1f * bell) + 0.06f * bell;
            }

            return p;
        }

        private static Vector3 Radial(Vector3 p, Vector3 a, Vector3 b, float scale)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            Vector3 q = a + ab * t;
            return q + (p - q) * scale;
        }

        // =================================================================== 2. simplified body + armour merge

        private sealed class Piece
        {
            public ProcMesh Mesh;
            public int Bone;
        }

        private static int[] SimplifiedTriangles(Mesh source)
        {
            Mesh copy = Object.Instantiate(source);
            try
            {
                MeshLodUtility.GenerateMeshLods(copy, default(MeshLodUtility.LodGenerationFlags), BodyLod + 1);
                int lod = Mathf.Min(BodyLod, copy.lodCount - 1);
                var range = copy.GetLod(0, lod);
                var tris = new int[range.indexCount];
                using (Mesh.MeshDataArray data = Mesh.AcquireReadOnlyMeshData(copy))
                {
                    Mesh.MeshData md = data[0];
                    if (md.indexFormat == IndexFormat.UInt16)
                    {
                        var ib = md.GetIndexData<ushort>();
                        for (int i = 0; i < tris.Length; i++) tris[i] = ib[(int)range.indexStart + i];
                    }
                    else
                    {
                        var ib = md.GetIndexData<uint>();
                        for (int i = 0; i < tris.Length; i++) tris[i] = (int)ib[(int)range.indexStart + i];
                    }
                }

                Report.Add("body simplified with MeshLodUtility: " + source.triangles.Length / 3 + " -> " + tris.Length / 3 + " tris (LOD " + lod + ")");
                return tris;
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }

        private static Mesh Combine(Frame f, Mesh source, Vector3[] bodyStd, float[] hat)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var subs = new[] { new List<int>(), new List<int>(), new List<int>() };

            Vector3[] srcNormals = source.normals;
            Vector2[] srcUv = source.uv;
            BoneWeight[] srcW = source.boneWeights;
            int[] tris = SimplifiedTriangles(source);
            var remap = new Dictionary<int, int>();
            foreach (int t in tris)
            {
                if (!remap.TryGetValue(t, out int n))
                {
                    n = verts.Count;
                    remap[t] = n;
                    verts.Add(f.ToMeshPoint(bodyStd[t]));
                    normals.Add(srcNormals[t]);
                    uvs.Add(srcUv[t]);
                    weights.Add(srcW[t]);
                }

                subs[0].Add(n);
            }

            var body = new Body(bodyStd, srcW, hat);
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
                    uvs.Add(CellUv(cellOf[i]));
                    weights.Add(new BoneWeight { boneIndex0 = piece.Bone, weight0 = 1f });
                }

                Object.DestroyImmediate(m);
            }

            var mesh = new Mesh { name = "Boss02_FarmOwner_Mesh" };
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
            mesh.RecalculateTangents();
            return mesh;
        }

        private static Vector2 CellUv(int cell) => new Vector2(((cell % 8) * 8 + 4) / 64f, ((cell / 8) * 8 + 4) / 64f);

        /// <summary>Rewrites an existing mesh asset through the Mesh API (CopySerialized left live renderers with stale
        /// GPU buffers when the vertex count changed - see the Level 01 builder).</summary>
        private static Mesh SaveMesh(Mesh mesh, string path, string name)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                mesh.name = name;
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.vertices = mesh.vertices;
            existing.normals = mesh.normals;
            existing.tangents = mesh.tangents;
            existing.uv = mesh.uv;
            if (mesh.boneWeights.Length > 0)
            {
                existing.boneWeights = mesh.boneWeights;
                existing.bindposes = mesh.bindposes;
            }

            existing.subMeshCount = mesh.subMeshCount;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                existing.SetTriangles(mesh.GetTriangles(s), s);
            }

            existing.RecalculateBounds();
            existing.name = name;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        // =================================================================== body sampling (deformed bind space)

        private sealed class Body
        {
            private readonly Vector3[] _p;
            private readonly BoneWeight[] _w;
            private readonly float[] _hat;

            public Body(Vector3[] p, BoneWeight[] w, float[] hat)
            {
                _p = p;
                _w = w;
                _hat = hat;
            }

            public int Count => _p.Length;
            public Vector3 P(int i) => _p[i];
            public float Hat(int i) => _hat[i];
            public int MainBone(int i) => _w[i].boneIndex0;

            private bool Use(int i, HashSet<int> bones, bool noHat) => (bones == null || bones.Contains(_w[i].boneIndex0)) && (!noHat || _hat[i] < 0.1f);

            public float FrontZ(float x, float y, float radius, HashSet<int> bones, float fallback, bool noHat = true)
            {
                float best = float.MinValue;
                for (int i = 0; i < _p.Length; i++)
                {
                    if (!Use(i, bones, noHat)) continue;
                    Vector3 p = _p[i];
                    if (Mathf.Abs(p.x - x) < radius && Mathf.Abs(p.y - y) < radius && p.z > best) best = p.z;
                }

                return best > float.MinValue ? best : fallback;
            }

            public float BackZ(float x, float y, float radius, HashSet<int> bones, float fallback)
            {
                float best = float.MaxValue;
                for (int i = 0; i < _p.Length; i++)
                {
                    if (!Use(i, bones, true)) continue;
                    Vector3 p = _p[i];
                    if (Mathf.Abs(p.x - x) < radius && Mathf.Abs(p.y - y) < radius && p.z < best) best = p.z;
                }

                return best < float.MaxValue ? best : fallback;
            }

            /// <summary>Outermost horizontal distance from a vertical axis (cx, cz) in the direction phi near height y.</summary>
            public float RingRadius(float cx, float cz, float y, float phiDeg, float halfHeight, HashSet<int> bones, float fallback)
            {
                float best = 0f;
                bool found = false;
                for (int i = 0; i < _p.Length; i++)
                {
                    if (!Use(i, bones, true)) continue;
                    Vector3 p = _p[i];
                    if (Mathf.Abs(p.y - y) > halfHeight) continue;
                    float dx = p.x - cx, dz = p.z - cz;
                    float ang = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                    if (Mathf.Abs(Mathf.DeltaAngle(ang, phiDeg)) > 12f) continue;
                    float r = Mathf.Sqrt(dx * dx + dz * dz);
                    if (r > best) { best = r; found = true; }
                }

                return found ? best : fallback;
            }

            /// <summary>Outermost skin radius around a limb axis near (t along, theta from up towards cross(dir, up)).</summary>
            public float RadialMax(Vector3 a, Vector3 dir, Vector3 up, float t, float theta, HashSet<int> bones, float fallback, float window = 0.07f)
            {
                Vector3 bi = Vector3.Cross(dir, up);
                float best = float.MinValue;
                for (int i = 0; i < _p.Length; i++)
                {
                    if (!Use(i, bones, true)) continue;
                    Vector3 d = _p[i] - a;
                    float along = Vector3.Dot(d, dir);
                    if (Mathf.Abs(along - t) > window) continue;
                    Vector3 radial = d - dir * along;
                    float ang = Mathf.Atan2(Vector3.Dot(radial, bi), Vector3.Dot(radial, up));
                    if (Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, theta * Mathf.Rad2Deg)) > 12f) continue;
                    best = Mathf.Max(best, radial.magnitude);
                }

                return best > float.MinValue ? best : fallback;
            }
        }

        private static HashSet<int> Bones(Frame f, params string[] names)
        {
            var set = new HashSet<int>();
            foreach (string n in names)
            {
                if (f.Bone.TryGetValue(n, out int i)) set.Add(i);
            }

            return set;
        }

        // =================================================================== 3. textures + materials

        /// <summary>Re-paints the 2K Tripo bake at 1K, texel by texel, knowing WHERE on the body each texel lies
        /// (every source triangle is rasterised into UV space with its bind-pose position): blood on the belly
        /// becomes mud and necro bruising while the neck scarf stays red, the orange on the head becomes golden
        /// straw while the orange wraps elsewhere become rope/leather, plus denim, aged linen and zombie skin with
        /// faint alien veins.</summary>
        private static Texture2D BuildSkinTexture(Frame f, Mesh source, Vector3[] orig)
        {
            const int res = 1024;
            var pos = new Vector3[res * res];
            var bone = new int[res * res];
            var has = new bool[res * res];
            int[] tris = source.triangles;
            Vector2[] uv = source.uv;
            BoneWeight[] w = source.boneWeights;
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                Vector2 pa = uv[a] * res, pb = uv[b] * res, pc = uv[c] * res;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x))));
                int x1 = Mathf.Min(res - 1, Mathf.CeilToInt(Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x))));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y))));
                int y1 = Mathf.Min(res - 1, Mathf.CeilToInt(Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y))));
                float area = (pb.x - pa.x) * (pc.y - pa.y) - (pc.x - pa.x) * (pb.y - pa.y);
                if (Mathf.Abs(area) < 1e-8f) continue;
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float l1 = ((pb.x - p.x) * (pc.y - p.y) - (pc.x - p.x) * (pb.y - p.y)) / area;
                        float l2 = ((pc.x - p.x) * (pa.y - p.y) - (pa.x - p.x) * (pc.y - p.y)) / area;
                        float l3 = 1f - l1 - l2;
                        if (l1 < -0.02f || l2 < -0.02f || l3 < -0.02f) continue;
                        int i = y * res + x;
                        pos[i] = orig[a] * l1 + orig[b] * l2 + orig[c] * l3;
                        int v = l1 >= l2 && l1 >= l3 ? a : l2 >= l3 ? b : c;
                        bone[i] = w[v].boneIndex0;
                        has[i] = true;
                    }
                }
            }

            // bleed into the empty gutters so mip levels never pick up unclassified texels
            for (int pass = 0; pass < 4; pass++)
            {
                var hasCopy = (bool[])has.Clone();
                for (int y = 0; y < res; y++)
                {
                    for (int x = 0; x < res; x++)
                    {
                        int i = y * res + x;
                        if (hasCopy[i]) continue;
                        for (int k = 0; k < 4; k++)
                        {
                            int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                            if (nx < 0 || ny < 0 || nx >= res || ny >= res) continue;
                            int j = ny * res + nx;
                            if (!hasCopy[j]) continue;
                            pos[i] = pos[j];
                            bone[i] = bone[j];
                            has[i] = true;
                            break;
                        }
                    }
                }
            }

            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            src.LoadImage(File.ReadAllBytes(SourceBaseColor));
            var boneNames = new string[f.BonePos.Length];
            foreach (KeyValuePair<string, int> pair in f.Bone)
            {
                boneNames[pair.Value] = pair.Key;
            }

            var px = new Color[res * res];
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    int i = y * res + x;
                    Color c = src.GetPixelBilinear((x + 0.5f) / res, (y + 0.5f) / res);
                    px[i] = has[i] ? Recolour(c, pos[i], RegionOf(boneNames[bone[i]], pos[i])) : c;
                }
            }

            var dst = new Texture2D(res, res, TextureFormat.RGBA32, false);
            dst.SetPixels(px);
            dst.Apply();
            string path = OutDir + "/T_Boss02_FarmOwner_Skin.png";
            File.WriteAllBytes(path, dst.EncodeToPNG());
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(dst);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
            Report.Add("skin texture (1024, position-aware repaint): " + path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Color Ramp(Color dark, Color mid, Color light, float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? Color.Lerp(dark, mid, t * 2f) : Color.Lerp(mid, light, (t - 0.5f) * 2f);
        }

        private enum Region { Hat, Face, Neck, Hand, Forearm, Torso, Leg, Foot }

        private static Region RegionOf(string bone, Vector3 p)
        {
            if (bone == "Head") return p.y > 4.55f ? Region.Hat : Region.Face;
            if (bone == "Neck" || (p.y > 3.95f && p.y < 4.6f && Mathf.Abs(p.x) < 0.75f && p.z > 0.2f)) return Region.Neck;
            if (bone.Contains("Hand")) return Region.Hand;
            if (bone.Contains("ForeArm")) return Region.Forearm;
            if (bone.Contains("Foot") || bone.Contains("Toe")) return Region.Foot;
            if (bone.EndsWith("UpLeg") || bone.EndsWith("Leg")) return p.y < 0.75f ? Region.Foot : Region.Leg;
            return Region.Torso; // shoulders, upper arms (sleeves), chest, belly, back
        }

        /// <summary>Region first, colour second: the Tripo bake is almost all beige/orange/brown (hue 0.05-0.10),
        /// so the body part decides what a texel is and its hue/saturation only picks the variant (measured
        /// clusters: hat straw h0.10 s0.6-0.8, scarf h0.05 s1.0, blood/dirt h0.05 s0.8 v0.4, denim h0.65 s0.2,
        /// skin h0.10 s0.2-0.4 / grey s0.0).</summary>
        private static Color Recolour(Color c, Vector3 p, Region region)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            float t = Mathf.Clamp01((lum - 0.12f) / 0.62f);
            t = t * t * (3f - 2f * t);
            float hotRed = Mathf.Clamp01((0.075f - Mathf.Min(h, Mathf.Abs(h - 1f))) / 0.03f) * Mathf.Clamp01((s - 0.62f) / 0.15f);
            Color skin = Ramp(Hex(0x34463C), Hex(0x8B9A78), Hex(0xB9C6A0), t);
            Color o;
            switch (region)
            {
                case Region.Hat:
                {
                    Color straw = Ramp(Hex(0x7A5A22), Hex(0xCBA14A), Hex(0xF0C96E), t);
                    o = Color.Lerp(straw, Ramp(Hex(0x4A3416), Hex(0x8C6A32), Hex(0xB28B57), t), hotRed * 0.8f); // old dark patches
                    break;
                }

                case Region.Face:
                case Region.Hand:
                case Region.Forearm:
                {
                    // mouth interior / gore -> dark maroon, everything else zombie skin
                    Color mouth = Ramp(Hex(0x1E0C10), Hex(0x5A2230), Hex(0x8A4048), t);
                    o = Color.Lerp(skin, mouth, region == Region.Face ? hotRed : hotRed * 0.5f);
                    break;
                }

                case Region.Neck:
                {
                    Color scarf = Ramp(Hex(0x5E211B), Hex(0xA64C3E), Hex(0xCC735E), t);
                    float wScarf = Mathf.Clamp01((s - 0.5f) / 0.2f) * Mathf.Clamp01((0.11f - Mathf.Min(h, Mathf.Abs(h - 1f))) / 0.04f);
                    o = Color.Lerp(skin, scarf, wScarf);
                    break;
                }

                case Region.Leg:
                {
                    Color denim = Ramp(Hex(0x1E2A38), Hex(0x40556B), Hex(0x7088A4), t);
                    Color patch = Ramp(Hex(0x3A2A1C), Hex(0x6B5034), Hex(0x8E7050), t); // patches + caked mud
                    float wDenim = Mathf.Clamp01(1f - Mathf.Abs(h - 0.65f) / 0.15f) * 0.6f + Mathf.Clamp01((0.3f - s) / 0.15f);
                    o = Color.Lerp(patch, denim, Mathf.Clamp01(wDenim));
                    break;
                }

                case Region.Foot:
                {
                    Color boot = Ramp(Hex(0x22160F), Hex(0x4E3424), Hex(0x6E4C34), t);
                    Color wrap = Ramp(Hex(0x6E5226), Hex(0xB08A50), Hex(0xD6B272), t);
                    float wWrap = Mathf.Clamp01((v - 0.5f) / 0.12f) * Mathf.Clamp01((h - 0.07f) / 0.02f);
                    o = Color.Lerp(boot, wrap, wWrap);
                    break;
                }

                default:
                {
                    // old linen shirt with faint flannel checks; saturated orange = leather straps; dark red = mud
                    Color linen = Ramp(Hex(0x6E6250), Hex(0xBDAB86), Hex(0xDCCCA4), t);
                    float check = Mathf.Max(Mathf.Abs(Mathf.Sin(p.x * 9f)), Mathf.Abs(Mathf.Sin(p.y * 9f)));
                    linen = Color.Lerp(linen, linen * 0.78f, SmoothStep(0.96f, 0.995f, check) * 0.6f);
                    Color leather = Ramp(Hex(0x2A1C14), Hex(0x4B3223), Hex(0x6E4C34), t);
                    float n = Mathf.PerlinNoise(p.x * 3.1f + 7f, p.y * 3.1f + p.z * 1.7f);
                    Color mud = Color.Lerp(Ramp(Hex(0x3B2C20), Hex(0x5C4632), Hex(0x7A6046), t), Hex(0x4E3A68), n > 0.6f ? 0.5f : 0.1f);
                    float wLeather = Mathf.Clamp01((s - 0.7f) / 0.12f) * Mathf.Clamp01((h - 0.07f) / 0.02f);
                    o = Color.Lerp(Color.Lerp(linen, leather, wLeather), mud, hotRed * Mathf.Clamp01((0.55f - v) / 0.15f + 0.4f));
                    break;
                }
            }

            // faint alien veins on bare skin
            if (region == Region.Face || region == Region.Hand || region == Region.Forearm || region == Region.Neck)
            {
                float vein = Mathf.Abs(Mathf.PerlinNoise(p.x * 5.3f + 3f, p.y * 5.3f + p.z * 4.1f) - 0.5f);
                o = Color.Lerp(o, Hex(0x5B3B7A), (1f - SmoothStep(0f, 0.02f, vein)) * 0.5f * (1f - hotRed));
            }

            o.a = 1f;
            return o;
        }

        private static Texture2D LoadNormalMap()
        {
            if (!File.Exists(SourceNormal))
            {
                return null;
            }

            AssetDatabase.ImportAsset(SourceNormal, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(SourceNormal) as TextureImporter;
            if (importer == null)
            {
                return null;
            }

            if (importer.textureType != TextureImporterType.NormalMap || importer.maxTextureSize != 1024)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(SourceNormal);
        }

        private static Texture2D BuildPalette(Color[] palette, string path)
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            var px = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    int cell = (y / 8) * 8 + x / 8;
                    px[y * 64 + x] = cell < palette.Length ? palette[cell] : palette[0];
                }
            }

            tex.SetPixels(px);
            tex.Apply();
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

        /// <summary>Lit for skin/props; URP Unlit with an HDR base colour for the energy (no _EMISSION keyword to
        /// lose - see the Level 01 builder), driven per frame by BossOverlordVisuals.</summary>
        private static Material MakeMaterial(string name, Texture2D baseMap, float metallic, float smoothness, bool energy)
        {
            string path = OutDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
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
                mat.SetColor("_BaseColor", new Color(1.6f, 1.6f, 1.6f, 1f));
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

        // =================================================================== helpers

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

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
