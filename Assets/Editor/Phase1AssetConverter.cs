using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TheBungalow.Editor
{
    /// <summary>
    /// Creates URP-compatible copies of Flooded_Grounds prefabs (trees, bushes, rocks, grass) inside Assets/World/Prefabs.
    /// For legacy TreeCreator prefabs, extracts the embedded 3D Mesh and Optimized Bark/Leaf atlas textures from sub-assets.
    /// Original Flooded_Grounds files are never modified.
    /// </summary>
    public static class Phase1AssetConverter
    {
        public enum Kind { Tree, Bush, Rock, Grass }

        private const string PrefabRoot = "Assets/World/Prefabs";
        private const string MeshRoot = "Assets/World/Meshes/Trees";
        private const string MatRoot = "Assets/World/Materials/Converted";

        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();

        public static void ClearCache()
        {
            MaterialCache.Clear();
        }

        public static GameObject GetUrpPrefab(string sourcePath, Kind kind)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (source == null)
            {
                Debug.LogWarning($"[Phase1AssetConverter] Source prefab not found: {sourcePath}");
                return null;
            }

            EnsureFolder(PrefabRoot);
            EnsureFolder(MeshRoot);
            EnsureFolder(MatRoot);

            string baseName = Path.GetFileNameWithoutExtension(sourcePath);
            string outPath = $"{PrefabRoot}/{kind}_{baseName}.prefab";

            if (kind == Kind.Tree)
            {
                return BuildTreeCreatorUrpPrefab(sourcePath, baseName, outPath);
            }

            GameObject copy = Object.Instantiate(source);
            copy.name = $"{kind}_{baseName}";

            Tree treeComp = copy.GetComponent<Tree>();
            if (treeComp != null) Object.DestroyImmediate(treeComp);

            foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true))
            {
                Material[] src = r.sharedMaterials;
                Material[] dst = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    dst[i] = ConvertMaterial(src[i], kind, baseName + "_" + i);
                }
                r.sharedMaterials = dst;
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(copy, outPath);
            Object.DestroyImmediate(copy);
            return saved;
        }

        private static GameObject BuildTreeCreatorUrpPrefab(string sourcePath, string baseName, string outPath)
        {
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(sourcePath);
            Mesh embeddedMesh = null;
            Material optBark = null;
            Material optLeaf = null;

            foreach (Object obj in subAssets)
            {
                if (obj is Mesh m && embeddedMesh == null)
                {
                    embeddedMesh = m;
                }
                else if (obj is Material mat)
                {
                    string n = mat.name.ToLowerInvariant();
                    if (n.Contains("bark")) optBark = mat;
                    else if (n.Contains("leaf") || n.Contains("leaves")) optLeaf = mat;
                }
            }

            if (embeddedMesh == null)
            {
                Debug.LogWarning($"[Phase1AssetConverter] No embedded mesh found in TreeCreator prefab: {sourcePath}");
                return null;
            }

            // Save a clean standalone copy of the tree mesh so Terrain instancing has a stable asset reference
            string savedMeshPath = $"{MeshRoot}/{baseName}.asset";
            Mesh meshAsset = AssetDatabase.LoadAssetAtPath<Mesh>(savedMeshPath);
            if (meshAsset == null)
            {
                meshAsset = Object.Instantiate(embeddedMesh);
                meshAsset.name = baseName;
                AssetDatabase.CreateAsset(meshAsset, savedMeshPath);
            }
            else
            {
                Mesh tmp = Object.Instantiate(embeddedMesh);
                tmp.name = baseName;
                EditorUtility.CopySerialized(tmp, meshAsset);
                Object.DestroyImmediate(tmp);
                EditorUtility.SetDirty(meshAsset);
            }

            Material urpBark = optBark != null ? ConvertTreeAtlasMaterial(optBark, false, $"{baseName}_Bark") : null;
            Material urpLeaf = optLeaf != null ? ConvertTreeAtlasMaterial(optLeaf, true, $"{baseName}_Leaf") : urpBark;

            GameObject root = new GameObject($"Tree_{baseName}");
            MeshFilter mf = root.AddComponent<MeshFilter>();
            mf.sharedMesh = meshAsset;

            MeshRenderer mr = root.AddComponent<MeshRenderer>();
            if (meshAsset.subMeshCount >= 2)
            {
                mr.sharedMaterials = new[] { urpBark != null ? urpBark : urpLeaf, urpLeaf != null ? urpLeaf : urpBark };
            }
            else
            {
                mr.sharedMaterials = new[] { urpBark != null ? urpBark : urpLeaf };
            }

            // Add a lightweight trunk collider for non-bush trees
            if (!baseName.ToLowerInvariant().Contains("bush"))
            {
                CapsuleCollider col = root.AddComponent<CapsuleCollider>();
                Bounds b = meshAsset.bounds;
                col.radius = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * 0.12f, 0.18f, 0.55f);
                col.height = Mathf.Max(b.size.y * 0.55f, 2f);
                col.center = new Vector3(0f, col.height * 0.5f, 0f);
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static Material ConvertTreeAtlasMaterial(Material src, bool isLeaf, string tag)
        {
            Texture albedo = FindTexture(src, "_MainTex", "_BaseMap");
            string key = $"TreeAtlas|{tag}|{(albedo != null ? albedo.name : "none")}|{isLeaf}";
            if (MaterialCache.TryGetValue(key, out Material cached) && cached != null) return cached;

            string matPath = $"{MatRoot}/{SanitizeName(key)}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }

            mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", isLeaf ? new Color(0.88f, 0.92f, 0.84f, 1f) : new Color(0.90f, 0.88f, 0.85f, 1f));
            mat.SetFloat("_Smoothness", 0.06f);
            mat.SetFloat("_Metallic", 0f);
            mat.enableInstancing = true;

            if (isLeaf)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.33f);
                mat.SetFloat("_Cull", 0f); // Render both sides of leaf cards
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = 2450;
                mat.SetOverrideTag("RenderType", "TransparentCutout");
            }
            else
            {
                mat.SetFloat("_AlphaClip", 0f);
                mat.SetFloat("_Cull", 2f);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.renderQueue = 2000;
                mat.SetOverrideTag("RenderType", "Opaque");
            }

            EditorUtility.SetDirty(mat);
            MaterialCache[key] = mat;
            return mat;
        }

        private static Material ConvertMaterial(Material src, Kind kind, string tag)
        {
            if (src == null) return null;

            Texture albedo = FindTexture(src, "_MainTex", "_BaseMap", "_Albedo", "_Diffuse");
            Texture normal = FindTexture(src, "_BumpMap", "_NormalMap");

            bool alphaClip = (kind == Kind.Grass || kind == Kind.Bush);

            string key = $"{kind}|{src.name}|{(albedo != null ? albedo.name : "none")}|{alphaClip}";
            if (MaterialCache.TryGetValue(key, out Material cached) && cached != null) return cached;

            string safe = SanitizeName(key);
            string matPath = $"{MatRoot}/{safe}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }

            mat.SetTexture("_BaseMap", albedo);
            // Tint grass slightly warmer/darker olive-green so it blends naturally with the ground moss/grass
            mat.SetColor("_BaseColor", kind == Kind.Grass ? new Color(0.62f, 0.70f, 0.48f, 1f) : Color.white);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Smoothness", 0.08f);
            mat.SetFloat("_Metallic", 0f);
            mat.enableInstancing = true;

            if (alphaClip)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.42f);
                mat.SetFloat("_Cull", 0f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = 2450;
                mat.SetOverrideTag("RenderType", "TransparentCutout");
            }
            else
            {
                mat.SetFloat("_AlphaClip", 0f);
                mat.SetFloat("_Cull", 2f);
                mat.DisableKeyword("_ALPHATEST_ON");
            }

            EditorUtility.SetDirty(mat);
            MaterialCache[key] = mat;
            return mat;
        }

        private static Texture FindTexture(Material m, params string[] preferredNames)
        {
            SerializedObject so = new SerializedObject(m);
            SerializedProperty envs = so.FindProperty("m_SavedProperties.m_TexEnvs");
            if (envs == null) return null;

            Texture first = null;
            for (int i = 0; i < envs.arraySize; i++)
            {
                SerializedProperty entry = envs.GetArrayElementAtIndex(i);
                string name = entry.FindPropertyRelative("first").stringValue;
                Texture tex = entry.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;
                if (tex == null) continue;
                if (first == null) first = tex;
                foreach (string p in preferredNames)
                {
                    if (name == p) return tex;
                }
            }
            return preferredNames[0] == "_MainTex" ? first : null;
        }

        private static string SanitizeName(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace(' ', '_').Replace('|', '_');
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace("\\", "/");
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
