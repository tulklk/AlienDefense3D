using System.IO;
using UnityEditor;
using UnityEngine;
using UnityMeshSimplifier;

namespace AlienDefense.EditorTools
{
    /// <summary>Mobile-weight copies of the Base residents' skinned meshes. The Alien models came out of Tripo at
    /// ~50k triangles each; the six residents walking around BaseWorld were ~300k skinned triangles - more than the
    /// whole Level_01 enemy wave - for characters that are a few dozen pixels tall from the Base camera.
    ///
    /// Same method as EnemyMeshDecimator (quadric edge collapse with bone weights, bind poses and UVs kept, source FBX
    /// never touched); the baked mesh is saved as its own asset and only the prefab's renderer points at it.
    /// BaseAmbientNpcBuilder calls <see cref="ApplyTo"/> when it rebuilds the prefabs, so re-running menu 32 keeps the
    /// light meshes. "Restore Original Base NPC Meshes" puts the imported meshes back.</summary>
    internal static class MobileSkinnedMeshBaker
    {
        private const string NpcPrefabFolder = "Assets/_Game/Prefabs/Base/AmbientNpc";
        private const string OutputFolder = "Assets/_Game/Models/Alien/LowPoly";
        private const int NpcTargetTriangles = 10000;

        [MenuItem("AlienDefense/Optimization/Bake Low-Poly Base NPC Meshes")]
        private static void BakeNpcs()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { NpcPrefabFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    string line = ApplyTo(contents, contents.name);
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    Debug.Log($"[MobileSkinnedMeshBaker] {path}: {line}");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }

            AssetDatabase.SaveAssets();
        }

        [MenuItem("AlienDefense/Optimization/Restore Original Base NPC Meshes")]
        private static void RestoreNpcs()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { NpcPrefabFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (SkinnedMeshRenderer renderer in contents.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        renderer.sharedMesh = FindOriginal(renderer);
                    }

                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }
        }

        /// <summary>Points every skinned renderer under <paramref name="root"/> at a baked light copy of its imported
        /// mesh (baked once, reused afterwards). Returns a one-line report.</summary>
        public static string ApplyTo(GameObject root, string assetName)
        {
            EnsureFolder();
            string report = "";
            int index = 0;
            foreach (SkinnedMeshRenderer renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh source = FindOriginal(renderer);
                if (source == null)
                {
                    continue;
                }

                int sourceTriangles = TriangleCount(source);
                if (sourceTriangles <= NpcTargetTriangles * 1.2f)
                {
                    report += $"{source.name} already light ({sourceTriangles}); ";
                    continue;
                }

                string meshPath = $"{OutputFolder}/{assetName}{(index == 0 ? "" : "_" + index)}_LowPoly.asset";
                index++;
                Mesh baked = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (baked == null)
                {
                    baked = Simplify(source, NpcTargetTriangles);
                    baked.name = Path.GetFileNameWithoutExtension(meshPath);
                    AssetDatabase.CreateAsset(baked, meshPath);
                    var meshSo = new SerializedObject(baked);
                    meshSo.FindProperty("m_IsReadable").boolValue = false;
                    meshSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(baked);
                }

                renderer.sharedMesh = baked;
                report += $"{source.name} {sourceTriangles} -> {TriangleCount(baked)} tris; ";
            }

            return report;
        }

        private static Mesh Simplify(Mesh source, int targetTriangles)
        {
            float quality = Mathf.Clamp01(targetTriangles / (float)TriangleCount(source));
            Mesh result = Run(source, quality, preserveSeams: true);
            if (TriangleCount(result) > targetTriangles * 2)
            {
                Object.DestroyImmediate(result);
                result = Run(source, quality, preserveSeams: false);
            }

            result.bounds = source.bounds;
            MeshUtility.Optimize(result);
            return result;
        }

        private static Mesh Run(Mesh source, float quality, bool preserveSeams)
        {
            SimplificationOptions options = SimplificationOptions.Default;
            options.PreserveUVSeamEdges = preserveSeams;
            options.PreserveUVFoldoverEdges = preserveSeams;
            options.PreserveBorderEdges = false;
            options.EnableSmartLink = true;

            var simplifier = new MeshSimplifier { SimplificationOptions = options };
            simplifier.Initialize(source);
            simplifier.SimplifyMesh(quality);
            return simplifier.ToMesh();
        }

        /// <summary>The imported mesh from the FBX nested in the prefab, never an earlier bake.</summary>
        private static Mesh FindOriginal(SkinnedMeshRenderer renderer)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(renderer);
            return source != null && source != renderer && source.sharedMesh != null ? source.sharedMesh : renderer.sharedMesh;
        }

        private static int TriangleCount(Mesh mesh)
        {
            long indices = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                indices += mesh.GetIndexCount(i);
            }

            return (int)(indices / 3);
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(OutputFolder))
            {
                AssetDatabase.CreateFolder(Path.GetDirectoryName(OutputFolder).Replace('\\', '/'), Path.GetFileName(OutputFolder));
            }
        }
    }
}
