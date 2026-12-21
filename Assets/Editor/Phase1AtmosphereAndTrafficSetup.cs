using System;
using System.Collections.Generic;
using System.IO;
using TheBungalow.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TheBungalow.Editor
{
    /// <summary>
    /// Non-destructively updates World_Main.unity in-place (preserving Bungalow_Exterior, the forest, and clearing):
    /// 1. Opens both ends of Main_Highway (Z=0..1000) into a wide misty valley so there are no unnatural tunnel/trench walls.
    /// 2. Generates a seamless dark cloudy overcast skybox with zero visible sun, moody overcast fog, and soft diffused lighting.
    /// 3. Converts installed vehicle assets into normalized URP-ready prefabs under Assets/World/Prefabs/Vehicles (without touching original assets).
    /// 4. Wires Highway_Traffic with HighwayTrafficController for very sparse passing traffic disappearing into fog.
    /// </summary>
    public static class Phase1AtmosphereAndTrafficSetup
    {
        private const string ScenePath = "Assets/Scenes/World_Main.unity";
        private const string SkyTexPath = "Assets/World/Textures/Tex_OvercastCloudySky.png";
        private const string SkyMatPath = "Assets/World/Materials/Mat_OvercastCloudySky.mat";
        private const string VehiclePrefabDir = "Assets/World/Prefabs/Vehicles";
        private const string ConvertedMatDir = "Assets/World/Materials/Converted";

        // Horizon & fog color matched so highway ends, distant hills, and passing cars dissolve seamlessly into overcast mist
        private static readonly Color OvercastFogColor = new Color(0.46f, 0.50f, 0.53f, 1f);
        private const float OvercastFogDensity = 0.0085f;

        private struct VehicleSpec
        {
            public string SourcePath;
            public string OutName;
            public float TargetLengthMeters;
            public float ExtraYawDegrees;
        }

        // Selected variety from the 3 installed vehicle packages (original packages remain untouched)
        private static readonly VehicleSpec[] VehicleSpecs =
        {
            new VehicleSpec { SourcePath = "Assets/High Matters/Free American Sedans/Prefabs/Car.prefab", OutName = "Veh_AmericanSedan", TargetLengthMeters = 4.85f, ExtraYawDegrees = 0f },
            new VehicleSpec { SourcePath = "Assets/High Matters/Free American Sedans/Prefabs/Taxi.prefab", OutName = "Veh_AmericanTaxi", TargetLengthMeters = 4.85f, ExtraYawDegrees = 0f },
            new VehicleSpec { SourcePath = "Assets/High Matters/Free American Sedans/Prefabs/Police.prefab", OutName = "Veh_AmericanPolice", TargetLengthMeters = 4.85f, ExtraYawDegrees = 0f },

            new VehicleSpec { SourcePath = "Assets/Low poly vehicle pack lite/Prefab/sedan 1.prefab", OutName = "Veh_LiteSedan", TargetLengthMeters = 4.60f, ExtraYawDegrees = 0f },
            new VehicleSpec { SourcePath = "Assets/Low poly vehicle pack lite/Prefab/pickupTruck 1.prefab", OutName = "Veh_LitePickup", TargetLengthMeters = 5.10f, ExtraYawDegrees = 0f },
            new VehicleSpec { SourcePath = "Assets/Low poly vehicle pack lite/Prefab/van 4.prefab", OutName = "Veh_LiteVan", TargetLengthMeters = 5.05f, ExtraYawDegrees = 0f },
            new VehicleSpec { SourcePath = "Assets/Low poly vehicle pack lite/Prefab/hatchback 1.prefab", OutName = "Veh_LiteHatchback", TargetLengthMeters = 4.30f, ExtraYawDegrees = 0f },

            new VehicleSpec { SourcePath = "Assets/Hodaart/LowPoly Vehicle Collection 2/Prefabs/Car 01.prefab", OutName = "Veh_Hodaart01", TargetLengthMeters = 4.65f, ExtraYawDegrees = 0f },
            new VehicleSpec { SourcePath = "Assets/Hodaart/LowPoly Vehicle Collection 2/Prefabs/Car 02.prefab", OutName = "Veh_Hodaart02", TargetLengthMeters = 4.75f, ExtraYawDegrees = 0f },
            new VehicleSpec { SourcePath = "Assets/Hodaart/LowPoly Vehicle Collection 2/Prefabs/Car 04.prefab", OutName = "Veh_Hodaart04", TargetLengthMeters = 4.65f, ExtraYawDegrees = 0f },
            new VehicleSpec { SourcePath = "Assets/Hodaart/LowPoly Vehicle Collection 2/Prefabs/Car 06.prefab", OutName = "Veh_Hodaart06", TargetLengthMeters = 4.80f, ExtraYawDegrees = 0f },
        };

        [MenuItem("TheBungalow/Phase 1/Setup Overcast Sky, Fog & Sparse Highway Traffic")]
        public static void ApplyMenu()
        {
            ApplyAll();
        }

        public static void ApplyBatch()
        {
            ApplyAll();
        }

        public static void ApplyAll()
        {
            EnsureFolder("Assets/World/Textures");
            EnsureFolder("Assets/World/Materials");
            EnsureFolder(ConvertedMatDir);
            EnsureFolder(VehiclePrefabDir);

            // Open World_Main.unity without disturbing any existing objects
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.path.Replace("\\", "/").EndsWith(ScenePath))
            {
                if (!File.Exists(ScenePath))
                {
                    Debug.LogError($"[Phase1AtmosphereAndTrafficSetup] '{ScenePath}' not found.");
                    return;
                }
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            // 1. Open both North & South ends of Main_Highway into a misty valley and extend highway Z=0..1000
            Terrain terrain = UnityEngine.Object.FindAnyObjectByType<Terrain>();
            if (terrain != null && terrain.terrainData != null)
            {
                Phase1WorldBuilder.OpenHighwayEndsInPlace(terrain.terrainData);
            }
            else
            {
                Debug.LogWarning("[Phase1AtmosphereAndTrafficSetup] Terrain not found in World_Main.");
            }

            // 2. Generate seamless cloudy overcast skybox (no sun) + apply moody fog & diffused overcast light
            Material skyMat = CreateOrUpdateOvercastSkybox();
            ApplyOvercastLightingAndFog(skyMat);

            // 3. Build URP-converted, properly scaled & grounded vehicle prefabs from installed packages
            List<GameObject> readyPrefabs = BuildUrpVehiclePrefabs();

            // 4. Wire Highway_Traffic controller in World_Main.unity
            WireHighwayTrafficController(readyPrefabs);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"[Phase1AtmosphereAndTrafficSetup] Applied open highway ends, overcast cloudy sky (no sun), fog (density={OvercastFogDensity}), and {readyPrefabs.Count} URP highway traffic prefabs.");
        }

        #region Overcast Skybox & Fog

        private static Material CreateOrUpdateOvercastSkybox()
        {
            const int width = 2048;
            const int height = 1024;
            Color[] pixels = new Color[width * height];

            // Moody overcast horror storm palette (rich dark storm clouds & soft silver-grey breaks, zero sun disc)
            Color zenithDark = new Color(0.13f, 0.16f, 0.20f, 1f);
            Color cloudShadow = new Color(0.17f, 0.20f, 0.24f, 1f);
            Color cloudMid = new Color(0.37f, 0.41f, 0.46f, 1f);
            Color cloudHighlight = new Color(0.66f, 0.70f, 0.75f, 1f);
            Color groundHemisphere = new Color(0.30f, 0.33f, 0.36f, 1f);

            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height; // 0 = nadir, 0.5 = horizon, 1.0 = zenith
                float phi = (v - 0.5f) * Mathf.PI; // -pi/2 .. +pi/2
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width; // 0..1 around azimuth
                    float theta = u * Mathf.PI * 2f;

                    // Unit direction on the sky dome -> 100% seamless across u=0/1 and zero pole pinching!
                    float dx = cosPhi * Mathf.Cos(theta);
                    float dy = sinPhi;
                    float dz = cosPhi * Mathf.Sin(theta);

                    Color c;
                    if (dy >= 0f)
                    {
                        // Project dome coordinates onto a curved storm cloud deck (~10-14 cloud banks across the sky!)
                        float invDeck = 1f / (dy + 0.22f);
                        float cx = dx * invDeck * 2.6f;
                        float cz = dz * invDeck * 2.6f;

                        // Multi-octave fBM billowing storm cloud layers with domain warping
                        float warpX = (Fbm2D(cx * 0.65f + 3.1f, cz * 0.65f + 7.4f, 3) - 0.5f) * 1.4f;
                        float warpZ = (Fbm2D(cx * 0.65f + 19.3f, cz * 0.65f + 2.7f, 3) - 0.5f) * 1.4f;

                        float bigBanks = Fbm2D(cx * 0.85f + warpX + 11.2f, cz * 0.85f + warpZ + 5.8f, 5);
                        float midPuffs = Fbm2D(cx * 2.1f - warpZ * 0.5f + 27.5f, cz * 2.1f + warpX * 0.5f + 14.1f, 4);
                        float fineWisps = Fbm2D(cx * 5.2f + 43.1f, cz * 5.2f + 19.7f, 3);

                        float density = Mathf.Clamp01(bigBanks * 0.58f + midPuffs * 0.30f + fineWisps * 0.12f);
                        // Sculpt dramatic dark cloud bellies vs soft overcast silver-grey breaks (still 100% cloudy, zero sun)
                        density = Mathf.SmoothStep(0.32f, 0.68f, density);

                        Color cloudCol = Color.Lerp(cloudShadow, cloudMid, Mathf.SmoothStep(0.0f, 0.50f, density));
                        cloudCol = Color.Lerp(cloudCol, cloudHighlight, Mathf.SmoothStep(0.45f, 0.95f, density) * 0.90f);

                        // Slightly darker brooding storm canopy near zenith
                        float zenithWeight = Mathf.SmoothStep(0.45f, 0.98f, dy);
                        cloudCol = Color.Lerp(cloudCol, zenithDark, zenithWeight * 0.24f);

                        // Blend lower sky band smoothly into OvercastFogColor so horizon & fog dissolve seamlessly,
                        // while keeping dramatic clouds clearly visible right above the treetops
                        float horizonHaze = 1f - Mathf.SmoothStep(0.0f, 0.16f, dy);
                        c = Color.Lerp(cloudCol, OvercastFogColor, horizonHaze * horizonHaze * 0.90f + horizonHaze * 0.10f);
                    }
                    else
                    {
                        // Lower hemisphere below horizon: smooth blend from fog color to muted ground reflection
                        float below = Mathf.SmoothStep(0.0f, 0.30f, -dy);
                        c = Color.Lerp(OvercastFogColor, groundHemisphere, below);
                    }

                    c.a = 1f;
                    pixels[y * width + x] = c;
                }
            }

            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.SetPixels(pixels);
            tex.Apply();

            File.WriteAllBytes(SkyTexPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(SkyTexPath, ImportAssetOptions.ForceUpdate);
            TextureImporter ti = AssetImporter.GetAtPath(SkyTexPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.textureShape = TextureImporterShape.Texture2D;
                ti.sRGBTexture = true;
                ti.mipmapEnabled = false;
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }

            Texture2D savedSkyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SkyTexPath);
            Shader panoShader = Shader.Find("Skybox/Panoramic");
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            if (skyMat == null)
            {
                skyMat = new Material(panoShader);
                AssetDatabase.CreateAsset(skyMat, SkyMatPath);
            }
            else
            {
                skyMat.shader = panoShader;
            }

            skyMat.SetTexture("_MainTex", savedSkyTex);
            skyMat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 1f)); // 0.5 = 1x neutral exposure in Skybox/Panoramic
            skyMat.SetFloat("_Exposure", 1.0f);
            skyMat.SetFloat("_Rotation", 0f);
            skyMat.SetFloat("_Mapping", 1f); // 1 = Latitude Longitude Layout
            skyMat.SetFloat("_ImageType", 0f); // 0 = 360 Degrees
            skyMat.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
            skyMat.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
            EditorUtility.SetDirty(skyMat);
            return skyMat;
        }

        private static float Fbm2D(float x, float y, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                // Stretch Unity PerlinNoise (~0.25..0.75) to full 0..1 dynamic range so billowing storm clouds have crisp contrast
                float n = Mathf.Clamp01((Mathf.PerlinNoise(x * freq, y * freq) - 0.5f) * 1.95f + 0.5f);
                sum += n * amp;
                norm += amp;
                freq *= 2.04f;
                amp *= 0.5f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        private static void ApplyOvercastLightingAndFog(Material skyMat)
        {
            RenderSettings.skybox = skyMat;
            // Remove sun reference so no sun disc or sharp sun glare is ever visible through the clouds
            RenderSettings.sun = null;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.40f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.27f, 0.30f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.16f, 0.14f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = OvercastFogColor;
            RenderSettings.fogDensity = OvercastFogDensity;

            // Soften Directional Light into diffused cloudy daylight (no harsh sunny contrast)
            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (Light l in lights)
            {
                if (l.type == LightType.Directional)
                {
                    l.color = new Color(0.75f, 0.80f, 0.86f);
                    l.intensity = 0.88f;
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.48f;
                    l.transform.rotation = Quaternion.Euler(38f, -40f, 0f);
                    EditorUtility.SetDirty(l);
                }
            }

            DynamicGI.UpdateEnvironment();
        }

        #endregion

        #region URP Vehicle Prefab Conversion

        private static List<GameObject> BuildUrpVehiclePrefabs()
        {
            List<GameObject> results = new List<GameObject>();
            Dictionary<string, Material> matCache = new Dictionary<string, Material>();

            foreach (VehicleSpec spec in VehicleSpecs)
            {
                GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(spec.SourcePath);
                if (src == null)
                {
                    Debug.LogWarning($"[Phase1AtmosphereAndTrafficSetup] Vehicle prefab missing: {spec.SourcePath}");
                    continue;
                }

                GameObject root = new GameObject(spec.OutName);
                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(src);
                if (model == null)
                {
                    model = UnityEngine.Object.Instantiate(src);
                }
                else
                {
                    PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                }

                model.name = "Model";
                model.transform.SetParent(root.transform, false);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;

                // Strip any non-visual runtime components (cameras, audio, rigidbodies) from third-party vehicle prefabs
                foreach (Camera c in model.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (AudioListener al in model.GetComponentsInChildren<AudioListener>(true)) UnityEngine.Object.DestroyImmediate(al);
                foreach (AudioSource a in model.GetComponentsInChildren<AudioSource>(true)) UnityEngine.Object.DestroyImmediate(a);
                foreach (Rigidbody rb in model.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);

                // Convert any Built-in Standard / non-URP materials to clean URP Lit copies
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] srcMats = r.sharedMaterials;
                    Material[] dstMats = new Material[srcMats.Length];
                    for (int i = 0; i < srcMats.Length; i++)
                    {
                        dstMats[i] = ConvertVehicleMaterialIfNeeded(srcMats[i], spec.OutName, i, matCache);
                    }
                    r.sharedMaterials = dstMats;
                }

                // Measure raw bounds to orient longest axis along +Z, normalize realistic car length, and ground wheels at Y=0
                if (TryComputeRendererBounds(model, out Bounds rawBounds))
                {
                    float yaw = spec.ExtraYawDegrees;
                    if (rawBounds.size.x > rawBounds.size.z * 1.15f)
                    {
                        yaw += 90f;
                    }
                    model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

                    if (TryComputeRendererBounds(model, out Bounds rotBounds) && rotBounds.size.z > 0.01f)
                    {
                        float scaleFactor = spec.TargetLengthMeters / rotBounds.size.z;
                        model.transform.localScale *= scaleFactor;
                    }

                    if (TryComputeRendererBounds(model, out Bounds scaledBounds))
                    {
                        Vector3 centerOffset = new Vector3(
                            -scaledBounds.center.x,
                            -scaledBounds.min.y,
                            -scaledBounds.center.z);
                        model.transform.localPosition += centerOffset;
                    }
                }

                // Save all newly created URP materials before saving the prefab so prefab references are valid
                AssetDatabase.SaveAssets();

                string outPath = $"{VehiclePrefabDir}/{spec.OutName}.prefab";
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
                UnityEngine.Object.DestroyImmediate(root);

                if (saved != null)
                {
                    results.Add(saved);
                }
            }

            return results;
        }

        private static Material ConvertVehicleMaterialIfNeeded(Material src, string tag, int slot, Dictionary<string, Material> cache)
        {
            if (src == null) return null;

            // Keep already-URP materials (e.g. Hodaart LowPoly Vehicle Collection 2) directly without duplicating
            if (src.shader != null && src.shader.name.StartsWith("Universal Render Pipeline/", StringComparison.OrdinalIgnoreCase))
            {
                return src;
            }

            string srcPath = AssetDatabase.GetAssetPath(src);
            string cacheKey = !string.IsNullOrEmpty(srcPath)
                ? $"{srcPath}|{src.name}"
                : $"{tag}_{slot}_{src.name}";

            if (cache.TryGetValue(cacheKey, out Material cached) && cached != null)
            {
                return cached;
            }

            string safeName = SanitizeFileName($"Veh_{src.name}_{Math.Abs(cacheKey.GetHashCode()) % 10000}");
            string matPath = $"{ConvertedMatDir}/{safeName}.mat";

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            // Extract legacy Standard properties safely via SerializedObject
            Texture mainTex = GetMatTex(src, "_MainTex", "_BaseMap");
            Texture bumpTex = GetMatTex(src, "_BumpMap");
            Texture emissionTex = GetMatTex(src, "_EmissionMap");
            Color baseColor = GetMatColor(src, "_Color", "_BaseColor", Color.white);
            Color emissionColor = GetMatColor(src, "_EmissionColor", null, Color.black);
            float metallic = GetMatFloat(src, "_Metallic", 0.1f);
            float smoothness = GetMatFloat(src, "_Glossiness", GetMatFloat(src, "_Smoothness", 0.45f));
            float mode = GetMatFloat(src, "_Mode", 0f);

            bool isGlass = mode >= 2.5f
                || src.name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0
                || src.name.IndexOf("window", StringComparison.OrdinalIgnoreCase) >= 0;

            if (mainTex != null) mat.SetTexture("_BaseMap", mainTex);
            mat.SetColor("_BaseColor", baseColor);

            if (bumpTex != null)
            {
                mat.SetTexture("_BumpMap", bumpTex);
                mat.EnableKeyword("_NORMALMAP");
            }

            mat.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            mat.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));

            if (isGlass)
            {
                mat.SetFloat("_Surface", 1f); // Transparent
                mat.SetFloat("_Blend", 0f);   // Alpha
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_Smoothness", 0.85f);
                Color glassCol = baseColor;
                if (glassCol.a > 0.72f) glassCol.a = 0.42f;
                mat.SetColor("_BaseColor", glassCol);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                mat.SetFloat("_Surface", 0f); // Opaque
                mat.SetFloat("_ZWrite", 1f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Geometry;
            }

            bool hasEmission = emissionTex != null || (emissionColor.maxColorComponent > 0.02f);
            if (hasEmission)
            {
                if (emissionTex != null) mat.SetTexture("_EmissionMap", emissionTex);
                mat.SetColor("_EmissionColor", emissionColor);
                mat.EnableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(mat);
            cache[cacheKey] = mat;
            return mat;
        }

        private static Texture GetMatTex(Material m, string propA, string propB = null)
        {
            if (m.HasProperty(propA))
            {
                Texture t = m.GetTexture(propA);
                if (t != null) return t;
            }
            if (!string.IsNullOrEmpty(propB) && m.HasProperty(propB))
            {
                Texture t = m.GetTexture(propB);
                if (t != null) return t;
            }
            return null;
        }

        private static Color GetMatColor(Material m, string propA, string propB, Color fallback)
        {
            if (m.HasProperty(propA)) return m.GetColor(propA);
            if (!string.IsNullOrEmpty(propB) && m.HasProperty(propB)) return m.GetColor(propB);
            return fallback;
        }

        private static float GetMatFloat(Material m, string prop, float fallback)
        {
            return m.HasProperty(prop) ? m.GetFloat(prop) : fallback;
        }

        private static bool TryComputeRendererBounds(GameObject go, out Bounds bounds)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            bounds = new Bounds(go.transform.position, Vector3.zero);
            foreach (Renderer r in renderers)
            {
                if (r is ParticleSystemRenderer) continue;
                if (!hasBounds)
                {
                    bounds = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }
            return hasBounds;
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            return name.Replace(' ', '_');
        }

        #endregion

        #region Wire Highway Traffic

        private static void WireHighwayTrafficController(List<GameObject> prefabs)
        {
            // Repeatable: remove any existing Highway_Traffic controller first
            GameObject existing = GameObject.Find("Highway_Traffic");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing);
            }

            GameObject go = new GameObject("Highway_Traffic");
            HighwayTrafficController ctrl = go.AddComponent<HighwayTrafficController>();
            ctrl.highwayCenterX = 820f;
            ctrl.laneOffset = 2.05f;
            ctrl.startZ = 12f;
            ctrl.endZ = 988f;
            ctrl.roadSurfaceOffset = 0.055f;
            ctrl.initialSpawnDelay = 4f;
            ctrl.minSpawnInterval = 28f;
            ctrl.maxSpawnInterval = 65f;
            ctrl.maxActiveCars = 2;
            ctrl.minSpeed = 16f;
            ctrl.maxSpeed = 23f;
            ctrl.vehiclePrefabs = prefabs.ToArray();

            EditorUtility.SetDirty(go);
        }

        #endregion

        private static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
