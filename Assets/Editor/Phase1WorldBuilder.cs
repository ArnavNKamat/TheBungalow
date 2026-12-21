using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TheBungalow.Editor
{
    /// <summary>
    /// Builds the Phase 1 outdoor world for TheBungalow:
    /// - 1000m x 1000m Terrain with natural ground grass (no flat blade lines), rolling hills, horizon ridges,
    ///   a large tree-covered sight-blocking hill, and a ~116m x 116m hidden clearing sized for Villa 1 / Villa 2.
    /// - Straight 2-way Main Highway with lane markings.
    /// - Continuous Forest Access Road branching left off the highway, smoothly graded into the terrain,
    ///   transitioning from paved -> cracked pavement -> rough dirt road.
    /// - Dense, non-grid URP trees, bushes, 3D grass patches, and natural cobble rocks from Flooded_Grounds.
    /// - Atmospheric URP lighting, fog, and VolumeProfile.
    /// </summary>
    public static class Phase1WorldBuilder
    {
        private const float WorldSize = 1000f;
        private const float TerrainHeight = 140f;
        private const float BaseGroundHeight = 20f;

        // Highway runs South -> North along X = 820m (turning LEFT = turning West / -X)
        private const float HighwayX = 820f;
        private const float HighwayStartZ = 0f;
        private const float HighwayEndZ = 1000f;
        private const float HighwayWidth = 8.5f;

        // Hidden clearing behind the large hill (sized generously for Villa1 / Villa2 + driveway & grounds)
        private static readonly Vector2 ClearingCenter = new Vector2(245f, 725f);
        private const float ClearingFlatRadius = 58f;   // ~116m x 116m flat core
        private const float ClearingBlendRadius = 88f;  // smooth surrounding apron
        private const float ClearingHeight = 24.5f;

        // Large sight-blocking hill + ridge between highway (X=820) and clearing (X=245, Z=725)
        private static readonly Vector2 MainHillCenter = new Vector2(515f, 595f);

        private const string OutputRoot = "Assets/World";
        private const string ScenePath = "Assets/Scenes/World_Main.unity";

        [MenuItem("TheBungalow/Phase 1/Build Outdoor World")]
        public static void BuildWorldMenu()
        {
            BuildWorld();
        }

        [MenuItem("TheBungalow/Phase 1/Update Hidden Forest Road (Preserve Scene)")]
        public static void UpdateHiddenForestRoadMenu()
        {
            UpdateHiddenForestRoadInPlace();
        }

        public static void BuildWorldBatch()
        {
            BuildWorld();
        }

        private static List<Vector2> GetForestRoadControlPoints()
        {
            // Disconnected from Main_Highway (X=820): begins ~145m deep inside the forest behind a thick treeline screen
            // so nothing is visible from the highway, while preserving the exact path around the hill to (245, 672).
            return new List<Vector2>
            {
                new Vector2(675f, 314f),           // Hidden overgrown start deep inside the forest (145m West of highway)
                new Vector2(648f, 318f),           // Emerging gradually from forest moss & weeds
                new Vector2(620f, 322f),           // Old cracked paved road curving west
                new Vector2(525f, 342f),           // Passing south of the large hill's steep core
                new Vector2(425f, 370f),           // Narrowing, cracked pavement
                new Vector2(332f, 422f),           // Curving around the hill's south-west flank
                new Vector2(262f, 498f),           // Transitioning to rough dirt road
                new Vector2(232f, 582f),           // Behind the hill in deep forest
                new Vector2(240f, 646f),           // Approaching clearing driveway
                new Vector2(245f, 672f)            // Meets southern edge of the clearing
            };
        }

        /// <summary>
        /// Updates ONLY the Forest_Access_Road and heals the former highway T-junction area (heightmap, splatmap,
        /// 3D grass, and concealing treeline) in-place inside World_Main.unity without touching Bungalow_Exterior!
        /// </summary>
        public static void UpdateHiddenForestRoadInPlace()
        {
            Scene worldScene = SceneManager.GetActiveScene();
            if (!worldScene.IsValid() || !worldScene.path.Replace("\\", "/").EndsWith(ScenePath))
            {
                if (!File.Exists(ScenePath))
                {
                    Debug.LogError($"[Phase1WorldBuilder] '{ScenePath}' not found.");
                    return;
                }
                worldScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            Terrain terrain = UnityEngine.Object.FindAnyObjectByType<Terrain>();
            if (terrain == null || terrain.terrainData == null)
            {
                Debug.LogError("[Phase1WorldBuilder] Terrain not found in World_Main.");
                return;
            }
            TerrainData terrainData = terrain.terrainData;

            List<RoadSample> roadSamples = SampleCatmullRomRoad(GetForestRoadControlPoints(), 170);
            ComputeSmoothRoadElevations(roadSamples);

            // 1. Heal heightmap ONLY in the eastern highway-to-forest junction corridor X=[600..845], Z=[245..365]
            int hRes = terrainData.heightmapResolution;
            int hx0 = Mathf.Clamp(Mathf.FloorToInt((600f / WorldSize) * (hRes - 1)), 0, hRes - 1);
            int hx1 = Mathf.Clamp(Mathf.CeilToInt((845f / WorldSize) * (hRes - 1)), 0, hRes - 1);
            int hz0 = Mathf.Clamp(Mathf.FloorToInt((245f / WorldSize) * (hRes - 1)), 0, hRes - 1);
            int hz1 = Mathf.Clamp(Mathf.CeilToInt((365f / WorldSize) * (hRes - 1)), 0, hRes - 1);

            int hw = hx1 - hx0 + 1;
            int hh = hz1 - hz0 + 1;
            float[,] subHeights = new float[hh, hw];
            for (int dz = 0; dz < hh; dz++)
            {
                float wz = ((hz0 + dz) / (float)(hRes - 1)) * WorldSize;
                for (int dx = 0; dx < hw; dx++)
                {
                    float wx = ((hx0 + dx) / (float)(hRes - 1)) * WorldSize;
                    float h = EvaluateWorldHeight(wx, wz, roadSamples);
                    subHeights[dz, dx] = Mathf.Clamp01(h / TerrainHeight);
                }
            }
            terrainData.SetHeights(hx0, hz0, subHeights);

            // 2. Heal terrain splatmap (alphamaps) in X=[600..845], Z=[245..365] so zero dirt/asphalt junction scar remains
            int aRes = terrainData.alphamapResolution;
            int ax0 = Mathf.Clamp(Mathf.FloorToInt((600f / WorldSize) * (aRes - 1)), 0, aRes - 1);
            int ax1 = Mathf.Clamp(Mathf.CeilToInt((845f / WorldSize) * (aRes - 1)), 0, aRes - 1);
            int az0 = Mathf.Clamp(Mathf.FloorToInt((245f / WorldSize) * (aRes - 1)), 0, aRes - 1);
            int az1 = Mathf.Clamp(Mathf.CeilToInt((365f / WorldSize) * (aRes - 1)), 0, aRes - 1);

            int aw = ax1 - ax0 + 1;
            int ah = az1 - az0 + 1;
            float[,,] subSplat = new float[ah, aw, 4];
            for (int dz = 0; dz < ah; dz++)
            {
                float wz = ((az0 + dz) / (float)(aRes - 1)) * WorldSize;
                for (int dx = 0; dx < aw; dx++)
                {
                    float wx = ((ax0 + dx) / (float)(aRes - 1)) * WorldSize;
                    float steep = terrainData.GetSteepness(wx / WorldSize, wz / WorldSize);
                    EvaluateSplatWeights(wx, wz, steep, roadSamples,
                        out float wGrass, out float wDirt, out float wMoss, out float wAsphalt);
                    subSplat[dz, dx, 0] = wGrass;
                    subSplat[dz, dx, 1] = wDirt;
                    subSplat[dz, dx, 2] = wMoss;
                    subSplat[dz, dx, 3] = wAsphalt;
                }
            }
            terrainData.SetAlphamaps(ax0, az0, subSplat);

            // 3. Regrow continuous 3D grass across the former 90-degree highway junction & blend wild grass over the hidden trailhead
            int dRes = terrainData.detailResolution;
            int protoCount = terrainData.detailPrototypes.Length;
            if (dRes > 0 && protoCount > 0)
            {
                int dx0 = Mathf.Clamp(Mathf.FloorToInt((600f / WorldSize) * (dRes - 1)), 0, dRes - 1);
                int dx1 = Mathf.Clamp(Mathf.CeilToInt((845f / WorldSize) * (dRes - 1)), 0, dRes - 1);
                int dz0 = Mathf.Clamp(Mathf.FloorToInt((245f / WorldSize) * (dRes - 1)), 0, dRes - 1);
                int dz1 = Mathf.Clamp(Mathf.CeilToInt((365f / WorldSize) * (dRes - 1)), 0, dRes - 1);

                int dw = dx1 - dx0 + 1;
                int dh = dz1 - dz0 + 1;
                int[][,] dMaps = new int[protoCount][,];
                for (int p = 0; p < protoCount; p++) dMaps[p] = new int[dh, dw];

                for (int dz = 0; dz < dh; dz++)
                {
                    int gy = dz0 + dz;
                    float wz = (gy / (float)(dRes - 1)) * WorldSize;
                    for (int dx = 0; dx < dw; dx++)
                    {
                        int gx = dx0 + dx;
                        float wx = (gx / (float)(dRes - 1)) * WorldSize;

                        float hwDist = Mathf.Abs(wx - HighwayX);
                        if (hwDist < 5.2f) continue;

                        RoadSample nr = GetNearestRoadSample(new Vector2(wx, wz), roadSamples, out float rd);
                        // Let grass grow right over the very first sunken 3.5% tip of the forgotten road so its start vanishes in tall grass!
                        float roadClear = nr.T < 0.035f
                            ? 0f
                            : Mathf.Lerp(nr.Width * 0.36f, nr.Width * 0.5f + 0.7f, Mathf.Clamp01((nr.T - 0.035f) / 0.08f));
                        if (rd < roadClear) continue;

                        float steep = terrainData.GetSteepness(wx / WorldSize, wz / WorldSize);
                        if (steep > 46f) continue;

                        float wave = Mathf.PerlinNoise(wx * 0.035f + 2.3f, wz * 0.035f + 5.7f);
                        int totalPatches = wave > 0.55f ? 4 : 3;
                        if (hwDist < 7.2f || (roadClear > 0f && rd < roadClear + 1.6f))
                        {
                            totalPatches = 1;
                        }

                        int pA = ((gx * 73 + gy * 37) & 0x7fffffff) % protoCount;
                        int pB = (pA + 1) % protoCount;
                        dMaps[pA][dz, dx] = (totalPatches + 1) / 2;
                        if (totalPatches > 1) dMaps[pB][dz, dx] = totalPatches / 2;
                    }
                }

                for (int p = 0; p < protoCount; p++)
                {
                    terrainData.SetDetailLayer(dx0, dz0, p, dMaps[p]);
                }
            }

            // 4. Plant natural concealing forest trees & wild bushes across the old junction gap X=[676..805], Z=[278..338]
            //    so a thick, unbroken treeline completely hides the forgotten forest road from Main_Highway!
            int treeProtoCount = terrainData.treePrototypes.Length;
            if (treeProtoCount > 0)
            {
                List<TreeInstance> kept = new List<TreeInstance>(terrainData.treeInstances.Length + 120);
                foreach (TreeInstance ti in terrainData.treeInstances)
                {
                    float tx = ti.position.x * WorldSize;
                    float tz = ti.position.z * WorldSize;
                    // Re-seed the former junction corridor [672..806] x [278..338] cleanly and ensure new trailhead stays clear
                    if (tx >= 672f && tx <= 806f && tz >= 278f && tz <= 338f) continue;
                    RoadSample nr = GetNearestRoadSample(new Vector2(tx, tz), roadSamples, out float rd);
                    if (rd < nr.Width * 0.5f + 5.2f) continue;
                    kept.Add(ti);
                }

                System.Random screenRng = new System.Random(440912);
                const float step = 8.5f;
                for (float gx = 674f; gx <= 804f; gx += step)
                {
                    for (float gz = 280f; gz <= 336f; gz += step)
                    {
                        float x = gx + (float)(screenRng.NextDouble() - 0.5) * step * 0.90f;
                        float z = gz + (float)(screenRng.NextDouble() - 0.5) * step * 0.90f;
                        if (Mathf.Abs(x - HighwayX) < 13.0f) continue;

                        RoadSample nr = GetNearestRoadSample(new Vector2(x, z), roadSamples, out float rd);
                        if (rd < nr.Width * 0.5f + 5.2f) continue;

                        // Dense concealing forest & bush screen at X=[678..752] right between the highway and hidden road start (675, 314),
                        // tapering out to natural scattered roadside trees near X=[755..804] so it blends invisibly with the rest of the highway!
                        float density = x < 748f
                            ? 0.88f
                            : Mathf.Lerp(0.55f, 0.16f, Mathf.InverseLerp(748f, 800f, x));
                        if (screenRng.NextDouble() > density) continue;

                        int protoIdx;
                        double roll = screenRng.NextDouble();
                        if (roll < 0.32 && treeProtoCount > 8) protoIdx = 8; // Extra wild bushes blocking low eye-level sightlines!
                        else if (roll < 0.37 && treeProtoCount > 7) protoIdx = 7;
                        else protoIdx = screenRng.Next(0, Mathf.Min(7, treeProtoCount));

                        float baseScale = protoIdx <= 2 || protoIdx == 7
                            ? Mathf.Lerp(0.60f, 0.94f, (float)screenRng.NextDouble())
                            : Mathf.Lerp(0.80f, 1.30f, (float)screenRng.NextDouble());
                        float yNorm = terrainData.GetInterpolatedHeight(x / WorldSize, z / WorldSize) / TerrainHeight;

                        kept.Add(new TreeInstance
                        {
                            position = new Vector3(x / WorldSize, yNorm, z / WorldSize),
                            prototypeIndex = protoIdx,
                            widthScale = baseScale * Mathf.Lerp(0.92f, 1.14f, (float)screenRng.NextDouble()),
                            heightScale = baseScale,
                            rotation = (float)(screenRng.NextDouble() * Mathf.PI * 2.0),
                            color = Color.Lerp(new Color(0.82f, 0.86f, 0.80f), Color.white, (float)screenRng.NextDouble()),
                            lightmapColor = Color.white
                        });
                    }
                }

                terrainData.SetTreeInstances(kept.ToArray(), true);
            }

            EditorUtility.SetDirty(terrainData);

            // 5. Update ForestRoad material/texture & rebuild both road meshes in-place on existing scene GameObjects
            Material highwayMat = CreateHighwayMaterial();
            Material forestRoadMat = CreateForestRoadMaterial();

            GameObject roadsRoot = GameObject.Find("Roads");
            if (roadsRoot == null) roadsRoot = new GameObject("Roads");

            Transform oldHw = roadsRoot.transform.Find("Main_Highway");
            if (oldHw != null) UnityEngine.Object.DestroyImmediate(oldHw.gameObject);
            Transform oldFr = roadsRoot.transform.Find("Forest_Access_Road");
            if (oldFr != null) UnityEngine.Object.DestroyImmediate(oldFr.gameObject);

            CreateHighwayMesh(roadsRoot.transform, terrainData, highwayMat);
            CreateForestAccessRoadMesh(roadsRoot.transform, terrainData, roadSamples, forestRoadMat);

            EditorSceneManager.MarkSceneDirty(worldScene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(worldScene);

            Debug.Log("[Phase1WorldBuilder] Updated Forest_Access_Road in-place: disconnected from Main_Highway and concealed behind natural grass & treeline.");
        }

        public static void BuildWorld()
        {
            Phase1AssetConverter.ClearCache();
            EnsureFolders();

            // 1. Define continuous spline for the hidden Forest Access Road (disconnected from Main_Highway, hidden behind treeline)
            List<Vector2> roadControlPoints = GetForestRoadControlPoints();

            List<RoadSample> roadSamples = SampleCatmullRomRoad(roadControlPoints, 170);
            ComputeSmoothRoadElevations(roadSamples);

            // 2. Create TerrainData, heightmap, layers, splatmap
            TerrainData terrainData = CreateAndConfigureTerrain(roadSamples);

            // 3. Create road textures & URP materials
            Material highwayMat = CreateHighwayMaterial();
            Material forestRoadMat = CreateForestRoadMaterial();

            // 4. Create new scene (leaves SampleScene.unity untouched)
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 5. Setup Terrain GameObject (configured so URP Lit trees render across the entire hill & forest)
            GameObject terrainObj = Terrain.CreateTerrainGameObject(terrainData);
            terrainObj.name = "World_Terrain";
            terrainObj.transform.position = Vector3.zero;
            Terrain terrain = terrainObj.GetComponent<Terrain>();
            terrain.detailObjectDistance = 115f;
            terrain.detailObjectDensity = 1.0f;
            terrain.treeDistance = 920f;
            terrain.treeBillboardDistance = 900f; // Keep 3D URP meshes visible across the hills (no legacy billboard shader in URP)
            terrain.treeCrossFadeLength = 20f;
            terrain.treeMaximumFullLODCount = 6500;

            // 6. Populate URP trees, bushes, and 3D grass patches
            int treeCount = PopulateVegetation(terrainData, roadSamples);

            // 7. Build Highway & Forest Access Road meshes conforming smoothly to terrain height
            GameObject roadsParent = new GameObject("Roads");
            CreateHighwayMesh(roadsParent.transform, terrainData, highwayMat);
            CreateForestAccessRoadMesh(roadsParent.transform, terrainData, roadSamples, forestRoadMat);

            // 8. Place natural small/medium cobble rocks along rough road & forest (no giant monolith pillars)
            int rockCount = PlaceNaturalRocks(terrainData, roadSamples);

            // 9. Setup Atmospheric Lighting, Fog, and URP Volume
            SetupAtmosphere();

            // 10. Add a default preview camera looking down the highway toward the forest turnoff & forested hill
            CreatePreviewCamera();

            // 11. Save Scene & Assets
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            Debug.Log($"[Phase1WorldBuilder] Successfully built '{ScenePath}' (Trees/Bushes: {treeCount}, CobbleRocks: {rockCount}).");
        }

        private static void EnsureFolders()
        {
            string[] folders =
            {
                "Assets/Scenes",
                OutputRoot,
                $"{OutputRoot}/Terrain",
                $"{OutputRoot}/Meshes",
                $"{OutputRoot}/Materials",
                $"{OutputRoot}/Textures",
                $"{OutputRoot}/Lighting"
            };

            foreach (string folder in folders)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    string parent = Path.GetDirectoryName(folder)?.Replace("\\", "/");
                    string name = Path.GetFileName(folder);
                    if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
                    {
                        AssetDatabase.CreateFolder(parent, name);
                    }
                }
            }
        }

        #region Terrain Generation

        /// <summary>
        /// Evaluates natural un-graded terrain elevation (hills, ridges, rolling noise) before road/clearing flattening.
        /// </summary>
        private static float EvaluateNaturalTerrainHeight(float x, float z)
        {
            float n1 = Mathf.PerlinNoise(x * 0.0042f + 11.3f, z * 0.0042f + 7.1f);
            float n2 = Mathf.PerlinNoise(x * 0.014f + 3.7f, z * 0.014f + 19.4f);
            float n3 = Mathf.PerlinNoise(x * 0.045f + 21.1f, z * 0.045f + 8.6f);
            float h = BaseGroundHeight + (n1 - 0.45f) * 8.5f + (n2 - 0.5f) * 2.6f + (n3 - 0.5f) * 0.7f;

            // Large sight-blocking hill between highway (X=820) and clearing (X=245, Z=725)
            // Broad base (215m x 255m) so slopes stay natural (<35 deg) and hold dense forest trees up to the peak!
            float hillDist = EllipticalDistance(new Vector2(x, z), MainHillCenter, 215f, 255f, -0.32f);
            if (hillDist < 1f)
            {
                float hillProfile = Mathf.Pow(SmoothFalloff(hillDist), 1.18f);
                float lump = Mathf.PerlinNoise(x * 0.016f + 7f, z * 0.016f + 3f);
                h += hillProfile * (64f + lump * 12f); // Peak ~92-96m (72-76m above base ground)
            }

            // Secondary northern-eastern ridge connecting the main hill northward so clearing is 100% hidden
            float ridgeDist = EllipticalDistance(new Vector2(x, z), new Vector2(545f, 805f), 210f, 155f, 0.22f);
            if (ridgeDist < 1f)
            {
                float lump = Mathf.PerlinNoise(x * 0.018f + 15f, z * 0.018f + 9f);
                h += SmoothFalloff(ridgeDist) * (46f + lump * 8f);
            }

            // Southern shoulder knoll near the middle of the access road to block early sightlines
            float southKnoll = EllipticalDistance(new Vector2(x, z), new Vector2(410f, 520f), 145f, 125f, 0.15f);
            if (southKnoll < 1f)
            {
                h += SmoothFalloff(southKnoll) * 32f;
            }

            // Distant horizon hills around perimeter (East beyond highway, West, North, South)
            float eastHorizon = Mathf.InverseLerp(875f, 998f, x);
            float westHorizon = Mathf.InverseLerp(125f, 5f, x);
            float northHorizon = Mathf.InverseLerp(860f, 998f, z);
            float southHorizon = Mathf.InverseLerp(95f, 5f, z);

            // Open a wide natural misty valley through the North & South horizon ridges around Main_Highway (X=820)
            // so the highway never cuts into a dead-end trench/tunnel; both ends fade naturally into overcast fog.
            float hwValley = SmoothStep(Mathf.Clamp01((Mathf.Abs(x - HighwayX) - 65f) / 110f));
            northHorizon *= hwValley;
            southHorizon *= hwValley;

            float horizonMask = Mathf.Max(Mathf.Max(eastHorizon, westHorizon), Mathf.Max(northHorizon, southHorizon));
            if (horizonMask > 0f)
            {
                float ridgeNoise = Mathf.PerlinNoise(x * 0.0075f + 41f, z * 0.0075f + 13f);
                h += Mathf.Pow(horizonMask, 1.35f) * (24f + ridgeNoise * 34f);
            }

            return h;
        }

        private static void ComputeSmoothRoadElevations(List<RoadSample> samples)
        {
            int n = samples.Count;
            float[] raw = new float[n];
            for (int i = 0; i < n; i++)
            {
                raw[i] = EvaluateNaturalTerrainHeight(samples[i].Position.x, samples[i].Position.y);
            }

            // Smooth moving average so the road has a gentle, realistic grade along the terrain contour
            float[] smooth = new float[n];
            const int window = 14;
            for (int i = 0; i < n; i++)
            {
                float sum = 0f;
                int count = 0;
                for (int k = Mathf.Max(0, i - window); k <= Mathf.Min(n - 1, i + window); k++)
                {
                    sum += raw[k];
                    count++;
                }
                smooth[i] = sum / count;
            }

            float startGroundElev = raw[0];
            for (int i = 0; i < n; i++)
            {
                RoadSample s = samples[i];
                float h = smooth[i];

                // Pin hidden eastern start smoothly to natural forest floor elevation, and western end smoothly to clearing elevation
                float startPin = 1f - SmoothStep(Mathf.Clamp01(s.T / 0.12f));
                float endPin = SmoothStep(Mathf.Clamp01((s.T - 0.82f) / 0.18f));

                h = Mathf.Lerp(h, startGroundElev, startPin);
                h = Mathf.Lerp(h, ClearingHeight, endPin);

                s.Elevation = h;
                samples[i] = s;
            }
        }

        private static float EvaluateWorldHeight(float x, float z, List<RoadSample> roadSamples)
        {
            float h = EvaluateNaturalTerrainHeight(x, z);

            // 1. Flatten Main Highway corridor (along X = HighwayX) with wide gentle roadside shoulders
            float hwDist = Mathf.Abs(x - HighwayX);
            if (hwDist < 24f && z >= HighwayStartZ - 12f && z <= HighwayEndZ + 12f)
            {
                float t = Mathf.Clamp01((hwDist - 5.5f) / 18.5f);
                float highwayElev = BaseGroundHeight + 0.4f;
                h = Mathf.Lerp(highwayElev, h, SmoothStep(t));
            }

            // 2. Flatten Hidden Bungalow Clearing (~116m x 116m flat core + wide outer apron)
            float clearDist = Vector2.Distance(new Vector2(x, z), ClearingCenter);
            if (clearDist < ClearingBlendRadius)
            {
                float t = Mathf.Clamp01((clearDist - ClearingFlatRadius) / (ClearingBlendRadius - ClearingFlatRadius));
                h = Mathf.Lerp(ClearingHeight, h, SmoothStep(t));
            }

            // 3. Smoothly grade Forest Access Roadbed with a wide 15m blend apron (eliminates sharp dikes/berms)
            RoadSample nearest = GetNearestRoadSample(new Vector2(x, z), roadSamples, out float distToRoad);
            float coreHalf = nearest.Width * 0.5f + 0.8f;
            const float apronWidth = 15f;
            if (distToRoad < coreHalf + apronWidth)
            {
                float t = Mathf.Clamp01((distToRoad - coreHalf) / apronWidth);
                h = Mathf.Lerp(nearest.Elevation, h, SmoothStep(t));
            }

            return h;
        }

        private static TerrainData CreateAndConfigureTerrain(List<RoadSample> roadSamples)
        {
            string terrainPath = $"{OutputRoot}/Terrain/BungalowWorld_TerrainData.asset";
            TerrainData terrainData = AssetDatabase.LoadAssetAtPath<TerrainData>(terrainPath);
            if (terrainData == null)
            {
                terrainData = new TerrainData();
                AssetDatabase.CreateAsset(terrainData, terrainPath);
            }

            const int heightRes = 513;
            const int alphaRes = 512;

            terrainData.heightmapResolution = heightRes;
            terrainData.size = new Vector3(WorldSize, TerrainHeight, WorldSize);
            terrainData.alphamapResolution = alphaRes;
            terrainData.SetDetailResolution(1024, 16);
            terrainData.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);

            // Generate a pure procedural top-down meadow grass ground texture (zero mudflat veins or blade lines)
            string groundGrassTexPath = CreateTopDownGrassGroundTexture();
            string deepGrassTexPath = CreateTopDownForestGrassTexture();

            TerrainLayer grassLayer = CreateOrUpdateTerrainLayer(
                $"{OutputRoot}/Terrain/Layer_Grass.terrainlayer",
                groundGrassTexPath,
                null,
                new Vector2(14f, 14f));

            TerrainLayer dirtLayer = CreateOrUpdateTerrainLayer(
                $"{OutputRoot}/Terrain/Layer_Dirt.terrainlayer",
                "Assets/Flooded_Grounds/Content/Textures/GR_Dirt1_AS.tif",
                "Assets/Flooded_Grounds/Content/Textures/GR_Dirt1_N.tif",
                new Vector2(13f, 13f));

            TerrainLayer mossLayer = CreateOrUpdateTerrainLayer(
                $"{OutputRoot}/Terrain/Layer_Moss.terrainlayer",
                deepGrassTexPath,
                null,
                new Vector2(31f, 31f));

            TerrainLayer asphaltLayer = CreateOrUpdateTerrainLayer(
                $"{OutputRoot}/Terrain/Layer_Asphalt.terrainlayer",
                "Assets/Flooded_Grounds/Content/Textures/GR_Asphalt1_AS.tif",
                "Assets/Flooded_Grounds/Content/Textures/GR_Asphalt1_N.tif",
                new Vector2(10f, 10f));

            terrainData.terrainLayers = new[] { grassLayer, dirtLayer, mossLayer, asphaltLayer };

            // Build Heightmap
            float[,] heights = new float[heightRes, heightRes];
            for (int y = 0; y < heightRes; y++)
            {
                float worldZ = (y / (float)(heightRes - 1)) * WorldSize;
                for (int x = 0; x < heightRes; x++)
                {
                    float worldX = (x / (float)(heightRes - 1)) * WorldSize;
                    float h = EvaluateWorldHeight(worldX, worldZ, roadSamples);
                    heights[y, x] = Mathf.Clamp01(h / TerrainHeight);
                }
            }
            terrainData.SetHeights(0, 0, heights);

            // Paint Splatmap (0: Meadow Grass, 1: Dirt, 2: Forest Moss, 3: Asphalt)
            float[,,] splat = new float[alphaRes, alphaRes, 4];
            for (int y = 0; y < alphaRes; y++)
            {
                float worldZ = (y / (float)(alphaRes - 1)) * WorldSize;
                for (int x = 0; x < alphaRes; x++)
                {
                    float worldX = (x / (float)(alphaRes - 1)) * WorldSize;
                    float steep = terrainData.GetSteepness(worldX / WorldSize, worldZ / WorldSize);
                    EvaluateSplatWeights(worldX, worldZ, steep, roadSamples,
                        out float wGrass, out float wDirt, out float wMoss, out float wAsphalt);
                    splat[y, x, 0] = wGrass;
                    splat[y, x, 1] = wDirt;
                    splat[y, x, 2] = wMoss;
                    splat[y, x, 3] = wAsphalt;
                }
            }
            terrainData.SetAlphamaps(0, 0, splat);

            EditorUtility.SetDirty(terrainData);
            return terrainData;
        }

        private static string CreateTopDownGrassGroundTexture()
        {
            return GenerateSeamlessTurfTexture(
                $"{OutputRoot}/Textures/Tex_GroundGrass.png",
                new Color(0.14f, 0.26f, 0.09f, 0.04f),
                new Color(0.22f, 0.36f, 0.13f, 0.04f),
                11.7f);
        }

        private static string CreateTopDownForestGrassTexture()
        {
            return GenerateSeamlessTurfTexture(
                $"{OutputRoot}/Textures/Tex_ForestGrass.png",
                new Color(0.11f, 0.21f, 0.07f, 0.04f),
                new Color(0.18f, 0.30f, 0.11f, 0.04f),
                47.3f);
        }

        private static string GenerateSeamlessTurfTexture(string texPath, Color darkTone, Color lightTone, float seedOffset)
        {
            const int size = 1024;
            Color[] outPix = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)size;
                float ay = ny * Mathf.PI * 2f;
                float cy = Mathf.Cos(ay);
                float sy = Mathf.Sin(ay);

                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)size;
                    float ax = nx * Mathf.PI * 2f;
                    float cx = Mathf.Cos(ax);
                    float sx = Mathf.Sin(ax);

                    // Isotropic 4D-torus projected Perlin noise: 100% seamless and zero directional lines/streaks
                    float nLow = Mathf.PerlinNoise(seedOffset + cx * 1.6f + cy * 0.9f, seedOffset + sx * 1.6f + sy * 0.9f);
                    float nMid = Mathf.PerlinNoise(seedOffset + 13f + cx * 5.2f - sy * 3.1f, seedOffset + 7f + sx * 5.2f + cy * 3.1f);
                    float nHigh = Mathf.PerlinNoise(seedOffset + 29f + cx * 16f + sy * 11f, seedOffset + 19f + sx * 16f - cy * 11f);

                    float blend = Mathf.Clamp01(nLow * 0.45f + nMid * 0.35f + nHigh * 0.20f);

                    // Fine isotropic turf micro-speckle
                    uint hash = (uint)(x * 374761393 + y * 668265263 + (int)(seedOffset * 100f));
                    hash = (hash ^ (hash >> 13)) * 1274126177;
                    float micro = ((hash & 1023) / 1023f - 0.5f) * 0.042f;

                    Color c = Color.Lerp(darkTone, lightTone, blend);
                    c.r = Mathf.Clamp01(c.r + micro * 0.85f);
                    c.g = Mathf.Clamp01(c.g + micro * 1.05f);
                    c.b = Mathf.Clamp01(c.b + micro * 0.65f);
                    c.a = 0.04f;
                    outPix[y * size + x] = c;
                }
            }

            Texture2D outTex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            outTex.SetPixels(outPix);
            outTex.Apply();

            File.WriteAllBytes(texPath, outTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(outTex);
            AssetDatabase.ImportAsset(texPath);
            return texPath;
        }

        private static TerrainLayer CreateOrUpdateTerrainLayer(string assetPath, string diffusePath, string normalPath, Vector2 tileSize)
        {
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(assetPath);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, assetPath);
            }

            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(diffusePath);
            layer.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            layer.tileSize = tileSize;
            layer.normalScale = 0.45f;
            layer.smoothness = 0.05f;
            layer.metallic = 0f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static void EvaluateSplatWeights(float x, float z, float steepness, List<RoadSample> roadSamples,
            out float wGrass, out float wDirt, out float wMoss, out float wAsphalt)
        {
            float macro = Mathf.PerlinNoise(x * 0.014f + 5.2f, z * 0.014f + 9.8f);

            // Pure Meadow Grass (14m tile) + Forest Grass (31m tile) on open ground — keep GR_Dirt1 (mudflat veins) off grasslands!
            float forestDepth = Mathf.InverseLerp(780f, 450f, x);
            wMoss = Mathf.Clamp01(Mathf.Lerp(0.25f, 0.68f, forestDepth) * (0.60f + 0.75f * macro));
            wDirt = Mathf.Clamp01(Mathf.InverseLerp(26f, 42f, steepness) * 0.55f); // Dirt only on very steep slopes & roads
            wGrass = Mathf.Max(0.05f, 1f - wMoss - wDirt);
            wAsphalt = 0f;

            // Highway gravel/dirt shoulders
            float hwDist = Mathf.Abs(x - HighwayX);
            if (hwDist < 7.2f && z >= HighwayStartZ && z <= HighwayEndZ)
            {
                float shoulder = 1f - Mathf.Clamp01((hwDist - 4.3f) / 2.9f);
                wDirt = Mathf.Max(wDirt, shoulder * 0.85f);
                wGrass *= (1f - shoulder * 0.8f);
                wMoss *= (1f - shoulder * 0.8f);
            }

            // Access road under-paint & shoulders (fading out to pure forest grass at the hidden eastern trailhead T < 0.08)
            RoadSample nearest = GetNearestRoadSample(new Vector2(x, z), roadSamples, out float distToRoad);
            float shoulderW = nearest.Width * 0.5f + 2.2f;
            if (distToRoad < shoulderW)
            {
                float headFade = SmoothStep(Mathf.Clamp01(nearest.T / 0.08f));
                float factor = (1f - Mathf.Clamp01((distToRoad - nearest.Width * 0.35f) / 2.2f)) * headFade;
                if (nearest.T < 0.35f)
                {
                    wAsphalt = Mathf.Max(wAsphalt, factor * 0.45f);
                    wDirt = Mathf.Max(wDirt, factor * 0.55f);
                }
                else
                {
                    wDirt = Mathf.Max(wDirt, factor * 0.85f);
                    wMoss = Mathf.Max(wMoss, factor * 0.20f * nearest.T);
                }
                wGrass *= (1f - factor * 0.85f);
            }

            // Clearing surface: pure natural meadow & forest grass blend (zero mudflat ripple lines)
            float clearDist = Vector2.Distance(new Vector2(x, z), ClearingCenter);
            if (clearDist < ClearingFlatRadius)
            {
                float patch = Mathf.PerlinNoise(x * 0.04f + 2f, z * 0.04f + 8f);
                wGrass = Mathf.Lerp(0.45f, 0.80f, patch);
                wMoss = 1f - wGrass;
                wDirt = 0f;
                wAsphalt = 0f;
            }

            float sum = wGrass + wDirt + wMoss + wAsphalt;
            if (sum > 0.0001f)
            {
                wGrass /= sum;
                wDirt /= sum;
                wMoss /= sum;
                wAsphalt /= sum;
            }
        }

        #endregion

        #region Road Spline & Meshes

        public struct RoadSample
        {
            public Vector2 Position;
            public Vector2 Tangent;
            public float T;
            public float Width;
            public float Elevation;
        }

        private static List<RoadSample> SampleCatmullRomRoad(List<Vector2> pts, int totalSamples)
        {
            List<RoadSample> result = new List<RoadSample>(totalSamples + 1);
            int segCount = pts.Count - 1;

            for (int i = 0; i <= totalSamples; i++)
            {
                float t = i / (float)totalSamples;
                float scaled = t * segCount;
                int seg = Mathf.Min(Mathf.FloorToInt(scaled), segCount - 1);
                float localT = scaled - seg;

                Vector2 p0 = pts[Mathf.Max(seg - 1, 0)];
                Vector2 p1 = pts[seg];
                Vector2 p2 = pts[Mathf.Min(seg + 1, pts.Count - 1)];
                Vector2 p3 = pts[Mathf.Min(seg + 2, pts.Count - 1)];

                Vector2 pos = CatmullRom(p0, p1, p2, p3, localT);
                Vector2 nextPos = CatmullRom(p0, p1, p2, p3, Mathf.Min(localT + 0.01f, 1f));
                Vector2 tangent = (nextPos - pos).sqrMagnitude > 1e-6f ? (nextPos - pos).normalized : Vector2.left;

                // Hidden eastern start tapers up organically from 1.9m (overgrown forgotten trailhead) -> 5.0m (old cracked road) -> 3.8m (rough dirt)
                float headTaper = SmoothStep(Mathf.Clamp01(t / 0.09f));
                float mainWidth = Mathf.Lerp(5.0f, 3.8f, SmoothStep(t));
                float width = Mathf.Lerp(1.9f, mainWidth, headTaper);

                result.Add(new RoadSample
                {
                    Position = pos,
                    Tangent = tangent,
                    T = t,
                    Width = width,
                    Elevation = BaseGroundHeight + 0.4f
                });
            }

            return result;
        }

        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );
        }

        private static RoadSample GetNearestRoadSample(Vector2 pos, List<RoadSample> samples, out float minDist)
        {
            minDist = float.MaxValue;
            RoadSample best = samples[0];
            for (int i = 0; i < samples.Count; i++)
            {
                float d = Vector2.Distance(pos, samples[i].Position);
                if (d < minDist)
                {
                    minDist = d;
                    best = samples[i];
                }
            }
            return best;
        }

        /// <summary>
        /// Opens both North (Z=840..1000) and South (Z=0..140) ends of Main_Highway into a smooth misty valley
        /// and extends Main_Highway edge-to-edge (Z=0..1000) in-place without touching Bungalow_Exterior or the forest.
        /// </summary>
        internal static void OpenHighwayEndsInPlace(TerrainData terrainData)
        {
            if (terrainData == null) return;

            List<RoadSample> roadSamples = SampleCatmullRomRoad(GetForestRoadControlPoints(), 170);
            ComputeSmoothRoadElevations(roadSamples);

            // Patch 1: South highway end [X: 620..1000, Z: 0..140]
            // Patch 2: North highway end [X: 620..1000, Z: 840..1000]
            UpdateTerrainPatchInPlace(terrainData, roadSamples, 620f, 1000f, 0f, 140f);
            UpdateTerrainPatchInPlace(terrainData, roadSamples, 620f, 1000f, 840f, 1000f);

            // Reseat tree Y-heights in those two valley patches and clear any trees sitting on the newly extended Z=0..22 / Z=978..1000 asphalt
            TreeInstance[] existingTrees = terrainData.treeInstances;
            List<TreeInstance> updatedTrees = new List<TreeInstance>(existingTrees.Length);
            foreach (TreeInstance ti in existingTrees)
            {
                float tx = ti.position.x * WorldSize;
                float tz = ti.position.z * WorldSize;
                bool inEndZone = tx >= 618f && (tz <= 142f || tz >= 838f);
                if (inEndZone)
                {
                    if (Mathf.Abs(tx - HighwayX) < 12.0f) continue;
                    TreeInstance copy = ti;
                    float newY = terrainData.GetInterpolatedHeight(tx / WorldSize, tz / WorldSize);
                    copy.position = new Vector3(ti.position.x, newY / TerrainHeight, ti.position.z);
                    updatedTrees.Add(copy);
                }
                else
                {
                    updatedTrees.Add(ti);
                }
            }
            terrainData.SetTreeInstances(updatedTrees.ToArray(), false);
            EditorUtility.SetDirty(terrainData);

            // Rebuild MainHighway.asset spanning Z=0..1000 and update the existing Main_Highway object in-place
            RebuildMainHighwayMeshInPlace(terrainData);
        }

        private static void UpdateTerrainPatchInPlace(TerrainData terrainData, List<RoadSample> roadSamples,
            float minX, float maxX, float minZ, float maxZ)
        {
            int hRes = terrainData.heightmapResolution;
            int hx0 = Mathf.Clamp(Mathf.FloorToInt((minX / WorldSize) * (hRes - 1)), 0, hRes - 1);
            int hx1 = Mathf.Clamp(Mathf.CeilToInt((maxX / WorldSize) * (hRes - 1)), 0, hRes - 1);
            int hz0 = Mathf.Clamp(Mathf.FloorToInt((minZ / WorldSize) * (hRes - 1)), 0, hRes - 1);
            int hz1 = Mathf.Clamp(Mathf.CeilToInt((maxZ / WorldSize) * (hRes - 1)), 0, hRes - 1);

            int hw = hx1 - hx0 + 1;
            int hh = hz1 - hz0 + 1;
            float[,] subHeights = new float[hh, hw];
            for (int dz = 0; dz < hh; dz++)
            {
                float wz = ((hz0 + dz) / (float)(hRes - 1)) * WorldSize;
                for (int dx = 0; dx < hw; dx++)
                {
                    float wx = ((hx0 + dx) / (float)(hRes - 1)) * WorldSize;
                    float h = EvaluateWorldHeight(wx, wz, roadSamples);
                    subHeights[dz, dx] = Mathf.Clamp01(h / TerrainHeight);
                }
            }
            terrainData.SetHeights(hx0, hz0, subHeights);

            int aRes = terrainData.alphamapResolution;
            int ax0 = Mathf.Clamp(Mathf.FloorToInt((minX / WorldSize) * (aRes - 1)), 0, aRes - 1);
            int ax1 = Mathf.Clamp(Mathf.CeilToInt((maxX / WorldSize) * (aRes - 1)), 0, aRes - 1);
            int az0 = Mathf.Clamp(Mathf.FloorToInt((minZ / WorldSize) * (aRes - 1)), 0, aRes - 1);
            int az1 = Mathf.Clamp(Mathf.CeilToInt((maxZ / WorldSize) * (aRes - 1)), 0, aRes - 1);

            int aw = ax1 - ax0 + 1;
            int ah = az1 - az0 + 1;
            float[,,] subSplat = new float[ah, aw, 4];
            for (int dz = 0; dz < ah; dz++)
            {
                float wz = ((az0 + dz) / (float)(aRes - 1)) * WorldSize;
                for (int dx = 0; dx < aw; dx++)
                {
                    float wx = ((ax0 + dx) / (float)(aRes - 1)) * WorldSize;
                    float steep = terrainData.GetSteepness(wx / WorldSize, wz / WorldSize);
                    EvaluateSplatWeights(wx, wz, steep, roadSamples,
                        out float wGrass, out float wDirt, out float wMoss, out float wAsphalt);
                    subSplat[dz, dx, 0] = wGrass;
                    subSplat[dz, dx, 1] = wDirt;
                    subSplat[dz, dx, 2] = wMoss;
                    subSplat[dz, dx, 3] = wAsphalt;
                }
            }
            terrainData.SetAlphamaps(ax0, az0, subSplat);

            // Clear 3D grass from the newly extended asphalt strip (Z=0..25 and Z=975..1000) & regrow gently along shoulders
            int dRes = terrainData.detailResolution;
            int protoCount = terrainData.detailPrototypes.Length;
            if (dRes > 0 && protoCount > 0)
            {
                int dx0 = Mathf.Clamp(Mathf.FloorToInt(((HighwayX - 18f) / WorldSize) * (dRes - 1)), 0, dRes - 1);
                int dx1 = Mathf.Clamp(Mathf.CeilToInt(((HighwayX + 18f) / WorldSize) * (dRes - 1)), 0, dRes - 1);
                int dz0 = Mathf.Clamp(Mathf.FloorToInt((minZ / WorldSize) * (dRes - 1)), 0, dRes - 1);
                int dz1 = Mathf.Clamp(Mathf.CeilToInt((maxZ / WorldSize) * (dRes - 1)), 0, dRes - 1);

                int dw = dx1 - dx0 + 1;
                int dh = dz1 - dz0 + 1;
                for (int p = 0; p < protoCount; p++)
                {
                    int[,] layer = terrainData.GetDetailLayer(dx0, dz0, dw, dh, p);
                    int rows = layer.GetLength(0);
                    int cols = layer.GetLength(1);
                    for (int dz = 0; dz < rows; dz++)
                    {
                        for (int dx = 0; dx < cols; dx++)
                        {
                            float wx = ((dx0 + dx) / (float)(dRes - 1)) * WorldSize;
                            if (Mathf.Abs(wx - HighwayX) < 5.3f)
                            {
                                layer[dz, dx] = 0;
                            }
                        }
                    }
                    terrainData.SetDetailLayer(dx0, dz0, p, layer);
                }
            }
        }

        private static void RebuildMainHighwayMeshInPlace(TerrainData terrainData)
        {
            const int segments = 160;
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            float halfW = HighwayWidth * 0.5f;
            float length = HighwayEndZ - HighwayStartZ;

            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float z = Mathf.Lerp(HighwayStartZ, HighwayEndZ, t);

                float yLeft = terrainData.GetInterpolatedHeight((HighwayX - halfW) / WorldSize, z / WorldSize) + 0.045f;
                float yRight = terrainData.GetInterpolatedHeight((HighwayX + halfW) / WorldSize, z / WorldSize) + 0.045f;

                verts.Add(new Vector3(HighwayX - halfW, yLeft, z));
                verts.Add(new Vector3(HighwayX + halfW, yRight, z));

                uvs.Add(new Vector2(0f, t * (length / 12f)));
                uvs.Add(new Vector2(1f, t * (length / 12f)));

                if (i < segments)
                {
                    int idx = i * 2;
                    tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
                    tris.Add(idx + 1); tris.Add(idx + 2); tris.Add(idx + 3);
                }
            }

            Mesh mesh = new Mesh { name = "MainHighway" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            string meshPath = $"{OutputRoot}/Meshes/MainHighway.asset";
            SaveMeshAsset(mesh, meshPath);

            GameObject hwGo = GameObject.Find("Main_Highway");
            if (hwGo != null)
            {
                Mesh savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                MeshFilter mf = hwGo.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = savedMesh;
                MeshCollider mc = hwGo.GetComponent<MeshCollider>();
                if (mc != null)
                {
                    mc.sharedMesh = null;
                    mc.sharedMesh = savedMesh;
                }
            }
        }

        private static void CreateHighwayMesh(Transform parent, TerrainData terrainData, Material mat)
        {
            const int segments = 140;
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            float halfW = HighwayWidth * 0.5f;
            float length = HighwayEndZ - HighwayStartZ;

            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float z = Mathf.Lerp(HighwayStartZ, HighwayEndZ, t);

                float yLeft = terrainData.GetInterpolatedHeight((HighwayX - halfW) / WorldSize, z / WorldSize) + 0.045f;
                float yRight = terrainData.GetInterpolatedHeight((HighwayX + halfW) / WorldSize, z / WorldSize) + 0.045f;

                verts.Add(new Vector3(HighwayX - halfW, yLeft, z));
                verts.Add(new Vector3(HighwayX + halfW, yRight, z));

                uvs.Add(new Vector2(0f, t * (length / 12f)));
                uvs.Add(new Vector2(1f, t * (length / 12f)));

                if (i < segments)
                {
                    int idx = i * 2;
                    tris.Add(idx);
                    tris.Add(idx + 2);
                    tris.Add(idx + 1);

                    tris.Add(idx + 1);
                    tris.Add(idx + 2);
                    tris.Add(idx + 3);
                }
            }

            Mesh mesh = new Mesh { name = "MainHighway" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            string meshPath = $"{OutputRoot}/Meshes/MainHighway.asset";
            SaveMeshAsset(mesh, meshPath);

            GameObject go = new GameObject("Main_Highway");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        }

        private static void CreateForestAccessRoadMesh(Transform parent, TerrainData terrainData, List<RoadSample> samples, Material mat)
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            for (int i = 0; i < samples.Count; i++)
            {
                RoadSample s = samples[i];
                Vector2 perp = new Vector2(-s.Tangent.y, s.Tangent.x);
                float halfW = s.Width * 0.5f;

                Vector2 leftPos = s.Position + perp * halfW;
                Vector2 centerPos = s.Position;
                Vector2 rightPos = s.Position - perp * halfW;

                float yLeft = terrainData.GetInterpolatedHeight(leftPos.x / WorldSize, leftPos.y / WorldSize) + 0.03f;
                float yCenter = terrainData.GetInterpolatedHeight(centerPos.x / WorldSize, centerPos.y / WorldSize) + 0.045f;
                float yRight = terrainData.GetInterpolatedHeight(rightPos.x / WorldSize, rightPos.y / WorldSize) + 0.03f;

                float startSink = Mathf.SmoothStep(0.055f, 0f, Mathf.Clamp01(s.T / 0.06f));
                float endSink = Mathf.SmoothStep(0f, 0.02f, Mathf.InverseLerp(0.80f, 1f, s.T));
                float sink = startSink + endSink;

                verts.Add(new Vector3(leftPos.x, yLeft - sink, leftPos.y));
                verts.Add(new Vector3(centerPos.x, yCenter - sink, centerPos.y));
                verts.Add(new Vector3(rightPos.x, yRight - sink, rightPos.y));

                uvs.Add(new Vector2(0f, s.T));
                uvs.Add(new Vector2(0.5f, s.T));
                uvs.Add(new Vector2(1f, s.T));

                if (i < samples.Count - 1)
                {
                    int r0 = i * 3;
                    int r1 = (i + 1) * 3;

                    // Left strip
                    tris.Add(r0); tris.Add(r1); tris.Add(r0 + 1);
                    tris.Add(r0 + 1); tris.Add(r1); tris.Add(r1 + 1);

                    // Right strip
                    tris.Add(r0 + 1); tris.Add(r1 + 1); tris.Add(r0 + 2);
                    tris.Add(r0 + 2); tris.Add(r1 + 1); tris.Add(r1 + 2);
                }
            }

            Mesh mesh = new Mesh { name = "ForestAccessRoad" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            string meshPath = $"{OutputRoot}/Meshes/ForestAccessRoad.asset";
            SaveMeshAsset(mesh, meshPath);

            GameObject go = new GameObject("Forest_Access_Road");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        }

        private static void SaveMeshAsset(Mesh mesh, string path)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.Clear();
                existing.name = mesh.name;
                existing.SetVertices(mesh.vertices);
                existing.SetUVs(0, mesh.uv);
                existing.SetTriangles(mesh.triangles, 0);
                existing.RecalculateNormals();
                existing.RecalculateBounds();
                EditorUtility.SetDirty(existing);
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, path);
            }
        }

        private static Material CreateHighwayMaterial()
        {
            Texture2D asphaltSrc = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Flooded_Grounds/Content/Textures/GR_Asphalt1_AS.tif");
            Texture2D roadTex = CreateReadableSample(asphaltSrc, 256, 256);

            Color[] pixels = roadTex.GetPixels();
            for (int y = 0; y < 256; y++)
            {
                for (int x = 0; x < 256; x++)
                {
                    Color c = pixels[y * 256 + x];
                    c.r *= 0.72f;
                    c.g *= 0.72f;
                    c.b *= 0.74f;
                    c.a = 1f;

                    float u = x / 255f;
                    float v = y / 255f;

                    if ((u > 0.055f && u < 0.085f) || (u > 0.915f && u < 0.945f))
                    {
                        c = Color.Lerp(c, new Color(0.82f, 0.82f, 0.80f, 1f), 0.85f);
                    }

                    if (u > 0.485f && u < 0.515f && v < 0.55f)
                    {
                        c = Color.Lerp(c, new Color(0.82f, 0.66f, 0.24f, 1f), 0.9f);
                    }

                    pixels[y * 256 + x] = c;
                }
            }
            roadTex.SetPixels(pixels);
            roadTex.Apply();

            string texPath = $"{OutputRoot}/Textures/Tex_HighwayMarkings.png";
            File.WriteAllBytes(texPath, roadTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(roadTex);
            AssetDatabase.ImportAsset(texPath);
            Texture2D savedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            string matPath = $"{OutputRoot}/Materials/Mat_Highway.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", savedTex);
            mat.SetFloat("_Smoothness", 0.20f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateForestRoadMaterial()
        {
            Texture2D asphaltSrc = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Flooded_Grounds/Content/Textures/GR_Asphalt1_AS.tif");
            Texture2D dirtSrc = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Flooded_Grounds/Content/Textures/GR_Dirt1_AS.tif");
            Texture2D mossSrc = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Flooded_Grounds/Content/Textures/GR_Moss1_AS.tif");

            Texture2D aTex = CreateReadableSample(asphaltSrc, 256, 256);
            Texture2D dTex = CreateReadableSample(dirtSrc, 256, 256);
            Texture2D mTex = CreateReadableSample(mossSrc, 256, 256);

            Color[] aPix = aTex.GetPixels();
            Color[] dPix = dTex.GetPixels();
            Color[] mPix = mTex.GetPixels();

            const int w = 256;
            const int h = 2048;
            Texture2D outTex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            Color[] outPix = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                int ty = (y * 8) % 256;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    int tileIdx = ty * 256 + x;

                    Color asphalt = aPix[tileIdx] * 0.76f;
                    Color dirt = dPix[tileIdx] * 0.84f;
                    Color moss = mPix[tileIdx] * 0.78f;

                    // Overgrown forgotten forest start (0..0.12) -> old cracked pavement (0.12..0.62) -> rough dirt road (0.62..1.0)
                    float dirtBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.72f, v));
                    float startOvergrowth = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.14f));
                    float crackNoise = Mathf.PerlinNoise(u * 14f + 3f, v * 52f + 11f);
                    if (v > 0.08f && v < 0.78f && crackNoise > 0.54f)
                    {
                        dirtBlend = Mathf.Max(dirtBlend, Mathf.InverseLerp(0.54f, 0.72f, crackNoise));
                    }

                    Color col = Color.Lerp(asphalt, dirt, Mathf.Max(dirtBlend, startOvergrowth * 0.45f));

                    // Wheel tracks vs center/edge moss encroachment (extra heavy moss & weeds over the forgotten hidden trailhead!)
                    float centerGrass = Mathf.Exp(-Mathf.Pow((u - 0.5f) * 8f, 2f)) * Mathf.InverseLerp(0.45f, 0.95f, v) * 0.45f;
                    float edgeDist = Mathf.Abs(u - 0.5f) * 2f;
                    float edgeMoss = Mathf.Clamp01((edgeDist - 0.48f) * 2.1f) * Mathf.Max(startOvergrowth, Mathf.InverseLerp(0.10f, 0.85f, v));
                    col = Color.Lerp(col, moss, Mathf.Clamp01(edgeMoss * 0.88f + centerGrass + startOvergrowth * 0.65f));
                    col.a = 1f;

                    outPix[y * w + x] = col;
                }
            }

            outTex.SetPixels(outPix);
            outTex.Apply();

            string texPath = $"{OutputRoot}/Textures/Tex_ForestRoad.png";
            File.WriteAllBytes(texPath, outTex.EncodeToPNG());

            UnityEngine.Object.DestroyImmediate(aTex);
            UnityEngine.Object.DestroyImmediate(dTex);
            UnityEngine.Object.DestroyImmediate(mTex);
            UnityEngine.Object.DestroyImmediate(outTex);

            AssetDatabase.ImportAsset(texPath);
            Texture2D savedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            string matPath = $"{OutputRoot}/Materials/Mat_ForestRoad.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", savedTex);
            mat.SetFloat("_Smoothness", 0.10f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D CreateReadableSample(Texture2D source, int width, int height)
        {
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(source, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;

            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        #endregion

        #region Vegetation & Natural Props

        private static int PopulateVegetation(TerrainData terrainData, List<RoadSample> roadSamples)
        {
            (string path, Phase1AssetConverter.Kind kind)[] vegSources =
            {
                ("Assets/Flooded_Grounds/Prefabs/Nature/Trees/TreeCreator_Tall_A.prefab", Phase1AssetConverter.Kind.Tree),
                ("Assets/Flooded_Grounds/Prefabs/Nature/Trees/TreeCreator_Tall_B.prefab", Phase1AssetConverter.Kind.Tree),
                ("Assets/Flooded_Grounds/Prefabs/Nature/Trees/TreeCreator_Tall_C.prefab", Phase1AssetConverter.Kind.Tree),
                ("Assets/Flooded_Grounds/Prefabs/Nature/Trees/TreeCreator_Small_A.prefab", Phase1AssetConverter.Kind.Tree),
                ("Assets/Flooded_Grounds/Prefabs/Nature/Trees/TreeCreator_Small_B.prefab", Phase1AssetConverter.Kind.Tree),
                ("Assets/Flooded_Grounds/Prefabs/Nature/Trees/TreeCreator_Crinkly_A.prefab", Phase1AssetConverter.Kind.Tree),
                ("Assets/Flooded_Grounds/Prefabs/Nature/Trees/TreeCreator_Crinkly_B.prefab", Phase1AssetConverter.Kind.Tree),
                ("Assets/Flooded_Grounds/Prefabs/Nature/Trees/TreeCreator_Tall_C_Dead.prefab", Phase1AssetConverter.Kind.Tree),
                ("Assets/Flooded_Grounds/Prefabs/Nature/Trees/TreeCreator_Bush_A.prefab", Phase1AssetConverter.Kind.Tree)
            };

            List<TreePrototype> prototypes = new List<TreePrototype>();
            foreach (var src in vegSources)
            {
                GameObject prefab = Phase1AssetConverter.GetUrpPrefab(src.path, src.kind);
                if (prefab != null)
                {
                    prototypes.Add(new TreePrototype { prefab = prefab, bendFactor = 0.2f });
                }
            }
            terrainData.treePrototypes = prototypes.ToArray();
            terrainData.RefreshPrototypes();

            System.Random rng = new System.Random(198407);
            List<TreeInstance> instances = new List<TreeInstance>(6000);

            // Non-grid organic jittered sampling across the entire 1000m x 1000m terrain (including the hills!)
            const float cell = 10.5f;
            for (float gx = 16f; gx < WorldSize - 16f; gx += cell)
            {
                for (float gz = 16f; gz < WorldSize - 16f; gz += cell)
                {
                    float x = gx + (float)(rng.NextDouble() - 0.5) * cell * 0.95f;
                    float z = gz + (float)(rng.NextDouble() - 0.5) * cell * 0.95f;

                    // Keep clear of Main Highway
                    if (Mathf.Abs(x - HighwayX) < 12.5f) continue;

                    // Allow trees across hills and slopes up to 44 degrees
                    float steep = terrainData.GetSteepness(x / WorldSize, z / WorldSize);
                    if (steep > 44f) continue;

                    // Keep clear of Forest Access Road (wider clearance so tree canopies arch over without blocking the road)
                    RoadSample nearest = GetNearestRoadSample(new Vector2(x, z), roadSamples, out float distToRoad);
                    if (distToRoad < nearest.Width * 0.5f + 5.5f) continue;

                    // Keep clear of the Hidden Bungalow Clearing
                    float clearDist = Vector2.Distance(new Vector2(x, z), ClearingCenter);
                    if (clearDist < ClearingFlatRadius + 3f) continue;

                    // Organic clumping noise + increasing density from highway into the deep forest & hills
                    float clump = Mathf.PerlinNoise(x * 0.018f + 31f, z * 0.018f + 17f);
                    float density;
                    if (x > 765f)
                    {
                        density = 0.14f * (0.5f + clump); // Scattered trees along highway & eastern grassland
                    }
                    else if (x > 610f)
                    {
                        density = Mathf.Lerp(0.28f, 0.72f, Mathf.InverseLerp(765f, 610f, x)) * (0.65f + 0.6f * clump);
                    }
                    else
                    {
                        density = 0.90f; // Thick forest covering the large hill, ridges, and deep woods
                    }

                    // Extra dense forest wall surrounding the hidden clearing
                    if (clearDist >= ClearingFlatRadius + 3f && clearDist < ClearingBlendRadius + 35f)
                    {
                        density = 0.95f;
                    }

                    if (rng.NextDouble() > density) continue;

                    // Choose tree species naturally (mix of tall, medium, crinkly, occasional dead trees, and wild bushes)
                    int protoIdx;
                    double roll = rng.NextDouble();
                    if (roll < 0.05 && prototypes.Count > 7) protoIdx = 7;          // Dead tree
                    else if (roll < 0.22 && prototypes.Count > 8) protoIdx = 8;     // Wild forest bush
                    else protoIdx = rng.Next(0, Mathf.Min(7, prototypes.Count));    // Living canopy trees

                    // Flooded_Grounds tall trees are ~35-42m native height; scale 0.55..0.95 gives realistic 20-38m forest trees
                    float baseScale = protoIdx <= 2 || protoIdx == 7
                        ? Mathf.Lerp(0.55f, 0.92f, (float)rng.NextDouble())
                        : Mathf.Lerp(0.75f, 1.25f, (float)rng.NextDouble());

                    float yNorm = terrainData.GetInterpolatedHeight(x / WorldSize, z / WorldSize) / TerrainHeight;

                    instances.Add(new TreeInstance
                    {
                        position = new Vector3(x / WorldSize, yNorm, z / WorldSize),
                        prototypeIndex = protoIdx,
                        widthScale = baseScale * Mathf.Lerp(0.90f, 1.12f, (float)rng.NextDouble()),
                        heightScale = baseScale,
                        rotation = (float)(rng.NextDouble() * Mathf.PI * 2.0),
                        color = Color.Lerp(new Color(0.82f, 0.86f, 0.80f), Color.white, (float)rng.NextDouble()),
                        lightmapColor = Color.white
                    });
                }
            }

            terrainData.SetTreeInstances(instances.ToArray(), true);

            // Dense, continuous 3D tapered-blade grass carpet (pure 3D curved blades + GPU instancing, no flat texture cards)
            GameObject[] bladePatchPrefabs = CreateDense3DBladeGrassPrefabs();

            List<DetailPrototype> detailProtos = new List<DetailPrototype>();
            for (int gi = 0; gi < bladePatchPrefabs.Length; gi++)
            {
                detailProtos.Add(new DetailPrototype
                {
                    prototype = bladePatchPrefabs[gi],
                    usePrototypeMesh = true,
                    useInstancing = true,
                    renderMode = DetailRenderMode.VertexLit,
                    minWidth = 0.95f,
                    maxWidth = 1.25f,
                    minHeight = 0.75f,
                    maxHeight = 1.30f,
                    healthyColor = Color.white,
                    dryColor = new Color(0.95f, 0.94f, 0.86f, 1f),
                    noiseSpread = 0.55f
                });
            }

            if (detailProtos.Count > 0)
            {
                terrainData.detailPrototypes = detailProtos.ToArray();
                int detailRes = terrainData.detailResolution;
                int protoCount = detailProtos.Count;
                int[][,] maps = new int[protoCount][,];
                for (int p = 0; p < protoCount; p++) maps[p] = new int[detailRes, detailRes];

                System.Random grassRng = new System.Random(90210);
                for (int y = 0; y < detailRes; y++)
                {
                    float wz = (y / (float)(detailRes - 1)) * WorldSize;
                    for (int x = 0; x < detailRes; x++)
                    {
                        float wx = (x / (float)(detailRes - 1)) * WorldSize;
                        float hwDist = Mathf.Abs(wx - HighwayX);
                        if (hwDist < 5.2f) continue;

                        RoadSample nr = GetNearestRoadSample(new Vector2(wx, wz), roadSamples, out float rd);
                        float roadClear = Mathf.Lerp(nr.Width * 0.5f + 0.9f, nr.Width * 0.36f, nr.T);
                        if (rd < roadClear) continue;

                        float steep = terrainData.GetSteepness(wx / WorldSize, wz / WorldSize);
                        if (steep > 46f) continue;

                        // Continuous lush carpet across meadows, hillsides, and clearing (tapering gently right at road shoulders)
                        float wave = Mathf.PerlinNoise(wx * 0.035f + 2.3f, wz * 0.035f + 5.7f);
                        int totalPatches = wave > 0.55f ? 4 : 3;

                        if (hwDist < 7.2f || rd < roadClear + 1.8f)
                        {
                            totalPatches = 1;
                        }

                        int pA = grassRng.Next(protoCount);
                        int pB = (pA + 1) % protoCount;
                        maps[pA][y, x] = (totalPatches + 1) / 2;
                        if (totalPatches > 1)
                        {
                            maps[pB][y, x] = totalPatches / 2;
                        }
                    }
                }

                for (int p = 0; p < protoCount; p++)
                {
                    terrainData.SetDetailLayer(0, 0, p, maps[p]);
                }
            }

            return instances.Count;
        }

        private static GameObject[] CreateDense3DBladeGrassPrefabs()
        {
            if (!AssetDatabase.IsValidFolder($"{OutputRoot}/Prefabs"))
                AssetDatabase.CreateFolder(OutputRoot, "Prefabs");

            // 1. Generate 256x256 opaque blade surface texture (4 natural blade color strips with fine leaf veins & root AO)
            const int w = 256;
            const int h = 256;
            Color[] pix = new Color[w * h];

            Color[] roots =
            {
                new Color(0.08f, 0.18f, 0.05f, 1f),
                new Color(0.07f, 0.16f, 0.04f, 1f),
                new Color(0.10f, 0.20f, 0.06f, 1f),
                new Color(0.11f, 0.17f, 0.06f, 1f) // Weathered olive-gold blade variant
            };
            Color[] mids =
            {
                new Color(0.21f, 0.44f, 0.13f, 1f),
                new Color(0.17f, 0.38f, 0.11f, 1f),
                new Color(0.27f, 0.49f, 0.15f, 1f),
                new Color(0.34f, 0.41f, 0.16f, 1f)
            };
            Color[] tips =
            {
                new Color(0.35f, 0.58f, 0.20f, 1f),
                new Color(0.29f, 0.50f, 0.17f, 1f),
                new Color(0.44f, 0.63f, 0.23f, 1f),
                new Color(0.47f, 0.44f, 0.21f, 1f)
            };

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    int strip = Mathf.Clamp(x / 64, 0, 3);
                    float localU = (x % 64) / 63f; // 0..1 across single blade width

                    Color baseCol = v < 0.5f
                        ? Color.Lerp(roots[strip], mids[strip], v * 2f)
                        : Color.Lerp(mids[strip], tips[strip], (v - 0.5f) * 2f);

                    // Subtle longitudinal grass leaf veins + center midrib shading
                    float vein = Mathf.Sin(localU * Mathf.PI * 10f) * 0.025f;
                    float midrib = 1f - Mathf.Exp(-Mathf.Pow((localU - 0.5f) * 9f, 2f)) * 0.12f;
                    float edgeHighlight = Mathf.SmoothStep(0.35f, 1f, Mathf.Abs(localU - 0.5f) * 2f) * 0.05f;

                    // Occasional natural speckle on weathered blades
                    float fleck = Mathf.PerlinNoise(x * 0.18f + strip * 13f, y * 0.08f + 7f);
                    if (strip == 3 && fleck > 0.66f && v > 0.3f)
                    {
                        baseCol = Color.Lerp(baseCol, new Color(0.54f, 0.50f, 0.28f, 1f), (fleck - 0.66f) * 1.8f);
                    }

                    Color c = baseCol * midrib;
                    c.r = Mathf.Clamp01(c.r + vein + edgeHighlight);
                    c.g = Mathf.Clamp01(c.g + vein * 1.2f + edgeHighlight);
                    c.b = Mathf.Clamp01(c.b + vein * 0.6f + edgeHighlight * 0.5f);
                    c.a = 1f;
                    pix[y * w + x] = c;
                }
            }

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            tex.SetPixels(pix);
            tex.Apply();

            string texPath = $"{OutputRoot}/Textures/Tex_NaturalGrassBlades.png";
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);

            TextureImporter importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null)
            {
                importer.alphaIsTransparency = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            Texture2D savedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            // 2. Opaque GPU-instanced URP Lit material (two-sided, gentle waxy grass sheen, zero alpha-clip overdraw!)
            string matPath = $"{OutputRoot}/Materials/Mat_NaturalGrassTuft.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", savedTex);
            mat.SetTexture("_MainTex", savedTex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_AlphaClip", 0f);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f);
            mat.SetFloat("_Smoothness", 0.22f);
            mat.SetFloat("_Metallic", 0f);
            mat.enableInstancing = true;
            mat.renderQueue = 2000;
            mat.SetOverrideTag("RenderType", "Opaque");
            EditorUtility.SetDirty(mat);

            // 3. Build 3 varied 3D curved-blade patch prefabs (42 real 3D tapered blades per patch)
            GameObject patchA = Build3DBladePatchPrefab("BladeGrassPatch_A", 1011, mat);
            GameObject patchB = Build3DBladePatchPrefab("BladeGrassPatch_B", 2027, mat);
            GameObject patchC = Build3DBladePatchPrefab("BladeGrassPatch_C", 3089, mat);
            return new[] { patchA, patchB, patchC };
        }

        private static GameObject Build3DBladePatchPrefab(string name, int seed, Material mat)
        {
            System.Random rng = new System.Random(seed);
            const int bladesPerPatch = 42;
            const float patchSpan = 1.18f; // Slightly larger than 0.98m cell so patches interlock seamlessly

            List<Vector3> verts = new List<Vector3>(bladesPerPatch * 7);
            List<Vector2> uvs = new List<Vector2>(bladesPerPatch * 7);
            List<Vector3> normals = new List<Vector3>(bladesPerPatch * 7);
            List<int> tris = new List<int>(bladesPerPatch * 15);

            for (int i = 0; i < bladesPerPatch; i++)
            {
                float bx = ((float)rng.NextDouble() - 0.5f) * patchSpan;
                float bz = ((float)rng.NextDouble() - 0.5f) * patchSpan;
                Vector3 root = new Vector3(bx, -0.02f, bz); // Sunk 2cm so roots anchor solidly into slopes

                float yaw = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                Vector3 widthDir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Vector3 bendDir = new Vector3(-widthDir.z, 0f, widthDir.x);

                float height = Mathf.Lerp(0.38f, 0.78f, (float)rng.NextDouble());
                float halfW = Mathf.Lerp(0.017f, 0.026f, (float)rng.NextDouble());
                float bend = Mathf.Lerp(0.08f, 0.32f, (float)rng.NextDouble());

                // Pick one of the 4 blade color strips (88% green variants 0..2, 12% weathered variant 3)
                int strip = rng.NextDouble() < 0.12 ? 3 : rng.Next(0, 3);
                float u0 = (strip * 64 + 3) / 256f;
                float u1 = (strip * 64 + 61) / 256f;
                float uMid = (u0 + u1) * 0.5f;

                int b = verts.Count;

                // 3-segment curved, tapering 3D grass blade ending in a sharp pointed tip (7 verts, 5 tris)
                Vector3 p0 = root;
                Vector3 p1 = root + Vector3.up * (height * 0.36f) + bendDir * (bend * 0.18f);
                Vector3 p2 = root + Vector3.up * (height * 0.72f) + bendDir * (bend * 0.56f);
                Vector3 pTip = root + Vector3.up * height + bendDir * bend;

                verts.Add(p0 - widthDir * halfW);
                verts.Add(p0 + widthDir * halfW);
                verts.Add(p1 - widthDir * (halfW * 0.80f));
                verts.Add(p1 + widthDir * (halfW * 0.80f));
                verts.Add(p2 - widthDir * (halfW * 0.46f));
                verts.Add(p2 + widthDir * (halfW * 0.46f));
                verts.Add(pTip);

                uvs.Add(new Vector2(u0, 0.0f)); uvs.Add(new Vector2(u1, 0.0f));
                uvs.Add(new Vector2(u0, 0.36f)); uvs.Add(new Vector2(u1, 0.36f));
                uvs.Add(new Vector2(u0, 0.72f)); uvs.Add(new Vector2(u1, 0.72f));
                uvs.Add(new Vector2(uMid, 1.0f));

                // Upward-biased hemisphere normals: crisp 3D blade shading without pitch-black backfaces
                Vector3 nBase = Vector3.Slerp(bendDir, Vector3.up, 0.78f).normalized;
                Vector3 nLeft = Vector3.Slerp((bendDir - widthDir * 0.35f).normalized, Vector3.up, 0.74f).normalized;
                Vector3 nRight = Vector3.Slerp((bendDir + widthDir * 0.35f).normalized, Vector3.up, 0.74f).normalized;

                normals.Add(nLeft); normals.Add(nRight);
                normals.Add(nLeft); normals.Add(nRight);
                normals.Add(nLeft); normals.Add(nRight);
                normals.Add(nBase);

                tris.Add(b + 0); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
                tris.Add(b + 2); tris.Add(b + 4); tris.Add(b + 3);
                tris.Add(b + 3); tris.Add(b + 4); tris.Add(b + 5);
                tris.Add(b + 4); tris.Add(b + 6); tris.Add(b + 5);
            }

            Mesh mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            string meshPath = $"{OutputRoot}/Meshes/{name}.asset";
            SaveMeshAsset(mesh, meshPath);

            GameObject go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;

            string prefabPath = $"{OutputRoot}/Prefabs/{name}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return saved;
        }

        private static int PlaceNaturalRocks(TerrainData terrainData, List<RoadSample> roadSamples)
        {
            // Use ONLY CobbleRock_A..F (natural low boulders/cobbles), NOT Rock_A/B (giant vertical cliff monoliths)
            string[] rockPaths =
            {
                "Assets/Flooded_Grounds/Prefabs/Nature/Rocks/CobbleRock_A.prefab",
                "Assets/Flooded_Grounds/Prefabs/Nature/Rocks/CobbleRock_B.prefab",
                "Assets/Flooded_Grounds/Prefabs/Nature/Rocks/CobbleRock_C.prefab",
                "Assets/Flooded_Grounds/Prefabs/Nature/Rocks/CobbleRock_D.prefab",
                "Assets/Flooded_Grounds/Prefabs/Nature/Rocks/CobbleRock_E.prefab",
                "Assets/Flooded_Grounds/Prefabs/Nature/Rocks/CobbleRock_F.prefab"
            };

            List<GameObject> rockPrefabs = new List<GameObject>();
            foreach (string p in rockPaths)
            {
                GameObject go = Phase1AssetConverter.GetUrpPrefab(p, Phase1AssetConverter.Kind.Rock);
                if (go != null) rockPrefabs.Add(go);
            }
            if (rockPrefabs.Count == 0) return 0;

            Transform rocksParent = new GameObject("Rocks").transform;
            System.Random rng = new System.Random(55123);
            int placed = 0;

            // Scatter natural low boulders along the rough forest road edges and clearing perimeter
            for (int i = 0; i < 75; i++)
            {
                Vector2 pos;
                if (i < 50)
                {
                    RoadSample s = roadSamples[rng.Next(Mathf.RoundToInt(roadSamples.Count * 0.30f), roadSamples.Count)];
                    Vector2 perp = new Vector2(-s.Tangent.y, s.Tangent.x);
                    float side = rng.NextDouble() > 0.5 ? 1f : -1f;
                    float offset = s.Width * 0.5f + 1.5f + (float)rng.NextDouble() * 7.0f;
                    pos = s.Position + perp * (side * offset);
                }
                else
                {
                    float angle = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    float rad = ClearingFlatRadius + 2f + (float)rng.NextDouble() * 16f;
                    pos = ClearingCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * rad;
                }

                float y = terrainData.GetInterpolatedHeight(pos.x / WorldSize, pos.y / WorldSize);
                GameObject prefab = rockPrefabs[rng.Next(rockPrefabs.Count)];
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.transform.SetParent(rocksParent, false);
                inst.transform.position = new Vector3(pos.x, y - 0.08f, pos.y);
                inst.transform.rotation = Quaternion.Euler(
                    (float)(rng.NextDouble() * 14.0 - 7.0),
                    (float)(rng.NextDouble() * 360.0),
                    (float)(rng.NextDouble() * 14.0 - 7.0));
                float sc = Mathf.Lerp(0.65f, 1.45f, (float)rng.NextDouble());
                inst.transform.localScale = new Vector3(sc, sc * Mathf.Lerp(0.75f, 1.05f, (float)rng.NextDouble()), sc);
                placed++;
            }

            return placed;
        }

        #endregion

        #region Lighting & Atmosphere

        private static void SetupAtmosphere()
        {
            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.86f, 0.88f, 0.94f);
            dirLight.intensity = 1.25f;
            dirLight.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(30f, -45f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.40f, 0.45f, 0.52f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.31f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.18f, 0.15f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.46f, 0.50f, 0.54f);
            RenderSettings.fogDensity = 0.0032f;

            string profilePath = $"{OutputRoot}/Lighting/World_VolumeProfile.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.22f);

            if (!profile.TryGet(out Vignette vignette)) vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.20f);
            vignette.smoothness.Override(0.45f);

            if (!profile.TryGet(out ColorAdjustments colorAdj)) colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.saturation.Override(-10f);
            colorAdj.contrast.Override(8f);

            EditorUtility.SetDirty(profile);

            GameObject volGo = new GameObject("Global Volume");
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        private static void CreatePreviewCamera()
        {
            GameObject camGo = new GameObject("Preview Camera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 1400f;
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.tag = "MainCamera";

            // Positioned along the highway looking north-west toward the forest turnoff and tree-covered hill
            camGo.transform.position = new Vector3(HighwayX + 5f, BaseGroundHeight + 11f, 235f);
            camGo.transform.LookAt(new Vector3(540f, BaseGroundHeight + 28f, 460f));
        }

        #endregion

        #region Math Helpers

        private static float SmoothStep(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float SmoothFalloff(float dist01)
        {
            float t = Mathf.Clamp01(1f - dist01);
            return t * t * (3f - 2f * t);
        }

        private static float EllipticalDistance(Vector2 p, Vector2 center, float rx, float rz, float angleRad)
        {
            Vector2 d = p - center;
            float cos = Mathf.Cos(angleRad);
            float sin = Mathf.Sin(angleRad);
            float lx = d.x * cos - d.y * sin;
            float lz = d.x * sin + d.y * cos;
            return Mathf.Sqrt((lx / rx) * (lx / rx) + (lz / rz) * (lz / rz));
        }

        #endregion
    }
}
