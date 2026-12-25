using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TheBungalow.Editor
{
    /// <summary>
    /// Integrates the full Phase 1 outdoor world (including Highway_Traffic cars, overcast cloudy sky, and moody fog),
    /// fits Bungalow_Interior_Root cleanly inside Bungalow_Exterior at (245, 24.5, 732), plants dense forest on the
    /// EAST side of Main_Highway, places a hidden rocky cave opening in that East forest, and runs a deep subterranean
    /// tunnel (Y = 8.0m — over 12m below Main_Highway!) straight from below the bungalow's backdoor under the highway
    /// into the hidden East forest cave!
    ///
    /// Leaves World_Main.unity and BungalowWorld_TerrainData.asset 100% untouched.
    /// </summary>
    public static class Phase3InteriorDressingAndWorldLink
    {
        private const string WorldScenePath    = "Assets/Scenes/World_Main.unity";
        private const string InteriorScenePath = "Assets/Scenes/Bungalow_Interior.unity";
        private const string SkyMatPath        = "Assets/World/Materials/Mat_OvercastCloudySky.mat";
        private const string ConvertedMatDir   = "Assets/World/Materials/Converted";

        // Isolated playable interior space far from the outdoor world (100% unscaled 1:1, teleported to/from Bungalow_Exterior!)
        private static readonly Vector3 IsolatedInteriorPos = new Vector3(-260f, 0f, 500f);
        private const float DeepBasementLocalY = 0.0f;
        private const float GroundFloorLocalY  = 4.2f;
        private const float BasementH          = 4.0f;
        private const float RealTunnelDeepY    = 8.0f; // 12.4m BELOW Main_Highway (Y=20.4m) so road builders never found it!

        // Hidden rocky cave opening deep inside the NEW East-side landmass forest (X = 1000..1450, 320m East of Main_Highway!)
        private const float EastLandWidth = 450f;
        private const float EastCaveX     = 1140f;
        private const float EastCaveZ     = 758f;
        private const string EastTerrainDataPath = "Assets/World/Terrain/EastForestExpansion_TerrainData.asset";

        [MenuItem("TheBungalow/Phase 3/Link Phase 1 World + Fit Interior + Deep Highway Tunnel")]
        public static void ApplyMenu()
        {
            ApplyAll();
        }

        public static void ApplyBatch()
        {
            ApplyAll();
            RenderCaveVerificationShots();
        }

        public static void ApplyAll()
        {
            EnsureFolder(ConvertedMatDir);
            if (!File.Exists(WorldScenePath) || !File.Exists(InteriorScenePath))
            {
                Debug.LogError("[Phase3InteriorDressing] World_Main.unity or Bungalow_Interior.unity missing.");
                return;
            }

            // 1. Open Bungalow_Interior.unity and copy the FULL Phase 1 outdoor world + Highway_Traffic + Global Volume
            Scene interiorScene = EditorSceneManager.OpenScene(InteriorScenePath, OpenSceneMode.Single);
            Scene worldScene    = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Additive);

            DestroyRootIfExists(interiorScene, "Bungalow_Exterior");
            DestroyRootIfExists(interiorScene, "Estate_Ground");
            DestroyRootIfExists(interiorScene, "Phase1_Outdoor_World");
            DestroyRootIfExists(interiorScene, "Global Volume");
            DestroyRootIfExists(interiorScene, "Highway_Traffic");
            DestroyRootIfExists(interiorScene, "Deep_Backdoor_To_EastCave_Tunnel");

            GameObject phase1Group = new GameObject("Phase1_Outdoor_World");
            SceneManager.MoveGameObjectToScene(phase1Group, interiorScene);

            // Copy all Phase 1 world objects INCLUDING Highway_Traffic (passing cars!) and Global Volume!
            string[] copyNames = { "World_Terrain", "Roads", "Rocks", "Bungalow_Exterior", "Highway_Traffic", "Global Volume" };
            int copiedRoots = 0;
            foreach (string rootName in copyNames)
            {
                GameObject src = FindRootByName(worldScene, rootName);
                if (src == null) continue;
                GameObject clone = UnityEngine.Object.Instantiate(src);
                clone.name = rootName;
                SceneManager.MoveGameObjectToScene(clone, interiorScene);
                if (rootName != "Global Volume" && rootName != "Highway_Traffic")
                {
                    clone.transform.SetParent(phase1Group.transform, true);
                }
                copiedRoots++;
            }

            EditorSceneManager.CloseScene(worldScene, true);
            SceneManager.SetActiveScene(interiorScene);

            // 2. Restore Phase 1's Overcast Cloudy Sky (no sun), Moody Fog, and Diffused Overcast Lighting!
            RestorePhase1Atmosphere(interiorScene);

            // 3. Keep Floor_Plans_SideBySide cleanly off to the South (zero overlap)
            GameObject floorPlans = FindRootByName(interiorScene, "Floor_Plans_SideBySide");
            if (floorPlans != null)
            {
                floorPlans.transform.position = new Vector3(220f, 25f, -180f);
            }

            // 4. Add NEW 450m x 1000m landmass (EastForestExpansion_Terrain at X=1000..1450) seamlessly stitched to
            //    World_Terrain's East edge + dense forest across BOTH X=842..998 AND the new X=1000..1440 landmass
            //    + Hidden Rocky Cave Opening deep inside the new forest at (1140, eastY, 758)!
            Terrain worldTerrain = phase1Group.GetComponentInChildren<Terrain>(true);
            Terrain eastTerrain  = CreateSeamlessEastForestTerrain(phase1Group.transform, worldTerrain, out int eastLandTrees);
            float caveGroundY    = eastTerrain != null
                ? eastTerrain.SampleHeight(new Vector3(EastCaveX, 0f, EastCaveZ)) + eastTerrain.transform.position.y
                : 26.0f;

            int roadsideEastTrees = BuildEastHighwayForestAndCave(phase1Group.transform, worldTerrain, caveGroundY);
            int eastTrees = eastLandTrees + roadsideEastTrees;

            // 5. Keep Bungalow_Exterior 100% untouched as before (Interior_LightBlockers ON so windows look dark from outside!)
            //    Place Bungalow_Interior_Root in its own isolated, full-scale (1:1) area at (-260, 0, 500) for seamless teleporting!
            Transform extBungalow = phase1Group.transform.Find("Bungalow_Exterior");
            if (extBungalow != null)
            {
                Transform blockers = extBungalow.Find("Interior_LightBlockers");
                if (blockers != null) blockers.gameObject.SetActive(true);
            }

            GameObject interiorRoot = FindRootByName(interiorScene, "Bungalow_Interior_Root");
            if (interiorRoot == null)
            {
                Debug.LogError("[Phase3InteriorDressing] Bungalow_Interior_Root not found. Run 'Build Real Modular Architecture' first.");
                return;
            }

            interiorRoot.transform.position   = IsolatedInteriorPos;
            interiorRoot.transform.rotation   = Quaternion.identity;
            interiorRoot.transform.localScale = Vector3.one;

            SetChildLocalY(interiorRoot.transform, "01_Basement_Architecture",    DeepBasementLocalY);
            SetChildLocalY(interiorRoot.transform, "02_GroundFloor_Architecture", GroundFloorLocalY);

            Transform furn = interiorRoot.transform.Find("03_Interior_Furniture");
            if (furn != null)
            {
                SetChildLocalY(furn, "Basement_Furniture",    DeepBasementLocalY);
                SetChildLocalY(furn, "GroundFloor_Furniture", GroundFloorLocalY);
            }

            // Build a short dark tunnel entry stub right behind the Basement Back Door (teleport trigger point into the real tunnel!)
            Transform baseArch = interiorRoot.transform.Find("01_Basement_Architecture");
            if (baseArch != null)
            {
                Transform oldTun = baseArch.Find("Concealed_Underground_CaveExit_Tunnel");
                if (oldTun != null) UnityEngine.Object.DestroyImmediate(oldTun.gameObject);

                GameObject stub = new GameObject("Concealed_Underground_CaveExit_Tunnel");
                stub.transform.SetParent(baseArch, false);
                GameObject stoneWall = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Flooded_Grounds/Prefabs/Buildings/Villa2/Villa2_Base_Mid_B.prefab");
                GameObject floorTile = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Flooded_Grounds/Prefabs/Buildings/Villa2/Villa2_Floor_Mid_A.prefab");
                if (stoneWall != null && floorTile != null)
                {
                    Place(floorTile, stub.transform, "TeleportStub_Flr",  new Vector3(-8f, 0f, 46f), Quaternion.identity, new Vector3(1f, 1f, 3f));
                    Place(floorTile, stub.transform, "TeleportStub_Ceil", new Vector3(-8f, BasementH + 0.15f, 46f), Quaternion.identity, new Vector3(1f, 1f, 3f));
                    Place(stoneWall, stub.transform, "TeleportStub_W",    new Vector3(-8f, 0f, 34f), Quaternion.Euler(0f, -90f, 0f), new Vector3(3f, 1f, 1f));
                    Place(stoneWall, stub.transform, "TeleportStub_E",    new Vector3(-4f, 0f, 34f), Quaternion.Euler(0f, -90f, 0f), new Vector3(3f, 1f, 1f));
                    Place(stoneWall, stub.transform, "TeleportStub_End",  new Vector3(-8f, 0f, 46f), Quaternion.identity, new Vector3(1f, 1f, 1f));
                }
            }

            // 6. Dress Basement & Ground Floor with strictly scale-normalized, upright URP props from the 6 new packs
            Dictionary<string, Material> matCache = new Dictionary<string, Material>();
            int dressedProps = DressRoomsWithNewAssets(interiorRoot.transform, matCache);

            // 7. Build the REAL DEEP UNDER-HIGHWAY CAVE TUNNEL (World Y = 8.0m — 12.4m BELOW Main_Highway!)
            //    Player teleports from the Basement Back Door stub straight into the start of this tunnel (X=760, Y=8.0, Z=758),
            //    walks deep underneath Main_Highway (X=820, Y=20.4m), and emerges out of Highway_East_Forest_Cave at (1140, caveY, 758)!
            int tunnelPieces = BuildDeepUnderHighwayTunnel(interiorScene, caveGroundY);

            // Frame Preview Camera overlooking Main_Highway + fog + East Forest (so you can press Play and watch cars in the fog!)
            GameObject camGo = FindRootByName(interiorScene, "Preview Camera");
            if (camGo != null)
            {
                Camera cam = camGo.GetComponent<Camera>();
                if (cam != null)
                {
                    cam.clearFlags = CameraClearFlags.Skybox;
                    cam.farClipPlane = 1400f;
                }
                camGo.transform.position = new Vector3(826f, 34f, 650f);
                camGo.transform.LookAt(new Vector3(820f, 22f, 800f));
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(interiorScene);
            EditorSceneManager.SaveScene(interiorScene);

            Debug.Log($"[Phase3InteriorDressing] Restored Phase 1 world + Highway_Traffic + fog + cloudy sky, fitted interior inside Bungalow_Exterior, planted {eastTrees} East-side forest trees + hidden cave at ({EastCaveX}, {caveGroundY:F1}, {EastCaveZ}), built {tunnelPieces}-piece deep under-highway tunnel (Y=8.0m), and placed {dressedProps} normalized URP props.");
        }

        #region Phase 1 Atmosphere (Cloudy Sky + Moody Fog)

        private static void RestorePhase1Atmosphere(Scene scene)
        {
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            if (skyMat != null) RenderSettings.skybox = skyMat;
            RenderSettings.sun = null;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor     = new Color(0.36f, 0.40f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.27f, 0.30f, 0.32f);
            RenderSettings.ambientGroundColor  = new Color(0.14f, 0.16f, 0.14f);

            RenderSettings.fog        = true;
            RenderSettings.fogMode    = FogMode.ExponentialSquared;
            RenderSettings.fogColor   = new Color(0.46f, 0.50f, 0.53f, 1f);
            RenderSettings.fogDensity = 0.0085f;

            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (Light l in lights)
            {
                if (l.type == LightType.Directional)
                {
                    l.color          = new Color(0.75f, 0.80f, 0.86f);
                    l.intensity      = 0.88f;
                    l.shadows        = LightShadows.Soft;
                    l.shadowStrength = 0.48f;
                    l.transform.rotation = Quaternion.Euler(38f, -40f, 0f);
                }
            }
            DynamicGI.UpdateEnvironment();
        }

        #endregion

        #region Seamless New East Landmass (450m x 1000m Terrain at X=1000..1450) + Dense Forest

        private static Terrain CreateSeamlessEastForestTerrain(Transform phase1Parent, Terrain worldTerrain, out int treesPlaced)
        {
            treesPlaced = 0;
            Transform oldLand = phase1Parent.Find("East_Forest_Expansion_Terrain");
            if (oldLand != null) UnityEngine.Object.DestroyImmediate(oldLand.gameObject);

            EnsureFolder("Assets/World/Terrain");
            TerrainData td = AssetDatabase.LoadAssetAtPath<TerrainData>(EastTerrainDataPath);
            if (td == null)
            {
                td = new TerrainData();
                AssetDatabase.CreateAsset(td, EastTerrainDataPath);
            }

            // Match World_Terrain's exact 513 heightmapResolution along Z so X=1000 stitches 1:1 with ZERO LOD cracks!
            const int hRes = 513;
            const int aRes = 256;
            const float worldLenZ = 1000f;
            const float maxH = 140f;

            td.heightmapResolution = hRes;
            td.size = new Vector3(EastLandWidth, maxH, worldLenZ);
            td.alphamapResolution = aRes;

            // Use Phase 1's EXACT rich green grass & forest moss layers so the biome continues 100% seamlessly
            // across X=1000 with ZERO color seam, keeping Cliff_Mossy_E & Pebbles_B strictly localized to the cave face!
            TerrainLayer phase1Grass = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/World/Terrain/Layer_Grass.terrainlayer");
            TerrainLayer phase1Moss  = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/World/Terrain/Layer_Moss.terrainlayer");
            TerrainLayer cliffMossy  = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainDemoScene_URP/Terrain/Layers/Cliff_Mossy_E.terrainlayer");
            TerrainLayer pebbles     = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainDemoScene_URP/Terrain/Layers/Pebbles_B.terrainlayer");
            if (phase1Grass != null && phase1Moss != null && cliffMossy != null && pebbles != null)
            {
                td.terrainLayers = new[] { phase1Grass, phase1Moss, cliffMossy, pebbles };
            }
            else if (phase1Grass != null && phase1Moss != null)
            {
                td.terrainLayers = new[] { phase1Grass, phase1Moss };
            }

            // Sample real 2K Gaia StampIT geological heightmap ("Highlands 01.exr") for authentic rocky ridges & gullies!
            Texture2D stampSrc = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Gaia User Data/Stamps/2K Highlands/Highlands 01.exr");
            Texture2D stampReadable = CreateReadableSample(stampSrc, 256, 256);

            // Build heightmap seamlessly stitched to World_Terrain's East edge (X=1000) with real Gaia geological relief!
            float[,] heights = new float[hRes, hRes];
            for (int iz = 0; iz < hRes; iz++)
            {
                float nz = iz / (float)(hRes - 1);
                float wz = nz * worldLenZ;
                float edgeH = (worldTerrain != null && worldTerrain.terrainData != null)
                    ? worldTerrain.terrainData.GetInterpolatedHeight(1.0f, nz)
                    : 24f;

                for (int ix = 0; ix < hRes; ix++)
                {
                    float nx = ix / (float)(hRes - 1);
                    float localX = nx * EastLandWidth; // 0..450
                    float wx = 1000f + localX;

                    float stampH = stampReadable != null ? stampReadable.GetPixelBilinear(nx, nz).r : Mathf.PerlinNoise(wx * 0.0045f + 13.7f, wz * 0.0045f + 29.1f);
                    float detail = Mathf.PerlinNoise(wx * 0.014f + 71.3f, wz * 0.014f + 41.9f);
                    float farRidge = Mathf.Pow(Mathf.InverseLerp(280f, 445f, localX), 1.4f) * 26f;
                    // Gentle, natural forest elevation (~22..35m, matching World_Terrain — zero giant sinkholes!)
                    float targetH = 21f + stampH * 12f + detail * 3.5f + farRidge;

                    // Keep the ground right in front of the cave mouth (X >= EastCaveX) 100% natural & walkable at ground level,
                    // and raise ONLY a smooth natural hillside bank BEHIND the cave (X < EastCaveX) so the cave opens straight onto the forest floor!
                    float dxBack = (EastCaveX - 10f) - wx;
                    float dzBack = EastCaveZ - wz;
                    float dHill = Mathf.Sqrt((dxBack * dxBack) / (26f * 26f) + (dzBack * dzBack) / (24f * 24f));
                    if (dHill < 1f && wx < EastCaveX + 2f)
                    {
                        float mound = Mathf.SmoothStep(1f, 0f, dHill);
                        float frontFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((EastCaveX + 1f - wx) / 10f));
                        targetH += mound * frontFade * 8.5f;
                    }

                    // Smoothly stitch X=0..65m to exact World_Terrain East edge height (ZERO seam!)
                    float stitch = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localX / 65f));
                    float finalH = Mathf.Lerp(edgeH, targetH, stitch);
                    heights[iz, ix] = Mathf.Clamp01(finalH / maxH);
                }
            }
            if (stampReadable != null) UnityEngine.Object.DestroyImmediate(stampReadable);
            td.SetHeights(0, 0, heights);

            // Tight terrain hole ONLY inside the deep rock cave throat (X=1136..1140.5, Z=756.3..759.7) so zero gap ever shows outside!
            int holeW = td.holesResolution;
            bool[,] holes = new bool[holeW, holeW];
            for (int hz = 0; hz < holeW; hz++)
            {
                float wz = (hz / (float)holeW) * worldLenZ;
                for (int hx = 0; hx < holeW; hx++)
                {
                    float wx = 1000f + (hx / (float)holeW) * EastLandWidth;
                    bool isCaveOpening = wx >= (EastCaveX - 4.0f) && wx <= (EastCaveX + 0.4f) &&
                                         wz >= (EastCaveZ - 1.7f) && wz <= (EastCaveZ + 1.7f);
                    holes[hz, hx] = !isCaveOpening;
                }
            }
            td.SetHoles(0, 0, holes);

            // Paint exact Phase 1 green meadow + forest moss biome seamlessly across the entire East landmass,
            // keeping mossy cliff rock & pebbles strictly localized around the hidden cave mouth!
            int layerCount = td.terrainLayers != null ? td.terrainLayers.Length : 0;
            if (layerCount >= 4)
            {
                float[,,] splat = new float[aRes, aRes, 4];
                for (int iz = 0; iz < aRes; iz++)
                {
                    float nz = iz / (float)(aRes - 1);
                    float wz = nz * worldLenZ;
                    for (int ix = 0; ix < aRes; ix++)
                    {
                        float nx = ix / (float)(aRes - 1);
                        float wx = 1000f + nx * EastLandWidth;

                        float macro = Mathf.PerlinNoise(wx * 0.014f + 5.2f, wz * 0.014f + 9.8f);
                        // Keep rocky cliff & pebbles strictly near the hidden cave mouth (zero biome seam at X=1000!)
                        float dCaveMouth = Vector2.Distance(new Vector2(wx, wz), new Vector2(EastCaveX + 3f, EastCaveZ));
                        float dCaveBank  = Vector2.Distance(new Vector2(wx, wz), new Vector2(EastCaveX - 4f, EastCaveZ));
                        float wPebble = dCaveMouth < 11f ? Mathf.SmoothStep(0.85f, 0f, dCaveMouth / 11f) : 0f;
                        float wCliff  = dCaveBank  < 14f ? Mathf.SmoothStep(0.75f, 0f, dCaveBank  / 14f) : 0f;

                        // Match Phase 1's exact rich green grass/moss blend on the rest of the East landmass!
                        float rem = Mathf.Max(0.01f, 1f - Mathf.Clamp01(wCliff + wPebble));
                        float wMoss  = rem * Mathf.Clamp01(0.28f * (0.60f + 0.75f * macro));
                        float wGrass = rem - wMoss;

                        float sum = wGrass + wMoss + wCliff + wPebble;
                        splat[iz, ix, 0] = wGrass / sum;
                        splat[iz, ix, 1] = wMoss / sum;
                        splat[iz, ix, 2] = wCliff / sum;
                        splat[iz, ix, 3] = wPebble / sum;
                    }
                }
                td.SetAlphamaps(0, 0, splat);
            }

            // Populate dense URP forest directly on the new 450m x 1000m East landmass via Terrain TreeInstances (fast & clean!)
            string[] treePaths =
            {
                "Assets/World/Prefabs/Tree_TreeCreator_Tall_A.prefab",
                "Assets/World/Prefabs/Tree_TreeCreator_Tall_B.prefab",
                "Assets/World/Prefabs/Tree_TreeCreator_Tall_C.prefab",
                "Assets/World/Prefabs/Tree_TreeCreator_Small_A.prefab",
                "Assets/World/Prefabs/Tree_TreeCreator_Small_B.prefab",
                "Assets/World/Prefabs/Tree_TreeCreator_Crinkly_A.prefab",
                "Assets/World/Prefabs/Tree_TreeCreator_Bush_A.prefab"
            };
            List<TreePrototype> protos = new List<TreePrototype>();
            foreach (string tp in treePaths)
            {
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(tp);
                if (pf != null) protos.Add(new TreePrototype { prefab = pf });
            }
            td.treePrototypes = protos.ToArray();

            if (protos.Count > 0)
            {
                List<TreeInstance> instances = new List<TreeInstance>(2200);
                System.Random rng = new System.Random(66201);
                const float step = 12.0f;
                for (float lx = 10f; lx <= EastLandWidth - 12f; lx += step)
                {
                    for (float lz = 20f; lz <= worldLenZ - 20f; lz += step)
                    {
                        float x = lx + (float)(rng.NextDouble() - 0.5) * step * 0.85f;
                        float z = lz + (float)(rng.NextDouble() - 0.5) * step * 0.85f;
                        float wx = 1000f + x;

                        // Leave a tiny natural clearing right in front of the hidden cave opening
                        if (Vector2.Distance(new Vector2(wx, z), new Vector2(EastCaveX + 4f, EastCaveZ)) < 7.5f) continue;
                        if (rng.NextDouble() > 0.78) continue;

                        float nx = Mathf.Clamp01(x / EastLandWidth);
                        float nz = Mathf.Clamp01(z / worldLenZ);
                        float ny = td.GetInterpolatedHeight(nx, nz) / maxH;
                        int pIdx = rng.Next(protos.Count);
                        float sc = Mathf.Lerp(0.85f, 1.40f, (float)rng.NextDouble());

                        instances.Add(new TreeInstance
                        {
                            prototypeIndex = pIdx,
                            position = new Vector3(nx, ny, nz),
                            widthScale = sc,
                            heightScale = sc * Mathf.Lerp(0.92f, 1.12f, (float)rng.NextDouble()),
                            rotation = (float)(rng.NextDouble() * Mathf.PI * 2.0),
                            color = Color.white,
                            lightmapColor = Color.white
                        });
                    }
                }
                td.SetTreeInstances(instances.ToArray(), false);
                treesPlaced = instances.Count;
            }

            EditorUtility.SetDirty(td);

            GameObject go = Terrain.CreateTerrainGameObject(td);
            go.name = "East_Forest_Expansion_Terrain";
            go.transform.SetParent(phase1Parent, false);
            go.transform.position = new Vector3(1000f, 0f, 0f);

            Terrain eastT = go.GetComponent<Terrain>();
            eastT.treeDistance = 650f;
            eastT.treeBillboardDistance = 140f;
            eastT.treeCrossFadeLength = 25f;
            eastT.heightmapPixelError = 5f;
            // Stitch LOD neighbors between World_Terrain (left) and East_Forest_Expansion_Terrain (right) for zero seam cracks!
            if (worldTerrain != null)
            {
                worldTerrain.SetNeighbors(null, null, eastT, null);
                eastT.SetNeighbors(worldTerrain, null, null, null);
            }
            return eastT;
        }

        #endregion

        #region East Highway Forest + Hidden Cave Opening

        private static int BuildEastHighwayForestAndCave(Transform phase1Parent, Terrain terrain, float caveGroundY)
        {
            Transform oldEast = phase1Parent.Find("East_Highway_Forest_And_Cave");
            if (oldEast != null) UnityEngine.Object.DestroyImmediate(oldEast.gameObject);

            GameObject eastRoot = new GameObject("East_Highway_Forest_And_Cave");
            eastRoot.transform.SetParent(phase1Parent, false);

            // 1. Plant dense woodland across the EAST side of Main_Highway (X = 842..992, Z = 420..970)
            //    Uses URP Tree_TreeCreator prefabs as scene objects so World_Terrain's shared TerrainData is NEVER modified!
            string[] treePaths =
            {
                "Assets/World/Prefabs/Tree_TreeCreator_Tall_A.prefab",
                "Assets/World/Prefabs/Tree_TreeCreator_Tall_B.prefab",
                "Assets/World/Prefabs/Tree_TreeCreator_Tall_C.prefab",
                "Assets/World/Prefabs/Tree_TreeCreator_Small_A.prefab",
                "Assets/World/Prefabs/Tree_TreeCreator_Small_B.prefab",
                "Assets/World/Prefabs/Tree_TreeCreator_Crinkly_A.prefab",
                "Assets/World/Prefabs/Tree_TreeCreator_Bush_A.prefab"
            };
            List<GameObject> treePrefabs = new List<GameObject>();
            foreach (string p in treePaths)
            {
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (pf != null) treePrefabs.Add(pf);
            }

            Transform forestGrp = new GameObject("East_Forest_Trees").transform;
            forestGrp.SetParent(eastRoot.transform, false);

            int treesPlaced = 0;
            if (treePrefabs.Count > 0 && terrain != null)
            {
                System.Random rng = new System.Random(88421);
                const float step = 12.5f;
                for (float gx = 842f; gx <= 992f; gx += step)
                {
                    for (float gz = 440f; gz <= 965f; gz += step)
                    {
                        float x = gx + (float)(rng.NextDouble() - 0.5) * step * 0.85f;
                        float z = gz + (float)(rng.NextDouble() - 0.5) * step * 0.85f;

                        // Keep a tiny natural clearing right in front of the hidden cave opening (948, 758)
                        float distCave = Vector2.Distance(new Vector2(x, z), new Vector2(EastCaveX + 4f, EastCaveZ));
                        if (distCave < 7.5f) continue;

                        // Extra dense forest concealing the cave from Main_Highway (X=820)
                        float density = distCave < 45f ? 0.92f : 0.70f;
                        if (rng.NextDouble() > density) continue;

                        float y = terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
                        GameObject pf = treePrefabs[rng.Next(treePrefabs.Count)];
                        float sc = Mathf.Lerp(0.85f, 1.35f, (float)rng.NextDouble());
                        Place(pf, forestGrp, $"EastTree_{treesPlaced++}",
                            new Vector3(x, y - 0.15f, z),
                            Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f),
                            Vector3.one * sc);
                    }
                }
            }

            // 2. Photorealistic Hidden Forest Cliff Cave Mouth at (EastCaveX=1140, caveGroundY, EastCaveZ=758)
            //    Built with Unity URP Terrain Sample Project's AAA Rock_Overgrown_A..D & Rock_A..D cliff formations,
            //    dense forest ferns (Fern_A/B/C), woodland bushes (Bush_A/B, Shrub), and hanging ivy!
            GameObject cave = new GameObject("Highway_East_Forest_Cave");
            cave.transform.SetParent(eastRoot.transform, false);
            cave.transform.position = new Vector3(EastCaveX, caveGroundY - 0.15f, EastCaveZ);
            cave.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // Local +Z faces East (+X)

            string[] cliffPaths =
            {
                "Assets/TerrainDemoScene_URP/Prefabs/Rocks/Rock_Overgrown_A.prefab",
                "Assets/TerrainDemoScene_URP/Prefabs/Rocks/Rock_Overgrown_B.prefab",
                "Assets/TerrainDemoScene_URP/Prefabs/Rocks/Rock_Overgrown_C.prefab",
                "Assets/TerrainDemoScene_URP/Prefabs/Rocks/Rock_Overgrown_D.prefab",
                "Assets/TerrainDemoScene_URP/Prefabs/Rocks/Rock_A_01.prefab",
                "Assets/TerrainDemoScene_URP/Prefabs/Rocks/Rock_B_01.prefab",
                "Assets/TerrainDemoScene_URP/Prefabs/Rocks/Rock_C_01.prefab",
                "Assets/TerrainDemoScene_URP/Prefabs/Rocks/Rock_D.prefab"
            };
            List<GameObject> cliffs = new List<GameObject>();
            foreach (string rp in cliffPaths)
            {
                GameObject r = AssetDatabase.LoadAssetAtPath<GameObject>(rp);
                if (r != null) cliffs.Add(r);
            }

            if (cliffs.Count > 0)
            {
                System.Random rng = new System.Random(5519);
                // Dense, multi-layered jagged cliff walls & overhanging rock lips completely hiding the tunnel tube rim!
                // Outer broad cliff buttresses
                PlaceAutoSizedRock(cliffs[0], cave.transform, "CliffFace_LeftMain",    new Vector3(-3.3f, -0.3f,  0.4f), new Vector3(0f,  20f, 0f), 5.8f);
                PlaceAutoSizedRock(cliffs[1], cave.transform, "CliffFace_RightMain",   new Vector3( 3.3f, -0.3f,  0.4f), new Vector3(0f, -35f, 0f), 5.8f);
                PlaceAutoSizedRock(cliffs[2], cave.transform, "CliffFace_LeftOuter",   new Vector3(-5.8f, -0.5f,  1.8f), new Vector3(0f,  65f, 0f), 5.4f);
                PlaceAutoSizedRock(cliffs[3], cave.transform, "CliffFace_RightOuter",  new Vector3( 5.8f, -0.5f,  1.6f), new Vector3(0f, -80f, 0f), 5.4f);

                // Inner jagged rock jambs & lip boulders breaking up the round/pipe opening into an asymmetric natural cavern!
                PlaceAutoSizedRock(cliffs[4 % cliffs.Count], cave.transform, "CaveLip_LeftLow",   new Vector3(-2.3f,  0.4f,  1.2f), new Vector3(8f,  45f, -10f), 3.4f);
                PlaceAutoSizedRock(cliffs[5 % cliffs.Count], cave.transform, "CaveLip_RightLow",  new Vector3( 2.3f,  0.4f,  1.4f), new Vector3(-6f,-55f,  12f), 3.4f);
                PlaceAutoSizedRock(cliffs[6 % cliffs.Count], cave.transform, "CaveLip_LeftMid",   new Vector3(-2.1f,  1.9f,  0.9f), new Vector3(12f, 95f,  -8f), 3.5f);
                PlaceAutoSizedRock(cliffs[7 % cliffs.Count], cave.transform, "CaveLip_RightMid",  new Vector3( 2.1f,  1.8f,  1.0f), new Vector3(-9f,-110f, 10f), 3.5f);
                PlaceAutoSizedRock(cliffs[0], cave.transform, "CaveThroat_LeftIn",    new Vector3(-2.2f,  1.1f, -1.6f), new Vector3(0f,  15f,  6f), 3.8f);
                PlaceAutoSizedRock(cliffs[1], cave.transform, "CaveThroat_RightIn",   new Vector3( 2.2f,  1.1f, -1.6f), new Vector3(0f, -25f, -6f), 3.8f);

                // Heavy layered overhanging brow & crown rocks completely concealing the top of the tunnel!
                PlaceAutoSizedRock(cliffs[4 % cliffs.Count], cave.transform, "CliffBrow_Center",  new Vector3( 0.0f,  2.9f,  0.4f), new Vector3(8f,   15f, -5f), 5.8f);
                PlaceAutoSizedRock(cliffs[5 % cliffs.Count], cave.transform, "CliffBrow_Left",    new Vector3(-2.4f,  2.7f,  0.6f), new Vector3(-4f, 110f,  8f), 4.8f);
                PlaceAutoSizedRock(cliffs[6 % cliffs.Count], cave.transform, "CliffBrow_Right",   new Vector3( 2.4f,  2.7f,  0.6f), new Vector3(5f, -105f, -6f), 4.8f);
                PlaceAutoSizedRock(cliffs[2], cave.transform, "CliffBrow_FrontLip",   new Vector3( 0.4f,  3.1f,  1.5f), new Vector3(14f, 160f,  4f), 4.6f);
                PlaceAutoSizedRock(cliffs[3], cave.transform, "CliffBrow_SideLeft",   new Vector3(-3.8f,  2.6f, -1.2f), new Vector3(-6f,  40f, 10f), 5.2f);
                PlaceAutoSizedRock(cliffs[0], cave.transform, "CliffBrow_SideRight",  new Vector3( 3.8f,  2.6f, -1.2f), new Vector3(6f,  -45f,-10f), 5.2f);
                PlaceAutoSizedRock(cliffs[7 % cliffs.Count], cave.transform, "CliffCrown_Back",   new Vector3( 0.0f,  3.7f, -2.8f), new Vector3(0f,   40f,  0f), 7.2f);
                PlaceAutoSizedRock(cliffs[1], cave.transform, "CliffCrown_TopMid",    new Vector3(-0.8f,  4.2f, -0.8f), new Vector3(4f,  -70f,  5f), 5.6f);

                // Scattered natural trail stones & boulders flanking the earthen exit path
                for (int i = 0; i < 14; i++)
                {
                    float sx = (i % 2 == 0 ? -1f : 1f) * (2.0f + (float)rng.NextDouble() * 4.5f);
                    float sz = 1.8f + (float)rng.NextDouble() * 8.5f;
                    PlaceAutoSizedRock(cliffs[rng.Next(cliffs.Count)], cave.transform, $"TrailCliffStone_{i}",
                        new Vector3(sx, -0.25f, sz), new Vector3(rng.Next(-15, 15), rng.Next(0, 360), rng.Next(-15, 15)),
                        Mathf.Lerp(0.85f, 2.2f, (float)rng.NextDouble()));
                }
            }

            // Lush URP forest ferns, woodland bushes, and hanging ivy draping the rocky cliff cave mouth!
            string[] fernPaths =
            {
                "Assets/TerrainDemoScene_URP/Prefabs/Details/Fern_A.prefab",
                "Assets/TerrainDemoScene_URP/Prefabs/Details/Fern_B.prefab",
                "Assets/TerrainDemoScene_URP/Prefabs/Details/Fern_C.prefab",
                "Assets/TerrainDemoScene_URP/Prefabs/Details/Bush_A.prefab",
                "Assets/TerrainDemoScene_URP/Prefabs/Details/Bush_B.prefab",
                "Assets/TerrainDemoScene_URP/Prefabs/Details/Shrub.prefab"
            };
            List<GameObject> foliage = new List<GameObject>();
            foreach (string fp in fernPaths)
            {
                GameObject f = AssetDatabase.LoadAssetAtPath<GameObject>(fp);
                if (f != null) foliage.Add(f);
            }
            if (foliage.Count > 0)
            {
                System.Random fRng = new System.Random(4402);
                for (int i = 0; i < 24; i++)
                {
                    float side = (i % 2 == 0) ? -1f : 1f;
                    float fx = side * (2.1f + (float)fRng.NextDouble() * 4.5f);
                    float fz = 0.5f + (float)fRng.NextDouble() * 8.5f;
                    float fy = i < 6 ? 3.5f : 0.0f; // 6 ferns/bushes growing right atop the mossy cliff brow!
                    if (i < 6) fx = (float)(fRng.NextDouble() - 0.5) * 5.0f;
                    Place(foliage[fRng.Next(foliage.Count)], cave.transform, $"CaveFoliage_{i}",
                        new Vector3(fx, fy, fz), Quaternion.Euler(0f, (float)(fRng.NextDouble() * 360.0), 0f),
                        Vector3.one * Mathf.Lerp(0.9f, 1.6f, (float)fRng.NextDouble()));
                }
            }

            // Solid muddy earthen threshold apron overlapping the ENTIRE Terrain Hole on all 4 sides so ZERO void sliver can ever show!
            Material dirtFloorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/World/Materials/Mat_AncientCaveDirtFloor.mat");
            GameObject apron = GameObject.CreatePrimitive(PrimitiveType.Cube);
            apron.name = "Cave_Threshold_SealApron";
            apron.transform.SetParent(cave.transform, false);
            apron.transform.localPosition = new Vector3(0f, -0.14f, -0.4f);
            apron.transform.localScale = new Vector3(7.4f, 0.36f, 8.2f);
            if (dirtFloorMat != null) apron.GetComponent<MeshRenderer>().sharedMaterial = dirtFloorMat;

            Dictionary<string, Material> ivyCache = new Dictionary<string, Material>();
            PlaceNormalizedUrpProp("Assets/OlegWER/RustyCarsFree/Prefabs/SM_ivy_02.prefab", cave.transform, "CaveIvy_L",   new Vector3(-2.1f, 1.8f, 1.4f), 10f,  2.6f, ivyCache);
            PlaceNormalizedUrpProp("Assets/OlegWER/RustyCarsFree/Prefabs/SM_ivy_04.prefab", cave.transform, "CaveIvy_R",   new Vector3( 2.1f, 1.8f, 1.4f), -15f, 2.6f, ivyCache);
            PlaceNormalizedUrpProp("Assets/OlegWER/RustyCarsFree/Prefabs/SM_ivy_05.prefab", cave.transform, "CaveIvy_Top", new Vector3( 0.0f, 2.8f, 1.1f), 0f,   2.8f, ivyCache);

            return treesPlaced;
        }

        #endregion

        #region Ancient Hand-Dug Rock & Earth Tunnel (Organic Cave Mesh + Natural Earthen Ramp, NO Modern Stairs!)

        private static int BuildDeepUnderHighwayTunnel(Scene scene, float caveGroundY)
        {
            GameObject tunRoot = new GameObject("Deep_Backdoor_To_EastCave_Tunnel");
            SceneManager.MoveGameObjectToScene(tunRoot, scene);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            // Pull photorealistic Cliff_Mossy_E & Black_Sand_Rocks_B PBR textures directly from TerrainDemoScene_URP!
            TerrainLayer cliffLyr  = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainDemoScene_URP/Terrain/Layers/Cliff_Mossy_E.terrainlayer");
            TerrainLayer pebbleLyr = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainDemoScene_URP/Terrain/Layers/Black_Sand_Rocks_B.terrainlayer");
            Material matCaveRock  = CreateCaveMaterialFromLayer("Assets/World/Materials/Mat_AncientCaveRock.mat", urpLit, cliffLyr,
                "Assets/Flooded_Grounds/Content/Textures/GR_Dirt1_AS.tif", "Assets/Flooded_Grounds/Content/Textures/GR_Dirt1_N.tif",
                new Color(0.55f, 0.55f, 0.52f, 1f), 0.14f);
            Material matCaveFloor = CreateCaveMaterialFromLayer("Assets/World/Materials/Mat_AncientCaveDirtFloor.mat", urpLit, pebbleLyr,
                "Assets/Flooded_Grounds/Content/Textures/GR_Dirt1_AS.tif", "Assets/Flooded_Grounds/Content/Textures/GR_Dirt1_N.tif",
                new Color(0.58f, 0.54f, 0.50f, 1f), 0.18f);

            float deepY      = RealTunnelDeepY; // World Y = 8.0m (12.4m BELOW Main_Highway!)
            float startX     = 760f;            // Teleport arrival point underground before passing under Main_Highway (X=820)!
            float riseStartX = EastCaveX - 74f; // X = 1066 -> gentle 74m natural earthen cave slope (~14 deg, NO modern stairs!)
            float endX       = EastCaveX + 0.6f;// Stops cleanly INSIDE the dense rocky cliff arch so zero pipe rim pokes out!

            // Build organic arched rock cave walls/ceiling (submesh 0) + rough muddy earthen floor/ramp (submesh 1)
            const int slices = 220;
            const int ringVerts = 12; // 0 & 11 = floor edges, 1..10 = uneven jagged arched rock wall/ceiling!
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs   = new List<Vector2>();
            List<int> rockTris  = new List<int>();
            List<int> floorTris = new List<int>();

            float[] ringAngles = { 0f, 0.16f, 0.34f, 0.56f, 0.82f, 1.15f, 1.57f, 1.99f, 2.32f, 2.58f, 2.80f, Mathf.PI };

            for (int i = 0; i <= slices; i++)
            {
                float t = i / (float)slices;
                float x = Mathf.Lerp(startX, endX, t);

                // Flat deep underground beneath forest & Main_Highway, then smooth natural earthen cave slope up to forest cave mouth!
                float slopeT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((x - riseStartX) / (endX - riseStartX)));
                float baseY = Mathf.Lerp(deepY, caveGroundY - 0.15f, slopeT);

                // Subtle organic meander along Z so it feels hand-dug centuries ago rather than laser-straight concrete
                float swayZ = Mathf.Sin(x * 0.022f) * 1.15f * Mathf.Sin(t * Mathf.PI);
                float centerZ = EastCaveZ + swayZ;

                for (int r = 0; r < ringVerts; r++)
                {
                    float ang = ringAngles[r];
                    // Arched cave cross-section: ~3.7m wide at floor, ~3.4m tall organic vault
                    float rx = Mathf.Cos(ang) * 1.95f; // local Z offset across tunnel width
                    float ry = Mathf.Sin(ang) * 3.35f; // height above floor

                    // Organic 3D Perlin rock roughness on walls & ceiling (keep floor gently walkable!)
                    float nRock = Mathf.PerlinNoise(x * 0.16f + r * 1.7f, r * 0.65f + 11.3f) - 0.5f;
                    if (r == 0 || r == ringVerts - 1)
                    {
                        ry = nRock * 0.06f; // subtle muddy unevenness on walkable floor edges
                    }
                    else
                    {
                        rx += Mathf.Cos(ang) * nRock * 0.55f;
                        ry += Mathf.Sin(ang) * nRock * 0.48f;
                    }

                    verts.Add(new Vector3(x, baseY + ry, centerZ + rx));
                    uvs.Add(new Vector2(r / (float)(ringVerts - 1) * 2.5f, (x - startX) * 0.18f));
                }

                // Floor strip vertices (separate clean UVs for muddy dirt floor)
                int baseRingIdx = i * ringVerts;
                if (i < slices)
                {
                    int nextRingIdx = (i + 1) * ringVerts;
                    // Inward-facing arched rock walls & ceiling (proper clockwise inward winding!)
                    for (int r = 0; r < ringVerts - 1; r++)
                    {
                        int a = baseRingIdx + r;
                        int b = baseRingIdx + r + 1;
                        int c = nextRingIdx + r;
                        int d = nextRingIdx + r + 1;
                        rockTris.Add(a); rockTris.Add(b); rockTris.Add(c);
                        rockTris.Add(b); rockTris.Add(d); rockTris.Add(c);
                    }

                    // Walkable upward-facing earthen dirt floor connecting r=0 (+Z) and r=last (-Z)
                    int fl0 = baseRingIdx;
                    int fr0 = baseRingIdx + (ringVerts - 1);
                    int fl1 = nextRingIdx;
                    int fr1 = nextRingIdx + (ringVerts - 1);
                    floorTris.Add(fl0); floorTris.Add(fl1); floorTris.Add(fr0);
                    floorTris.Add(fr0); floorTris.Add(fl1); floorTris.Add(fr1);
                }
            }

            Mesh mesh = new Mesh
            {
                name = "Ancient_Cave_Tunnel",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            mesh.subMeshCount = 2;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(rockTris, 0);
            mesh.SetTriangles(floorTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            EnsureFolder("Assets/World/Meshes");
            string meshPath = "Assets/World/Meshes/Ancient_Cave_Tunnel.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null)
            {
                existing.Clear();
                existing.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                existing.subMeshCount = 2;
                existing.SetVertices(verts);
                existing.SetUVs(0, uvs);
                existing.SetTriangles(rockTris, 0);
                existing.SetTriangles(floorTris, 1);
                existing.RecalculateNormals();
                existing.RecalculateBounds();
                EditorUtility.SetDirty(existing);
                mesh = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, meshPath);
            }

            GameObject tubeGo = new GameObject("Ancient_HandDug_Cave_Tube");
            tubeGo.transform.SetParent(tunRoot.transform, false);
            tubeGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = tubeGo.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { matCaveRock, matCaveFloor };
            tubeGo.AddComponent<MeshCollider>().sharedMesh = mesh;

            // Add crooked, decaying old colonial timber mine-shoring posts & crossbeams every ~24m inside the cave tunnel!
            // Uses Villa2_Deco_Beam_A (clean single timber beam) for both overhead crossbeam and left/right vertical posts!
            int props = 1;
            GameObject beamPf  = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Flooded_Grounds/Prefabs/Buildings/Villa2/Villa2_Deco_Beam_A.prefab");
            System.Random rng = new System.Random(31415);

            for (float x = startX + 18f; x < endX - 10f; x += 24f)
            {
                float t = (x - startX) / (endX - startX);
                float slopeT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((x - riseStartX) / (endX - riseStartX)));
                float y = Mathf.Lerp(deepY, caveGroundY - 0.15f, slopeT);
                float cz = EastCaveZ + Mathf.Sin(x * 0.022f) * 1.15f * Mathf.Sin(t * Mathf.PI);

                if (beamPf != null)
                {
                    // Crooked overhead timber shoring crossbeam wedged into the cave rock vault
                    Place(beamPf, tunRoot.transform, $"OldShoring_Top_{x:F0}",
                        new Vector3(x, y + 2.80f, cz + 1.85f),
                        Quaternion.Euler(rng.Next(-3, 3), rng.Next(-5, 5), rng.Next(-3, 3)),
                        new Vector3(0.75f, 1.3f, 0.92f));
                    // Left & Right vertical timber side posts tucked cleanly against the rock walls (center 100% open!)
                    Place(beamPf, tunRoot.transform, $"OldShoring_L_{x:F0}",
                        new Vector3(x, y - 0.1f, cz - 1.75f),
                        Quaternion.Euler(90f + rng.Next(-3, 3), 0f, rng.Next(-3, 3)),
                        new Vector3(0.65f, 1.2f, 0.74f));
                    Place(beamPf, tunRoot.transform, $"OldShoring_R_{x:F0}",
                        new Vector3(x, y - 0.1f, cz + 1.75f),
                        Quaternion.Euler(90f + rng.Next(-3, 3), 0f, rng.Next(-3, 3)),
                        new Vector3(0.65f, 1.2f, 0.74f));
                    props += 3;
                }
            }

            return props;
        }

        private static Material CreateCaveMaterialFromLayer(string path, Shader shader, TerrainLayer layer, string fallbackAlb, string fallbackNrm, Color tint, float smoothness)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = shader;
            }
            Texture2D alb = (layer != null && layer.diffuseTexture != null) ? layer.diffuseTexture : AssetDatabase.LoadAssetAtPath<Texture2D>(fallbackAlb);
            Texture2D nrm = (layer != null && layer.normalMapTexture != null) ? layer.normalMapTexture : AssetDatabase.LoadAssetAtPath<Texture2D>(fallbackNrm);
            if (alb != null) m.SetTexture("_BaseMap", alb);
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void PlaceAutoSizedRock(GameObject prefab, Transform parent, string name, Vector3 localPos, Vector3 euler, float targetMaxDim)
        {
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) inst = UnityEngine.Object.Instantiate(prefab, parent);
            inst.name = name;
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(euler) * prefab.transform.localRotation;
            inst.transform.localScale = prefab.transform.localScale;
            if (TryGetBounds(inst, out Bounds b))
            {
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maxDim > 0.01f) inst.transform.localScale *= (targetMaxDim / maxDim);
            }
        }

        private static Texture2D CreateReadableSample(Texture2D src, int w, int h)
        {
            if (src == null) return null;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat);
            Graphics.Blit(src, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D copy = new Texture2D(w, h, TextureFormat.RGBAFloat, false);
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            copy.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return copy;
        }

        private static void RenderCaveVerificationShots()
        {
            const string outDir = @"C:\Users\kamat\.gemini\antigravity\brain\47e34be4-f4c8-4c1d-b708-28a972a0fc2f\scratch";
            Directory.CreateDirectory(outDir);
            ShaderUtil.allowAsyncCompilation = false;

            GameObject cave = GameObject.Find("Highway_East_Forest_Cave");
            Vector3 cp = cave != null ? cave.transform.position : new Vector3(EastCaveX, 26.5f, EastCaveZ);

            // 1. Exterior shot looking directly into the rocky forest cave mouth (from 11m East looking West)
            RenderQuickShot(Path.Combine(outDir, "verify_cave_mouth_outside.png"), cp + new Vector3(12f, 2.2f, 2.0f), cp + new Vector3(-2f, 1.6f, 0f));
            // 2. Interior shot inside the ancient hand-dug rock & dirt tunnel looking along the rising earthen ramp
            RenderQuickShot(Path.Combine(outDir, "verify_cave_tunnel_inside.png"), new Vector3(EastCaveX - 45f, 16.5f, EastCaveZ), new Vector3(EastCaveX - 10f, 24.0f, EastCaveZ));
        }

        private static void RenderQuickShot(string fullPath, Vector3 pos, Vector3 target)
        {
            GameObject camGo = new GameObject("TempCaveVerifyCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 800f;
            cam.fieldOfView = 58f;
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camGo.transform.position = pos;
            camGo.transform.LookAt(target);

            // Add a small headlamp light on the camera for the underground interior shot so rock textures are visible
            Light lamp = camGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 35f;
            lamp.intensity = 14f;
            lamp.color = new Color(1.0f, 0.88f, 0.72f);

            RenderTexture rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(camGo);
        }

        #endregion

        #region Strictly Scale-Normalized, Upright URP Props

        private static int DressRoomsWithNewAssets(Transform interiorRoot, Dictionary<string, Material> matCache)
        {
            Transform oldDress = interiorRoot.Find("04_Detailed_Asset_Dressing");
            if (oldDress != null) UnityEngine.Object.DestroyImmediate(oldDress.gameObject);

            GameObject dressRoot = new GameObject("04_Detailed_Asset_Dressing");
            dressRoot.transform.SetParent(interiorRoot, false);

            Transform gf = new GameObject("GroundFloor_DetailedProps").transform;
            gf.SetParent(dressRoot.transform, false);
            gf.localPosition = new Vector3(0f, GroundFloorLocalY, 0f);

            Transform bs = new GameObject("Basement_DetailedProps").transform;
            bs.SetParent(dressRoot.transform, false);
            bs.localPosition = new Vector3(0f, DeepBasementLocalY, 0f);

            int c = 0;

            // 1. GROUND FLOOR WASHROOM
            c += PlaceNormalizedUrpProp("Assets/BathroomPack/Prefabs/Bathtub.prefab",          gf, "Wash_Bathtub",    new Vector3(-24.0f, 0f, 18.2f), 90f,  1.80f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BathroomPack/Prefabs/Toilet.prefab",           gf, "Wash_Toilet",     new Vector3(-16.5f, 0f, 18.6f), 180f, 0.85f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BathroomPack/Prefabs/ToiletRollHolder.prefab", gf, "Wash_RollHolder", new Vector3(-15.5f, 0.9f,18.4f),-90f, 0.22f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BathroomPack/Prefabs/ToiletBrush.prefab",      gf, "Wash_Brush",      new Vector3(-17.3f, 0f, 18.8f), 0f,   0.42f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BathroomPack/Prefabs/Sink.prefab",             gf, "Wash_Sink",       new Vector3(-20.5f, 0f, 19.0f), 180f, 0.92f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BathroomPack/Prefabs/Shelf.prefab",            gf, "Wash_Shelf",      new Vector3(-20.5f, 1.45f,19.3f),180f,0.75f, matCache);

            // 2. GROUND FLOOR OLD KITCHEN & PANTRY
            c += PlaceNormalizedUrpProp("Assets/BK_AlchemistHouse/Prefabs/Furniture/Stove.prefab",          gf, "Kit_OldStove",     new Vector3(15.2f, 0f, 18.0f), 180f, 3.60f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BK_AlchemistHouse/Prefabs/Furniture/TableSink.prefab",      gf, "Kit_TableSink",    new Vector3(20.5f, 0f, 18.0f), 180f, 1.65f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BK_AlchemistHouse/Prefabs/Furniture/WoodCupboard01.prefab", gf, "Kit_Cupboard1",    new Vector3(14.2f, 0f, 10.2f), 90f,  2.15f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BK_AlchemistHouse/Prefabs/Furniture/WoodCupboard02.prefab", gf, "Pantry_Cupboard",  new Vector3(22.5f, 0f,  1.2f), 0f,   2.15f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BK_AlchemistHouse/Prefabs/Furniture/WoodShelf01.prefab",    gf, "Pantry_Shelf1",    new Vector3(18.0f, 0f,  0.9f), 0f,   1.85f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BK_AlchemistHouse/Prefabs/Furniture/WoodStool.prefab",      gf, "Kit_Stool",        new Vector3(18.0f, 0f, 15.2f), 30f,  0.58f, matCache);

            // 3. GROUND FLOOR STUDY, BEDROOM, LIVING ROOM & DEBRIS
            c += PlaceNormalizedUrpProp("Assets/BK_AlchemistHouse/Prefabs/Furniture/WoodCupboard03.prefab", gf, "Study_BookShelf",  new Vector3(-18.0f, 0f, -13.0f), 0f,   2.20f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BK_AlchemistHouse/Prefabs/Items/Books/Books1.prefab",       gf, "Study_Books1",     new Vector3(-18.0f, 0.85f,-11.5f),15f,  0.42f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BK_AlchemistHouse/Prefabs/Items/Books/Books3.prefab",       gf, "Living_Books",     new Vector3(-1.5f,  0.65f,  0.8f), -20f, 0.42f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BK_AlchemistHouse/Prefabs/Furniture/Drawer01.prefab",       gf, "Bedroom_Drawer",   new Vector3(-30.8f, 0f,  4.8f),  90f,  1.25f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BK_AlchemistHouse/Prefabs/Furniture/Carpet02.prefab",       gf, "Living_ExtraRug",  new Vector3(-1.5f, 0.02f, -4.2f), 0f,  2.60f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/Debris01_1.prefab",          gf, "GF_Debris_CorA",   new Vector3(-14.2f, 0f,  19.0f), 40f,  1.20f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/Debris01_3.prefab",          gf, "GF_Debris_Store",  new Vector3( -9.5f, 0f,  11.5f), 110f, 1.35f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/Debris01_4.prefab",          gf, "GF_Debris_RearGal",new Vector3( -3.0f, 0f,  32.5f), 15f,  1.35f, matCache);

            // 4. BASEMENT BOILER & GENERATOR ROOMS
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/FanBig01Motor01.prefab",     bs, "Boiler_MainUnit",  new Vector3(-5.5f, 0f, 16.5f), 0f,   2.20f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/GasBallone01_2.prefab",      bs, "Boiler_GasTank1",  new Vector3(-9.5f, 0f, 21.0f), 20f,  1.45f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/GasBallone01_2.prefab",      bs, "Boiler_GasTank2",  new Vector3(-8.4f, 0f, 21.2f), -15f, 1.45f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/Barrel01a.prefab",           bs, "Boiler_Barrel1",   new Vector3(-2.0f, 0f, 21.2f), 0f,   0.95f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/Barrel01b.prefab",           bs, "Boiler_Barrel2",   new Vector3(-1.2f, 0f, 20.1f), 45f,  0.95f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/FireExtinguisher01_1.prefab",bs, "Boiler_Exting",    new Vector3(-10.2f,0f,  9.2f), 90f,  0.72f, matCache);

            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/Crane01_Motor.prefab",       bs, "Gen_MainGenerator",new Vector3( 4.5f, 0f, 15.5f), 90f,  2.10f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/PowerBox01_1.prefab",        bs, "Gen_BreakerBox1",  new Vector3( 8.4f, 1.4f,11.5f),-90f, 0.85f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/PowerBox02_1.prefab",        bs, "Gen_BreakerBox2",  new Vector3( 8.4f, 1.4f,14.5f),-90f, 0.85f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/PowerBox03.prefab",          bs, "Gen_BreakerBox3",  new Vector3( 4.5f, 1.4f,22.4f),180f, 0.90f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/MetalCabinet01_1.prefab",    bs, "Gen_MetalCab",     new Vector3( 1.2f, 0f, 21.8f), 180f, 1.95f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/LampCeiling01.prefab",       bs, "Gen_CeilingLamp",  new Vector3( 4.5f, 3.3f,15.5f), 0f,  0.65f, matCache);

            // 5. BASEMENT WORKSHOP, COLD STORAGE, ANCIENT SHRINE & IVY
            c += PlaceNormalizedUrpProp("Assets/BK_AlchemistHouse/Prefabs/Furniture/Workbench.prefab",      bs, "Work_BenchReal",   new Vector3(-25.2f, 0f, -2.5f), 0f,  2.10f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/MetalCabinet01_2.prefab",    bs, "Work_MetalCab",    new Vector3(-15.5f, 0f, -2.6f), 0f,  1.95f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/Barrel01c.prefab",           bs, "Cold_Barrel1",     new Vector3( 14.5f, 0f, -2.4f), 0f,  0.95f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/Barrel01d.prefab",           bs, "Cold_Barrel2",     new Vector3( 15.8f, 0f, -2.1f), 30f, 0.95f, matCache);
            c += PlaceNormalizedUrpProp("Assets/BK_AlchemistHouse/Prefabs/Furniture/Alembic02.prefab",      bs, "Shrine_Relic",     new Vector3( 21.0f, 1.05f,-18.5f),0f, 0.70f, matCache);
            c += PlaceNormalizedUrpProp("Assets/OlegWER/RustyCarsFree/Prefabs/SM_ivy_01.prefab",            bs, "Shrine_Ivy1",      new Vector3( 14.5f, 0.6f,-16.0f),90f, 2.20f, matCache);
            c += PlaceNormalizedUrpProp("Assets/OlegWER/RustyCarsFree/Prefabs/SM_ivy_03.prefab",            bs, "Shrine_Ivy2",      new Vector3( 27.5f, 0.6f,-16.0f),-90f,2.20f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/Debris01_2.prefab",          bs, "Base_Debris1",     new Vector3(-12.5f, 0f,  14.0f),25f,  1.25f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/Debris01_5.prefab",          bs, "Base_Debris2",     new Vector3( 10.5f, 0f,   2.0f),140f, 1.25f, matCache);
            c += PlaceNormalizedUrpProp("Assets/TirgamesAssets/Factory/Prefabs/Debris01_6.prefab",          bs, "Base_Debris3",     new Vector3( -6.0f, 0f,  30.0f),60f,  1.25f, matCache);

            return c;
        }

        private static int PlaceNormalizedUrpProp(string assetPath, Transform parent, string name, Vector3 targetLocalPos, float yaw, float targetMaxDimMeters, Dictionary<string, Material> matCache)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return 0;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) inst = UnityEngine.Object.Instantiate(prefab, parent);
            inst.name = name;
            inst.transform.localPosition = targetLocalPos;
            inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
            inst.transform.localScale = prefab.transform.localScale;

            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                Material[] srcMats = r.sharedMaterials;
                bool changed = false;
                Material[] dstMats = new Material[srcMats.Length];
                for (int i = 0; i < srcMats.Length; i++)
                {
                    Material m = srcMats[i];
                    if (m != null && m.shader != null &&
                        (m.shader.name.StartsWith("Universal Render Pipeline/", StringComparison.OrdinalIgnoreCase) ||
                         m.shader.name.StartsWith("Shader Graphs/", StringComparison.OrdinalIgnoreCase)))
                    {
                        dstMats[i] = m;
                    }
                    else
                    {
                        dstMats[i] = ConvertToUrpCopy(m, matCache);
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = dstMats;
            }

            if (TryGetBounds(inst, out Bounds b))
            {
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maxDim > 0.001f)
                {
                    inst.transform.localScale *= (targetMaxDimMeters / maxDim);
                }

                if (TryGetBounds(inst, out Bounds scaledB))
                {
                    float desiredWorldMinY = parent.TransformPoint(targetLocalPos).y;
                    inst.transform.position += new Vector3(0f, desiredWorldMinY - scaledB.min.y, 0f);
                }
            }
            return 1;
        }

        private static bool TryGetBounds(GameObject go, out Bounds bounds)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            bool ok = false;
            bounds = new Bounds(go.transform.position, Vector3.zero);
            foreach (Renderer r in rs)
            {
                if (!ok) { bounds = r.bounds; ok = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return ok;
        }

        private static Material ConvertToUrpCopy(Material src, Dictionary<string, Material> cache)
        {
            if (src == null) return null;
            string srcPath = AssetDatabase.GetAssetPath(src);
            string key = string.IsNullOrEmpty(srcPath) ? src.name : $"{srcPath}|{src.name}";
            if (cache.TryGetValue(key, out Material cached) && cached != null) return cached;

            string safe = Sanitize($"PropURP_{src.name}_{Math.Abs(key.GetHashCode()) % 10000}");
            string outPath = $"{ConvertedMatDir}/{safe}.mat";

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(outPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, outPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            if (src.HasProperty("_MainTex") && src.GetTexture("_MainTex") != null) mat.SetTexture("_BaseMap", src.GetTexture("_MainTex"));
            else if (src.HasProperty("_BaseMap") && src.GetTexture("_BaseMap") != null) mat.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));

            if (src.HasProperty("_Color")) mat.SetColor("_BaseColor", src.GetColor("_Color"));
            else if (src.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", src.GetColor("_BaseColor"));

            if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap") != null)
            {
                mat.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                mat.EnableKeyword("_NORMALMAP");
            }
            if (src.HasProperty("_Metallic")) mat.SetFloat("_Metallic", src.GetFloat("_Metallic"));
            if (src.HasProperty("_Glossiness")) mat.SetFloat("_Smoothness", src.GetFloat("_Glossiness"));

            EditorUtility.SetDirty(mat);
            cache[key] = mat;
            return mat;
        }

        #endregion

        #region Helpers

        private static void SetChildLocalY(Transform parent, string childName, float localY)
        {
            Transform t = parent.Find(childName);
            if (t == null) return;
            Vector3 p = t.localPosition;
            p.y = localY;
            t.localPosition = p;
        }

        private static void Place(GameObject prefab, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) inst = UnityEngine.Object.Instantiate(prefab, parent);
            inst.name = name;
            inst.transform.localPosition = pos;
            inst.transform.localRotation = rot;
            inst.transform.localScale = scale;
        }

        private static GameObject FindRootByName(Scene scene, string name)
        {
            foreach (GameObject r in scene.GetRootGameObjects())
                if (r.name == name) return r;
            return null;
        }

        private static void DestroyRootIfExists(Scene scene, string name)
        {
            GameObject go = FindRootByName(scene, name);
            if (go != null) UnityEngine.Object.DestroyImmediate(go);
        }

        private static string Sanitize(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace(' ', '_');
        }

        private static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        #endregion
    }
}
