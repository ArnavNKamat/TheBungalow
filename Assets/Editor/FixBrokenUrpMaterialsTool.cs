using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TheBungalow.Editor
{
    /// <summary>
    /// Fixes materials that Unity's Built-in -> URP Render Pipeline Converter cannot auto-convert:
    ///   - Hidden/InternalErrorShader (e.g. ZNS3D Vintage Living Room HDRP mats, Flooded_Grounds custom shaders)
    ///   - Custom/Refraction (BK_AlchemistHouse glass/jars)
    ///   - Legacy Shaders/Particles/* (BK_AlchemistHouse Flame/Smoke, Flooded_Grounds ATM_*)
    ///   - Nature/Tree Creator * (Flooded_Grounds/Content/Trees/SrcMaterials)
    ///   - Post Processing / Unlit debug materials
    /// Also fixes Reference Converter red errors (Default-Material in FpsController.prefab & Scene_A.unity).
    /// Preserves all Albedo, Normal, Metallic, AO, and Emission textures via SerializedObject before switching shaders.
    /// </summary>
    public static class FixBrokenUrpMaterialsTool
    {
        private struct SavedTex
        {
            public Texture Tex;
            public Vector2 Scale;
            public Vector2 Offset;
        }

        [MenuItem("TheBungalow/Fix Broken Materials & References (URP)")]
        public static void FixAllBrokenMaterialsAndReferences()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            Shader urpParticlesUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");

            if (urpLit == null || urpUnlit == null)
            {
                Debug.LogError("[FixBrokenUrpMaterials] Could not find URP Lit/Unlit shaders!");
                return;
            }

            int fixedMaterials = 0;
            int skippedAlreadyUrp = 0;

            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
            for (int i = 0; i < matGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                    continue;

                // Never touch already-URP TerrainDemoScene_URP or our custom skybox
                if (path.StartsWith("Assets/TerrainDemoScene_URP/", StringComparison.OrdinalIgnoreCase))
                {
                    skippedAlreadyUrp++;
                    continue;
                }

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                string shaderName = mat.shader != null ? mat.shader.name : string.Empty;
                if (IsAlreadyUrpOrValid(shaderName))
                {
                    skippedAlreadyUrp++;
                    continue;
                }

                bool isErrorShader = string.IsNullOrEmpty(shaderName) || shaderName.Contains("InternalErrorShader");
                bool isRefraction = shaderName.Equals("Custom/Refraction", StringComparison.OrdinalIgnoreCase);
                bool isLegacyParticle = shaderName.StartsWith("Legacy Shaders/Particles/", StringComparison.OrdinalIgnoreCase);
                bool isTreeCreator = shaderName.StartsWith("Nature/Tree Creator", StringComparison.OrdinalIgnoreCase);
                bool isPostDebug = shaderName.StartsWith("Post Processing/", StringComparison.OrdinalIgnoreCase)
                                || shaderName.Equals("Unlit/Texture", StringComparison.OrdinalIgnoreCase);

                if (!isErrorShader && !isRefraction && !isLegacyParticle && !isTreeCreator && !isPostDebug)
                    continue;

                // Extract saved textures & colors BEFORE changing shader (critical for Hidden/InternalErrorShader)
                Dictionary<string, SavedTex> savedTex = ReadSavedTextures(mat);
                Dictionary<string, Color> savedColors = ReadSavedColors(mat);

                if (isLegacyParticle && urpParticlesUnlit != null)
                {
                    ConvertToUrpParticle(mat, urpParticlesUnlit, shaderName, savedTex, savedColors);
                }
                else if (isPostDebug)
                {
                    ConvertToUrpUnlit(mat, urpUnlit, savedTex, savedColors);
                }
                else
                {
                    bool makeTransparent = isRefraction
                        || mat.name.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0
                        || mat.name.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0
                        || mat.name.IndexOf("Liquid", StringComparison.OrdinalIgnoreCase) >= 0;

                    bool makeAlphaClip = isTreeCreator &&
                        (mat.name.IndexOf("Branch", StringComparison.OrdinalIgnoreCase) >= 0
                         || mat.name.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0
                         || mat.name.IndexOf("Leaf", StringComparison.OrdinalIgnoreCase) >= 0)
                        || mat.name.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0;

                    ConvertToUrpLit(mat, urpLit, savedTex, savedColors, makeTransparent, makeAlphaClip);
                }

                EditorUtility.SetDirty(mat);
                fixedMaterials++;
            }

            AssetDatabase.SaveAssets();

            // Fix Reference Converter red errors (Default-Material in FpsController.prefab & Scene_A.unity)
            int fixedRefs = FixDefaultMaterialReferences();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[FixBrokenUrpMaterials] Done! Converted {fixedMaterials} broken/legacy materials to URP (skipped {skippedAlreadyUrp} already-URP materials) and fixed {fixedRefs} Default-Material references.");
        }

        private static bool IsAlreadyUrpOrValid(string shaderName)
        {
            if (string.IsNullOrEmpty(shaderName)) return false;
            return shaderName.StartsWith("Universal Render Pipeline/", StringComparison.OrdinalIgnoreCase)
                || shaderName.StartsWith("Shader Graphs/", StringComparison.OrdinalIgnoreCase)
                || shaderName.StartsWith("TextMeshPro/", StringComparison.OrdinalIgnoreCase)
                || shaderName.StartsWith("Skybox/", StringComparison.OrdinalIgnoreCase)
                || shaderName.StartsWith("Sprites/", StringComparison.OrdinalIgnoreCase)
                || shaderName.StartsWith("UI/", StringComparison.OrdinalIgnoreCase);
        }

        private static Dictionary<string, SavedTex> ReadSavedTextures(Material mat)
        {
            var dict = new Dictionary<string, SavedTex>(StringComparer.OrdinalIgnoreCase);
            using (var so = new SerializedObject(mat))
            {
                SerializedProperty texEnvs = so.FindProperty("m_SavedProperties.m_TexEnvs");
                if (texEnvs == null || !texEnvs.isArray) return dict;

                for (int i = 0; i < texEnvs.arraySize; i++)
                {
                    SerializedProperty entry = texEnvs.GetArrayElementAtIndex(i);
                    string propName = entry.FindPropertyRelative("first")?.stringValue;
                    SerializedProperty second = entry.FindPropertyRelative("second");
                    if (string.IsNullOrEmpty(propName) || second == null) continue;

                    Texture tex = second.FindPropertyRelative("m_Texture")?.objectReferenceValue as Texture;
                    if (tex == null) continue;

                    Vector2 scale = second.FindPropertyRelative("m_Scale")?.vector2Value ?? Vector2.one;
                    Vector2 offset = second.FindPropertyRelative("m_Offset")?.vector2Value ?? Vector2.zero;
                    dict[propName] = new SavedTex { Tex = tex, Scale = scale, Offset = offset };
                }
            }
            return dict;
        }

        private static Dictionary<string, Color> ReadSavedColors(Material mat)
        {
            var dict = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
            using (var so = new SerializedObject(mat))
            {
                SerializedProperty colors = so.FindProperty("m_SavedProperties.m_Colors");
                if (colors == null || !colors.isArray) return dict;

                for (int i = 0; i < colors.arraySize; i++)
                {
                    SerializedProperty entry = colors.GetArrayElementAtIndex(i);
                    string propName = entry.FindPropertyRelative("first")?.stringValue;
                    SerializedProperty second = entry.FindPropertyRelative("second");
                    if (string.IsNullOrEmpty(propName) || second == null) continue;
                    dict[propName] = second.colorValue;
                }
            }
            return dict;
        }

        private static bool TryGetFirstTex(Dictionary<string, SavedTex> dict, out SavedTex result, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (dict.TryGetValue(names[i], out result) && result.Tex != null)
                    return true;
            }
            result = default;
            return false;
        }

        private static Color GetFirstColor(Dictionary<string, Color> dict, Color fallback, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (dict.TryGetValue(names[i], out Color c))
                    return c;
            }
            return fallback;
        }

        private static void ConvertToUrpLit(
            Material mat,
            Shader urpLit,
            Dictionary<string, SavedTex> savedTex,
            Dictionary<string, Color> savedColors,
            bool transparent,
            bool alphaClip)
        {
            mat.shader = urpLit;
            mat.shaderKeywords = Array.Empty<string>();

            // Base Map / Albedo
            if (TryGetFirstTex(savedTex, out SavedTex baseTex, "_BaseMap", "_BaseColorMap", "_MainTex", "_Albedo", "_Diffuse"))
            {
                mat.SetTexture("_BaseMap", baseTex.Tex);
                mat.SetTextureScale("_BaseMap", baseTex.Scale == Vector2.zero ? Vector2.one : baseTex.Scale);
                mat.SetTextureOffset("_BaseMap", baseTex.Offset);
            }

            Color baseCol = GetFirstColor(savedColors, Color.white, "_BaseColor", "_Color", "_TintColor");
            if (baseCol.r < 0.01f && baseCol.g < 0.01f && baseCol.b < 0.01f && baseCol.a < 0.01f)
                baseCol = Color.white;

            if (transparent)
            {
                baseCol.a = Mathf.Clamp(baseCol.a > 0.05f && baseCol.a < 0.85f ? baseCol.a : 0.32f, 0.15f, 0.75f);
                mat.SetFloat("_Surface", 1f); // Transparent
                mat.SetFloat("_Blend", 0f);   // Alpha
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_Smoothness", 0.88f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else if (alphaClip)
            {
                baseCol.a = 1f;
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.45f);
                mat.SetFloat("_Cull", 0f); // Double-sided foliage
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                baseCol.a = 1f;
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_AlphaClip", 0f);
                mat.SetFloat("_ZWrite", 1f);
                mat.renderQueue = -1;
            }
            mat.SetColor("_BaseColor", baseCol);

            // Normal Map
            if (TryGetFirstTex(savedTex, out SavedTex bumpTex, "_BumpMap", "_NormalMap"))
            {
                mat.SetTexture("_BumpMap", bumpTex.Tex);
                mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }

            // Metallic / Smoothness
            if (TryGetFirstTex(savedTex, out SavedTex metTex, "_MetallicGlossMap", "_MaskMap"))
            {
                mat.SetTexture("_MetallicGlossMap", metTex.Tex);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            // Occlusion
            if (TryGetFirstTex(savedTex, out SavedTex aoTex, "_OcclusionMap", "_AO"))
            {
                mat.SetTexture("_OcclusionMap", aoTex.Tex);
                mat.SetFloat("_OcclusionStrength", 1.0f);
            }

            // Emission
            if (TryGetFirstTex(savedTex, out SavedTex emTex, "_EmissionMap", "_EmissiveColorMap"))
            {
                mat.SetTexture("_EmissionMap", emTex.Tex);
                Color emCol = GetFirstColor(savedColors, Color.white, "_EmissionColor", "_EmissiveColor");
                mat.SetColor("_EmissionColor", emCol);
                mat.EnableKeyword("_EMISSION");
            }
        }

        private static void ConvertToUrpParticle(
            Material mat,
            Shader urpParticlesUnlit,
            string oldShaderName,
            Dictionary<string, SavedTex> savedTex,
            Dictionary<string, Color> savedColors)
        {
            mat.shader = urpParticlesUnlit;
            mat.shaderKeywords = Array.Empty<string>();

            if (TryGetFirstTex(savedTex, out SavedTex baseTex, "_BaseMap", "_MainTex"))
            {
                mat.SetTexture("_BaseMap", baseTex.Tex);
                mat.SetTextureScale("_BaseMap", baseTex.Scale == Vector2.zero ? Vector2.one : baseTex.Scale);
                mat.SetTextureOffset("_BaseMap", baseTex.Offset);
            }

            Color tint = GetFirstColor(savedColors, Color.white, "_TintColor", "_BaseColor", "_Color");
            mat.SetColor("_BaseColor", tint);

            bool additive = oldShaderName.IndexOf("Additive", StringComparison.OrdinalIgnoreCase) >= 0;
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", additive ? 2f : 0f); // 2 = Additive, 0 = Alpha
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        private static void ConvertToUrpUnlit(
            Material mat,
            Shader urpUnlit,
            Dictionary<string, SavedTex> savedTex,
            Dictionary<string, Color> savedColors)
        {
            mat.shader = urpUnlit;
            mat.shaderKeywords = Array.Empty<string>();

            if (TryGetFirstTex(savedTex, out SavedTex baseTex, "_BaseMap", "_MainTex"))
            {
                mat.SetTexture("_BaseMap", baseTex.Tex);
            }
            Color col = GetFirstColor(savedColors, Color.white, "_BaseColor", "_Color");
            mat.SetColor("_BaseColor", col);
            mat.renderQueue = -1;
        }

        private static int FixDefaultMaterialReferences()
        {
            Material urpDefaultMat = GraphicsSettings.defaultRenderPipeline != null
                ? GraphicsSettings.defaultRenderPipeline.defaultMaterial
                : null;

            if (urpDefaultMat == null)
            {
                Debug.LogWarning("[FixBrokenUrpMaterials] Could not get URP default material from GraphicsSettings.");
                return 0;
            }

            int totalFixed = 0;

            // 1. Fix FpsController.prefab
            const string fpsPrefabPath = "Assets/Flooded_Grounds/Scripts/FPSController/FpsController.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(fpsPrefabPath) != null)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(fpsPrefabPath);
                int prefabFixed = ReplaceDefaultMaterialInHierarchy(root, urpDefaultMat);
                if (prefabFixed > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, fpsPrefabPath);
                    totalFixed += prefabFixed;
                }
                PrefabUtility.UnloadPrefabContents(root);
            }

            // 2. Fix Scene_A.unity (save & restore currently open scene safely)
            const string sceneAPath = "Assets/Flooded_Grounds/Scenes/Scene_A.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(sceneAPath) != null)
            {
                Scene activeBefore = SceneManager.GetActiveScene();
                string previousScenePath = activeBefore.path;

                if (activeBefore.isDirty)
                    EditorSceneManager.SaveScene(activeBefore);

                Scene sceneA = EditorSceneManager.OpenScene(sceneAPath, OpenSceneMode.Single);
                int sceneFixed = 0;
                foreach (GameObject go in sceneA.GetRootGameObjects())
                    sceneFixed += ReplaceDefaultMaterialInHierarchy(go, urpDefaultMat);

                if (sceneFixed > 0)
                {
                    EditorSceneManager.MarkSceneDirty(sceneA);
                    EditorSceneManager.SaveScene(sceneA);
                    totalFixed += sceneFixed;
                }

                if (!string.IsNullOrEmpty(previousScenePath) && !previousScenePath.Equals(sceneAPath, StringComparison.OrdinalIgnoreCase))
                    EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }

            return totalFixed;
        }

        private static int ReplaceDefaultMaterialInHierarchy(GameObject root, Material urpDefaultMat)
        {
            int count = 0;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in renderers)
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].name == "Default-Material")
                    {
                        mats[i] = urpDefaultMat;
                        changed = true;
                        count++;
                    }
                }
                if (changed)
                {
                    r.sharedMaterials = mats;
                    EditorUtility.SetDirty(r);
                }
            }
            return count;
        }
    }
}
