using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheBungalow.Editor
{
    /// <summary>
    /// Phase 2 (Complete Structural Scan Fixes + Abnormal Gothic Horror Mansion & Walled Estate):
    /// - 100% connected balconies on an exact 4m modular grid (every balcony flush with house walls, supported below,
    ///   and paired with closed wooden doors opening directly onto it).
    /// - 100% sealed lower foundations, staircase cheek-walls/under-fills, conservatory stone plinth, and gatehouse steps
    ///   (zero hollow gaps or open undersides anywhere below the house).
    /// - Upright 4-sided stone-and-wrought-iron perimeter wall (pure Y-axis Yaw rotation fixing the North back fence)
    ///   with ajar front wrought-iron gates and closed rear iron service gates.
    /// - Abnormal, unsettling multi-tower horror architecture:
    ///     * 4-level Front-Left Gothic Watchtower (43.5m) with cantilevered 3rd-floor overhanging Oriel room,
    ///       4th-floor wraparound lookout gallery + belfry doors, and curved slate witch-hat spire + iron cross.
    ///     * Recessed 3-floor Central Main Hall (36m wide) with steep mansard roof, Gothic gables, iron cresting,
    ///       crooked brick chimneys, 1-story portico, sealed grand central staircase + urn pedestals, and 2nd-floor balcony.
    ///     * West Colonnade Ground Veranda & 2nd-Floor Walkout Terrace flush along the entire 16m West wall with 4 doorways.
    ///     * Front-Right 3-level Mansard Turret with 2-story projecting front bay + 3rd-floor dormer balcony & doors,
    ///       plus East 2nd-floor conservatory-overlook balcony & doors.
    ///     * Skinny 4-level Rear-East Needle-Spire Attic Tower (36.5m) rising asymmetrically behind the main roof.
    ///     * 16m x 16m Rear Mansard Wing with covered back porch, 2nd-floor widow's balcony, and sealed rear stone stairs.
    ///     * Attached wrought-iron Conservatory on a solid stone plinth with matched double iron doors on both ends.
    ///     * Boarded-up horror windows, crooked courtyard lantern poles, rusted abandoned vintage car, sealed gatehouse,
    ///       weathered rear woodshed, and overgrown family graveyard with twisted dead trees inside the estate walls.
    /// </summary>
    public static class Phase2BungalowBuilder
    {
        private const string WorldScenePath = "Assets/Scenes/World_Main.unity";
        private const string BungalowRootName = "Bungalow_Exterior";
        private const string PrefabOutputPath = "Assets/World/Prefabs/Bungalow_Exterior.prefab";

        private const string BlockerMatPath = "Assets/World/Materials/Mat_InteriorLightBlocker.mat";
        private const string BlockerMeshPath = "Assets/World/Meshes/Bungalow_InteriorLightBlocker.asset";
        private const string SpireMatPath = "Assets/World/Materials/Mat_GothicSlateSpire.mat";
        private const string SpireMeshPath = "Assets/World/Meshes/Bungalow_GothicSpire.asset";
        private const string SmallSpireMeshPath = "Assets/World/Meshes/Bungalow_TurretFinial.asset";
        private const string RearNeedleSpireMeshPath = "Assets/World/Meshes/Bungalow_RearNeedleSpire.asset";
        private const string StoneSealMatPath = "Assets/World/Materials/Mat_WeatheredStoneSeal.mat";
        private const string StoneSealMeshPath = "Assets/World/Meshes/Bungalow_StoneUnderSeals.asset";
        private const string WellStoneMatPath = "Assets/World/Materials/Mat_WellCobbleStone.mat";
        private const string WellWoodMatPath = "Assets/World/Materials/Mat_WellWeatheredWood.mat";
        private const string WellWaterMatPath = "Assets/World/Materials/Mat_WellDarkWater.mat";
        private const string WellStoneMeshPath = "Assets/World/Meshes/Bungalow_WellStone.asset";
        private const string WellTimberMeshPath = "Assets/World/Meshes/Bungalow_WellTimber.asset";
        private const string WellIronMeshPath = "Assets/World/Meshes/Bungalow_WellIron.asset";
        private const string WellWaterMeshPath = "Assets/World/Meshes/Bungalow_WellWater.asset";
        private const string ConvertedMatFolder = "Assets/World/Materials/Converted";

        private static readonly Dictionary<string, Material> UrpMatCache = new Dictionary<string, Material>();

        // Approved placement in World_Main clearing, facing South (-Z) toward Forest_Access_Road (245, 672)
        private static readonly Vector3 TargetWorldPosition = new Vector3(245f, 24.5f, 732f);
        private const float BaseEmbedOffset = -0.06f;

        private class KitPrefabs
        {
            // Villa2 Foundation, Stairs, Columns, Railings, Roof Trim & Chimneys
            public GameObject V2BaseMidA, V2BaseMidB, V2BaseCorA, V2BaseStairsA;
            public GameObject V2ColBaseA, V2ColMidB, V2ColTopA;
            public GameObject V2RoofGableD, V2RoofCrestA, V2RoofCrestC, V2Chimney;
            public GameObject V2FloorMidA, V2MatSourcePrefab;

            // Villa1 Dark Victorian Walls, Steep 9m Mansard Roofs, Floors, Columns, Beams, Railings, Doors & Glass
            public GameObject V1WallMidA, V1WallMidB, V1WallMidE, V1WallCorA;
            public GameObject V1TopMidA, V1TopCorA;
            public GameObject V1RoofMidA, V1FloorMidA, V1FloorMidA4x;
            public GameObject V1ColMidA, V1ColTopA, V1BeamA;
            public GameObject V1RailMid, V1RailMidDM, V1RailCor, V1RailCap;
            public GameObject V1DoorA, V1DoorB, V1GlassA;

            // Structures1 Estate Perimeter Wall, Wrought-Iron Gates, Planks, Poles & Walkway
            public GameObject FenceCol, FenceColDM, FenceMidB;
            public GameObject LowFenceMid, LowFenceMidDM;
            public GameObject GateArchA, GateDoor, GateDoorDM;
            public GameObject PavementMid, WoodPathA, WoodBoardA, PoleB;

            // Annex Buildings & Eerie Exterior Horror Props
            public GameObject GuardHouseA, OuthouseA;
            public GameObject RustyCarDM, VaseB;
            public GameObject[] Gravestones;
            public GameObject DeadTree;
            public GameObject[] CobbleRocks;
        }

        [MenuItem("TheBungalow/Phase 2/Build Bungalow Exterior")]
        public static void BuildBungalowMenu()
        {
            BuildBungalowExterior();
        }

        public static void BuildBungalowBatch()
        {
            BuildBungalowExterior();
        }

        public static void BuildBungalowExterior()
        {
            EnsureOutputFolders();
            UrpMatCache.Clear();

            Scene worldScene = SceneManager.GetActiveScene();
            if (!worldScene.IsValid() || !worldScene.path.Replace("\\", "/").EndsWith(WorldScenePath))
            {
                if (!File.Exists(WorldScenePath))
                {
                    Debug.LogError($"[Phase2BungalowBuilder] '{WorldScenePath}' not found.");
                    return;
                }
                worldScene = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Single);
            }

            RemoveExistingBungalowInstances(worldScene);

            KitPrefabs kit = LoadKitPrefabs();
            GameObject workingRoot = AssembleGothicEstate(kit, out int totalPieces, out int windowCount, out int doorCount);

            // Flush generated meshes & converted URP materials to disk BEFORE saving prefab so PrefabImporter never reloads stale assets
            AssetDatabase.SaveAssets();

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(workingRoot, PrefabOutputPath);
            UnityEngine.Object.DestroyImmediate(workingRoot);

            if (savedPrefab == null)
            {
                Debug.LogError($"[Phase2BungalowBuilder] Failed to save prefab at '{PrefabOutputPath}'.");
                return;
            }

            Terrain terrain = UnityEngine.Object.FindAnyObjectByType<Terrain>();
            float groundY = terrain != null
                ? terrain.SampleHeight(TargetWorldPosition) + terrain.transform.position.y
                : TargetWorldPosition.y;

            GameObject sceneInstance = (GameObject)PrefabUtility.InstantiatePrefab(savedPrefab, worldScene);
            sceneInstance.name = BungalowRootName;
            sceneInstance.transform.position = new Vector3(TargetWorldPosition.x, groundY, TargetWorldPosition.z);
            sceneInstance.transform.rotation = Quaternion.identity;
            sceneInstance.transform.localScale = Vector3.one;

            if (terrain != null && terrain.terrainData != null)
            {
                TrimGrassStrictlyUnderEstateFootprint(terrain.terrainData);
            }

            EditorSceneManager.MarkSceneDirty(worldScene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(worldScene);

            Bounds wb = CalculateHierarchyBounds(sceneInstance);
            Debug.Log(
                $"[Phase2BungalowBuilder] Built Scary Gothic Horror Estate '{BungalowRootName}' in '{WorldScenePath}'.\n" +
                $"  Position: {sceneInstance.transform.position} (Facing South / -Z)\n" +
                $"  Estate Envelope: {wb.size.x:F1}m wide x {wb.size.z:F1}m deep x {wb.size.y:F1}m tall\n" +
                $"  Modular Pieces: {totalPieces}, Glazed Windows: {windowCount}, Doors & Gates: {doorCount}");
        }

        private static KitPrefabs LoadKitPrefabs()
        {
            const string v1 = "Assets/Flooded_Grounds/Prefabs/Buildings/Villa1/";
            const string v2 = "Assets/Flooded_Grounds/Prefabs/Buildings/Villa2/";
            const string st = "Assets/Flooded_Grounds/Prefabs/Buildings/Structures1/";
            const string pr = "Assets/Flooded_Grounds/Prefabs/Props/";
            const string rk = "Assets/Flooded_Grounds/Prefabs/Nature/Rocks/";

            return new KitPrefabs
            {
                V2BaseMidA = Load(v2 + "Villa2_Base_Mid_A.prefab"),
                V2BaseMidB = Load(v2 + "Villa2_Base_Mid_B.prefab"),
                V2BaseCorA = Load(v2 + "Villa2_Base_Cor_A.prefab"),
                V2BaseStairsA = Load(v2 + "Villa2_Base_Stairs_A.prefab"),
                V2ColBaseA = Load(v2 + "Villa2_Deco_Column_Base_A.prefab"),
                V2ColMidB = Load(v2 + "Villa2_Deco_Column_Mid_B.prefab"),
                V2ColTopA = Load(v2 + "Villa2_Deco_Column_Top_A.prefab"),
                V2RoofGableD = Load(v2 + "Villa2_Deco_RoofPiece_D.prefab"),
                V2RoofCrestA = Load(v2 + "Villa2_Deco_RoofPiece_A.prefab"),
                V2RoofCrestC = Load(v2 + "Villa2_Deco_RoofPiece_C.prefab"),
                V2Chimney = Load(v2 + "Villa2_Deco_Chimney_A.prefab"),
                V2FloorMidA = Load(v2 + "Villa2_Floor_Mid_A.prefab"),
                V2MatSourcePrefab = Load(v2 + "Villa2_Base_Mid_B.prefab"),

                V1WallMidA = Load(v1 + "Villa1_Wall_Mid_A.prefab"),
                V1WallMidB = Load(v1 + "Villa1_Wall_Mid_B.prefab"),
                V1WallMidE = Load(v1 + "Villa1_Wall_Mid_E.prefab"),
                V1WallCorA = Load(v1 + "Villa1_Wall_Cor_A.prefab"),
                V1TopMidA = Load(v1 + "Villa1_Top_Mid_A.prefab"),
                V1TopCorA = Load(v1 + "Villa1_Top_Cor_A.prefab"),
                V1RoofMidA = Load(v1 + "Villa1_Roof_Mid_A.prefab"),
                V1FloorMidA = Load(v1 + "Villa1_Floor_Mid_A.prefab"),
                V1FloorMidA4x = Load(v1 + "Villa1_Floor_Mid_A_4x.prefab"),
                V1ColMidA = Load(v1 + "Villa1_Deco_Column_Mid_A.prefab"),
                V1ColTopA = Load(v1 + "Villa1_Deco_Column_Top_A.prefab"),
                V1BeamA = Load(v1 + "Villa1_Deco_Beam_A.prefab"),
                V1RailMid = Load(v1 + "Villa1_Deco_Handrail1_Mid_A.prefab"),
                V1RailMidDM = Load(v1 + "Villa1_Deco_Handrail1_Mid_A_DM.prefab"),
                V1RailCor = Load(v1 + "Villa1_Deco_Handrail1_Cor_A.prefab"),
                V1RailCap = Load(v1 + "Villa1_Deco_Handrail1_Cap_A.prefab"),
                V1DoorA = Load(v1 + "Villa1_Door_A.prefab"),
                V1DoorB = Load(v1 + "Villa1_Door_B.prefab"),
                V1GlassA = Load(v1 + "Villa1_Deco_WindowGlass_A.prefab"),

                FenceCol = Load(st + "Struct_Fence1_Column_A.prefab"),
                FenceColDM = Load(st + "Struct_Fence1_Column_A_DM.prefab"),
                FenceMidB = Load(st + "Struct_Fence1_Mid_B.prefab"),
                LowFenceMid = Load(st + "Struct_Fence2_Mid_A.prefab"),
                LowFenceMidDM = Load(st + "Struct_Fence2_Mid_A_DM.prefab"),
                GateArchA = Load(st + "Struct_Fence1_Gate_A.prefab"),
                GateDoor = Load(st + "Struct_Fence1_Gate_A_Door.prefab"),
                GateDoorDM = Load(st + "Struct_Fence1_Gate_A_Door_DM.prefab"),
                PavementMid = Load(st + "Pavement2_Mid_A.prefab"),
                WoodPathA = Load(st + "Struct_WoodPath_A.prefab"),
                WoodBoardA = Load(st + "Struct_WoodBoard_A.prefab"),
                PoleB = Load(st + "Struct_Pole_B.prefab"),

                GuardHouseA = Load("Assets/Flooded_Grounds/Prefabs/Buildings/GuardHouse/GuardHouse_A.prefab"),
                OuthouseA = Load("Assets/Flooded_Grounds/Prefabs/Buildings/Cabins/Outhouse_A.prefab"),

                RustyCarDM = Load(pr + "Prop_Car1_DM.prefab"),
                VaseB = Load(pr + "Prop_Vase_B.prefab"),
                Gravestones = new[]
                {
                    Load(pr + "Prop_Gravestone_A.prefab"),
                    Load(pr + "Prop_Gravestone_B.prefab"),
                    Load(pr + "Prop_Gravestone_C.prefab"),
                    Load(pr + "Prop_Gravestone_D.prefab"),
                    Load(pr + "Prop_Gravestone_E.prefab")
                },
                DeadTree = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/World/Prefabs/Tree_TreeCreator_Tall_C_Dead.prefab"),
                CobbleRocks = new[]
                {
                    Load(rk + "CobbleRock_A.prefab"),
                    Load(rk + "CobbleRock_B.prefab"),
                    Load(rk + "CobbleRock_C.prefab")
                }
            };
        }

        private static GameObject AssembleGothicEstate(KitPrefabs k, out int pieces, out int windows, out int doors)
        {
            pieces = 0;
            windows = 0;
            doors = 0;

            GameObject root = new GameObject(BungalowRootName);

            Transform grpMainHall = CreateGroup(root.transform, "01_Central_3Floor_MainHall");
            Transform grpPortico = CreateGroup(root.transform, "02_Central_Entrance_Portico_And_Stairs");
            Transform grpLeftTower = CreateGroup(root.transform, "03_Left_4Floor_Overhanging_Watchtower");
            Transform grpRightTurret = CreateGroup(root.transform, "04_Right_3Floor_Bay_Turret");
            Transform grpLeftLoggia = CreateGroup(root.transform, "05_West_Connected_Colonnade_And_Balcony");
            Transform grpRearAndTowers = CreateGroup(root.transform, "06_Rear_Mansard_Wing_NeedleTower_And_Well");
            Transform grpGlazingAndDoors = CreateGroup(root.transform, "07_Doors_Glass_And_BoardedWindows");
            Transform grpPerimeterWall = CreateGroup(root.transform, "08_Estate_Wall_Gates_Graveyard_And_Grounds");
            Transform grpUnderSeals = CreateGroup(root.transform, "09_Stone_Stair_And_Foundation_Seals");
            Transform grpBlockers = CreateGroup(root.transform, "Interior_LightBlockers");

            List<Transform> v1WindowWalls = new List<Transform>();
            List<Transform> v1DoorWalls = new List<Transform>();
            List<Vector3> darkBoxMin = new List<Vector3>();
            List<Vector3> darkBoxMax = new List<Vector3>();
            List<StairSealSpec> stairSeals = new List<StairSealSpec>();
            List<BoxSealSpec> stoneBoxSeals = new List<BoxSealSpec>();

            float y0 = BaseEmbedOffset;        // -0.06m: Stone Basement Foundation (4m tall -> Y=3.94)
            float yF1 = y0 + 4.0f;             //  3.94m: First Main Floor (7m tall -> Y=10.94)
            float yF2 = yF1 + 7.0f;            // 10.94m: Second Main Floor (7m tall -> Y=17.94)
            float yF3 = yF2 + 7.0f;            // 17.94m: Third Floor Mansard / Tower 3rd Story (9m mansard -> Y=26.94)
            float yF4 = yF3 + 7.0f;            // 24.94m: Fourth Floor Watchtower Belfry & Rear Needle-Tower Lantern

            // =========================================================================================
            // 1. CENTRAL RECESSED 3-FLOOR MAIN HALL: X=[-24 .. +12] (36m wide!), Z=[-4 .. +12] (16m deep)
            //    Extends all the way West to X=-24 so the West Colonnade & 2nd-Floor Balcony [-32..-24]
            //    connects 100% FLUSH along X=-24 with ZERO gap behind the Left Watchtower!
            // =========================================================================================
            pieces += BuildBasePerimeter(k, grpMainHall, -24f, 12f, -4f, 12f, y0);
            // West doors at Z=+2 ([0..+4]) open directly onto the West Colonnade (F1) & West 2nd-Floor Balcony (F2)!
            // South doors at X=-2 ([-4..0]) open directly onto the Front Entrance Portico (F1) & Front 2nd-Floor Balcony (F2)!
            pieces += BuildV1WallPerimeter(k, grpMainHall, -24f, 12f, -4f, 12f, yF1,
                southDoorCenter: -2f, northDoorCenter: null, eastDoorCenter: null, westDoorCenter: 2f,
                v1WindowWalls, v1DoorWalls);
            pieces += BuildV1WallPerimeter(k, grpMainHall, -24f, 12f, -4f, 12f, yF2,
                southDoorCenter: -2f, northDoorCenter: null, eastDoorCenter: null, westDoorCenter: 2f,
                v1WindowWalls, v1DoorWalls);

            pieces += BuildV1SteepMansardRoof(k, grpMainHall, -24f, 12f, -4f, 12f, yF3);

            // Grand Central Gothic Pediment Gable + Flanking Dormer Gables
            if (k.V2RoofGableD != null)
            {
                Place(k.V2RoofGableD, grpMainHall, new Vector3(-2f, yF3 + 1.55f, -0.65f), Quaternion.Euler(0f, 180f, 0f));
                pieces++;
            }
            if (k.V2RoofCrestC != null)
            {
                Place(k.V2RoofCrestC, grpMainHall, new Vector3(-10f, yF3 + 1.45f, -0.55f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.55f, 0.92f, 0.90f));
                Place(k.V2RoofCrestC, grpMainHall, new Vector3(6f, yF3 + 1.45f, -0.55f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.55f, 0.92f, 0.90f));
                pieces += 2;
            }

            // Cluster of Slightly-Crooked Tall Brick Chimneys & Wrought-Iron Widow's-Walk Roof Cresting
            if (k.V2Chimney != null)
            {
                Place(k.V2Chimney, grpMainHall, new Vector3(-9f, yF3 + 8.5f, 4f), Quaternion.Euler(1.8f, 0f, -1.5f), new Vector3(1f, 1.18f, 1f));
                Place(k.V2Chimney, grpMainHall, new Vector3(4.5f, yF3 + 8.5f, 4f), Quaternion.Euler(-1.4f, 0f, 2.0f), new Vector3(1f, 1.08f, 1f));
                pieces += 2;
            }
            if (k.V2RoofCrestA != null)
            {
                for (float rx = -16f; rx <= 4f; rx += 8f)
                {
                    Place(k.V2RoofCrestA, grpMainHall, new Vector3(rx, yF3 + 8.95f, 0.2f), Quaternion.identity);
                    Place(k.V2RoofCrestA, grpMainHall, new Vector3(rx, yF3 + 8.95f, 7.8f), Quaternion.identity);
                    pieces += 2;
                }
            }
            AddDarkBox(darkBoxMin, darkBoxMax, new Vector3(-23.3f, -0.7f, -3.3f), new Vector3(11.3f, yF3 + 0.3f, 11.3f));

            // =========================================================================================
            // 2. CENTRAL 1-STORY ENTRANCE PORTICO + SEALED GRAND CENTRAL STAIRCASE + 2ND-FLOOR BALCONY
            //    X=[-6 .. +2] (8m wide), Z=[-10 .. -4] (6m projection, overlapping Z=-4..0 cleanly)
            // =========================================================================================
            // Solid windowless front wall behind stairs + corner plinths + full dark cellar blocker so ZERO openings exist below!
            Place(k.V2BaseCorA, grpPortico, new Vector3(2f, y0, -6f), Quaternion.Euler(0f, 90f, 0f));
            Place(k.V2BaseCorA, grpPortico, new Vector3(-2f, y0, -10f), Quaternion.Euler(0f, 180f, 0f));
            Place(k.V2BaseMidA, grpPortico, new Vector3(2f, y0, -4f), Quaternion.Euler(0f, 90f, 0f));
            Place(k.V2BaseMidA, grpPortico, new Vector3(-6f, y0, -8f), Quaternion.Euler(0f, 270f, 0f));
            pieces += 4;
            AddDarkBox(darkBoxMin, darkBoxMax, new Vector3(-5.65f, -0.7f, -9.65f), new Vector3(1.65f, yF1 - 0.05f, -3.5f));

            // Grand Central Stone Staircase descending South (-Z) from Z=-10.0 to Z=-16.72 + Solid Stone Side Cheek-Walls & Under-Fill!
            if (k.V2BaseStairsA != null)
            {
                Place(k.V2BaseStairsA, grpPortico, new Vector3(-4.25f, y0, -10.02f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1f, 1f, 1.95f));
                pieces++;
                // Exact world/local envelope of scaled central stairs: X=[-4.64 .. +0.64], top Z=-10.02 (Y=yF1), bottom Z=-16.74 (Y=y0)
                stairSeals.Add(new StairSealSpec
                {
                    TopCenter = new Vector3(-2.0f, yF1, -9.95f),
                    OutDir = Vector3.back, // -Z
                    RunLength = 6.78f,
                    HalfWidth = 2.66f,
                    CheekThickness = 0.48f,
                    AddEndPedestals = true
                });

                // Twin weathered stone urns atop the grand staircase bottom pedestals (matching the reference photo!)
                if (k.VaseB != null)
                {
                    Place(k.VaseB, grpPortico, new Vector3(-4.90f, y0 + 1.52f, -16.55f), Quaternion.identity, new Vector3(1.6f, 1.6f, 1.6f));
                    Place(k.VaseB, grpPortico, new Vector3(0.90f, y0 + 1.52f, -16.55f), Quaternion.Euler(0f, 40f, 0f), new Vector3(1.6f, 1.6f, 1.6f));
                    pieces += 2;
                }
            }

            // Portico Deck (Y=4m) & 2nd-Floor Balcony Deck (Y=11m) overlapping 0.3m into Main Hall South wall (Z=-3.7) for ZERO crack!
            for (int tier = 0; tier < 2; tier++)
            {
                float deckY = tier == 0 ? yF1 : yF2;
                Place(k.V1FloorMidA, grpPortico, new Vector3(-6f, deckY, -10f), Quaternion.identity);
                Place(k.V1FloorMidA, grpPortico, new Vector3(-2f, deckY, -10f), Quaternion.identity);
                Place(k.V1FloorMidA, grpPortico, new Vector3(-6f, deckY, -7.7f), Quaternion.identity);
                Place(k.V1FloorMidA, grpPortico, new Vector3(-2f, deckY, -7.7f), Quaternion.identity);
                pieces += 4;
            }

            // 1-Story Stone Portico Columns (Y=4..11m)
            Vector3[] porticoCols =
            {
                new Vector3(-5.6f, yF1, -9.6f),
                new Vector3(1.6f, yF1, -9.6f),
                new Vector3(-5.6f, yF1, -4.4f),
                new Vector3(1.6f, yF1, -4.4f)
            };
            foreach (Vector3 cp in porticoCols)
            {
                Place(k.V1ColMidA, grpPortico, cp, Quaternion.identity);
                pieces++;
            }

            // Ground Portico Side Railings (Y=4m, leaving front stairs open) + Full 2nd-Floor Balcony Railings (Y=11m)
            Place(k.V1RailMid, grpPortico, new Vector3(-5.85f, yF1, -9.85f), Quaternion.Euler(0f, 90f, 0f));
            Place(k.V1RailMid, grpPortico, new Vector3(-5.85f, yF1, -8.05f), Quaternion.Euler(0f, 90f, 0f));
            Place(k.V1RailMid, grpPortico, new Vector3(1.85f, yF1, -5.85f), Quaternion.Euler(0f, 270f, 0f));
            Place(k.V1RailMid, grpPortico, new Vector3(1.85f, yF1, -4.05f), Quaternion.Euler(0f, 270f, 0f));

            Place(k.V1RailMid, grpPortico, new Vector3(-2f, yF2, -9.85f), Quaternion.identity);
            Place(k.V1RailMidDM, grpPortico, new Vector3(2f, yF2, -9.85f), Quaternion.identity);
            Place(k.V1RailMid, grpPortico, new Vector3(-5.85f, yF2, -9.85f), Quaternion.Euler(0f, 90f, 0f));
            Place(k.V1RailMid, grpPortico, new Vector3(-5.85f, yF2, -8.05f), Quaternion.Euler(0f, 90f, 0f));
            Place(k.V1RailMid, grpPortico, new Vector3(1.85f, yF2, -5.85f), Quaternion.Euler(0f, 270f, 0f));
            Place(k.V1RailMid, grpPortico, new Vector3(1.85f, yF2, -4.05f), Quaternion.Euler(0f, 270f, 0f));
            pieces += 10;

            // =========================================================================================
            // 3. FRONT-LEFT 4-LEVEL GOTHIC WATCHTOWER (12m x 12m on 4m grid: X=[-24 .. -12], Z=[-12 .. 0])
            //    + ABNORMAL OVERHANGING 3RD-FLOOR ORIEL ROOM (jutting out 4m in mid-air at Y=18..25m!)
            //    + 4TH-FLOOR WRAPAROUND LOOKOUT GALLERY WITH BELFRY DOUBLE DOORS + WITCH-HAT SPIRE (43.5m)
            // =========================================================================================
            const float twX0 = -24f, twX1 = -12f, twZ0 = -12f, twZ1 = 0f;
            pieces += BuildBasePerimeter(k, grpLeftTower, twX0, twX1, twZ0, twZ1, y0);
            // West doors at Z=-6 ([-8..-4]) on BOTH F1 (Y=4m) and F2 (Y=11m) open directly onto the West Colonnade & 2nd-Floor Balcony!
            pieces += BuildV1WallPerimeter(k, grpLeftTower, twX0, twX1, twZ0, twZ1, yF1,
                null, null, null, westDoorCenter: -6f, v1WindowWalls, v1DoorWalls);
            pieces += BuildV1WallPerimeter(k, grpLeftTower, twX0, twX1, twZ0, twZ1, yF2,
                null, null, null, westDoorCenter: -6f, v1WindowWalls, v1DoorWalls);
            pieces += BuildV1WallPerimeter(k, grpLeftTower, twX0, twX1, twZ0, twZ1, yF3,
                null, null, null, null, v1WindowWalls, v1DoorWalls);
            AddDarkBox(darkBoxMin, darkBoxMax, new Vector3(twX0 + 0.7f, -0.7f, twZ0 + 0.7f), new Vector3(twX1 - 0.7f, yF4 - 0.1f, twZ1 - 0.7f));

            // ABNORMAL HORROR FEATURE: Overhanging 3rd-Floor Cantilevered Oriel Room jutting 4m South in mid-air!
            // X=[-22 .. -14] (8m wide), Z=[-16 .. -12] (4m overhang at Y=18..25m), propped on stone corbel brackets!
            Place(k.V1FloorMidA, grpLeftTower, new Vector3(-22f, yF3 + 0.15f, -16f), Quaternion.identity); // Solid bottom soffit slab!
            Place(k.V1FloorMidA, grpLeftTower, new Vector3(-18f, yF3 + 0.15f, -16f), Quaternion.identity);
            Place(k.V1WallCorA, grpLeftTower, new Vector3(-18f, yF3, -16f), Quaternion.Euler(0f, 180f, 0f)); // SW 4x4 corner [-22..-18]x[-16..-12]
            Place(k.V1WallCorA, grpLeftTower, new Vector3(-14f, yF3, -12f), Quaternion.Euler(0f, 90f, 0f));  // SE 4x4 corner [-18..-14]x[-16..-12]
            // Angled dark stone corbel brackets bracing the overhanging room underneath at Y=15.8..18m!
            if (k.V1ColTopA != null)
            {
                Place(k.V1ColTopA, grpLeftTower, new Vector3(-21.5f, yF3 - 2.05f, -12.4f), Quaternion.identity, new Vector3(0.9f, 1.0f, 1.8f));
                Place(k.V1ColTopA, grpLeftTower, new Vector3(-18.0f, yF3 - 2.05f, -12.4f), Quaternion.identity, new Vector3(0.9f, 1.0f, 1.8f));
                Place(k.V1ColTopA, grpLeftTower, new Vector3(-14.5f, yF3 - 2.05f, -12.4f), Quaternion.identity, new Vector3(0.9f, 1.0f, 1.8f));
                pieces += 3;
            }
            if (k.V1BeamA != null)
            {
                // At Yaw=+90, local -X ([-4..0]) points South (-Z) out under the 4m overhang; +26 deg pitch braces wall (Y=16.1) up to front edge (Y=17.95)!
                Place(k.V1BeamA, grpLeftTower, new Vector3(-21.5f, yF3 - 1.75f, -12.15f), Quaternion.Euler(0f, 90f, 26f));
                Place(k.V1BeamA, grpLeftTower, new Vector3(-18.0f, yF3 - 1.75f, -12.15f), Quaternion.Euler(0f, 90f, 26f));
                Place(k.V1BeamA, grpLeftTower, new Vector3(-14.5f, yF3 - 1.75f, -12.15f), Quaternion.Euler(0f, 90f, 26f));
                pieces += 3;
            }
            pieces += 4;
            AddDarkBox(darkBoxMin, darkBoxMax, new Vector3(-21.3f, yF3 + 0.3f, -15.3f), new Vector3(-14.7f, yF4 - 0.1f, -11.5f));

            // 4th-Floor Wraparound Lookout Gallery Deck at Y=25m covering BOTH the 12x12 tower AND the 8x4 overhanging room!
            Place(k.V1FloorMidA4x, grpLeftTower, new Vector3(-24f, yF4, -12f), Quaternion.identity, new Vector3(1.5f, 1f, 1.5f)); // [-24..-12]x[-12..0]
            Place(k.V1FloorMidA, grpLeftTower, new Vector3(-22f, yF4, -16f), Quaternion.identity);                                // [-22..-18]x[-16..-12]
            Place(k.V1FloorMidA, grpLeftTower, new Vector3(-18f, yF4, -16f), Quaternion.identity);                                // [-18..-14]x[-16..-12]
            pieces += 3;

            // Complete Perimeter Balustrade around the T-shaped 4th-Floor Lookout Gallery at Y=25m!
            Place(k.V1RailMid, grpLeftTower, new Vector3(-18f, yF4, -15.85f), Quaternion.identity);                          // South oriel [-22..-18]
            Place(k.V1RailMidDM, grpLeftTower, new Vector3(-14f, yF4, -15.85f), Quaternion.identity);                        // South oriel [-18..-14]
            Place(k.V1RailMid, grpLeftTower, new Vector3(-21.85f, yF4, -15.85f), Quaternion.Euler(0f, 90f, 0f));             // Oriel West [-15.85..-11.85]
            Place(k.V1RailMid, grpLeftTower, new Vector3(-14.15f, yF4, -11.85f), Quaternion.Euler(0f, 270f, 0f));            // Oriel East [-15.85..-11.85]
            Place(k.V1RailMid, grpLeftTower, new Vector3(-22f, yF4, -11.85f), Quaternion.identity, new Vector3(0.5f, 1f, 1f)); // Tower SW [-24..-22]
            Place(k.V1RailMid, grpLeftTower, new Vector3(-12f, yF4, -11.85f), Quaternion.identity, new Vector3(0.5f, 1f, 1f)); // Tower SE [-14..-12]
            Place(k.V1RailMid, grpLeftTower, new Vector3(-20f, yF4, -0.15f), Quaternion.identity);                           // Tower North [-24..-20]
            Place(k.V1RailMid, grpLeftTower, new Vector3(-16f, yF4, -0.15f), Quaternion.identity);                           // Tower North [-20..-16]
            Place(k.V1RailMid, grpLeftTower, new Vector3(-12f, yF4, -0.15f), Quaternion.identity);                           // Tower North [-16..-12]
            Place(k.V1RailMid, grpLeftTower, new Vector3(-23.85f, yF4, -12f), Quaternion.Euler(0f, 90f, 0f));                // Tower West [-12..-8]
            Place(k.V1RailMidDM, grpLeftTower, new Vector3(-23.85f, yF4, -8f), Quaternion.Euler(0f, 90f, 0f));               // Tower West [-8..-4]
            Place(k.V1RailMid, grpLeftTower, new Vector3(-23.85f, yF4, -4f), Quaternion.Euler(0f, 90f, 0f));                 // Tower West [-4..0]
            Place(k.V1RailMid, grpLeftTower, new Vector3(-12.15f, yF4, -8f), Quaternion.Euler(0f, 270f, 0f));                // Tower East [-12..-8]
            Place(k.V1RailMid, grpLeftTower, new Vector3(-12.15f, yF4, -4f), Quaternion.Euler(0f, 270f, 0f));                // Tower East [-8..-4]
            Place(k.V1RailMid, grpLeftTower, new Vector3(-12.15f, yF4, 0f), Quaternion.Euler(0f, 270f, 0f));                 // Tower East [-4..0]
            pieces += 15;

            // Stepped-in 8m x 8m 4th-Floor Belfry Chamber (X=[-22..-14], Z=[-10..-2], Y=25..32m) WITH Real Balcony Double Doors!
            pieces += BuildV1WallPerimeter(k, grpLeftTower, -22f, -14f, -10f, -2f, yF4,
                null, null, null, null, v1WindowWalls, v1DoorWalls);
            // Frame a closed wooden double-doorway centered on the South face of the 4th-floor Belfry (X=-18, Z=-10.42) opening onto the lookout gallery!
            PlaceFramedDoubleDoors(k, grpGlazingAndDoors, new Vector3(-18f, yF4 + 0.04f, -10.42f), Quaternion.Euler(0f, 180f, 0f), ref pieces, ref doors);
            AddDarkBox(darkBoxMin, darkBoxMax, new Vector3(-21.3f, yF4 + 0.1f, -9.3f), new Vector3(-14.7f, yF4 + 6.8f, -2.7f));

            // Steep Curved Gothic Witch-Hat Slate Spire + Tall Iron Cross Finial (Y=31.8 .. 43.8m)
            BuildGothicSpireObject(grpLeftTower, new Vector3(-18f, yF4 + 6.85f, -6f), baseRadius: 6.2f, spireHeight: 9.8f, finialHeight: 2.5f, SpireMeshPath, "Tower_Gothic_Spire");
            pieces++;

            // =========================================================================================
            // 4. WEST CONNECTED COLONNADE VERANDA (Y=4m) & 2ND-FLOOR WALKOUT TERRACE (Y=11m)
            //    X=[-32 .. -24] (8m wide), Z=[-8 .. +8] (16m deep) -> 100% FLUSH against X=-24!
            //    Connected by 4 real doorways (Watchtower Z=-6 on F1 & F2, Main Hall Z=+2 on F1 & F2)!
            // =========================================================================================
            pieces += BuildBasePerimeter(k, grpLeftLoggia, -32f, -24f, -8f, 8f, y0);
            AddDarkBox(darkBoxMin, darkBoxMax, new Vector3(-31.3f, -0.7f, -7.3f), new Vector3(-23.5f, yF1 - 0.05f, 7.3f));

            // Sealed 4m West Stone Garden Staircase descending West (-X) from X=-32 (Y=4m) to X=-38.72 (Y=0m) at Z=[0..4]
            if (k.V2BaseStairsA != null)
            {
                Place(k.V2BaseStairsA, grpLeftLoggia, new Vector3(-32.02f, y0, 3.15f), Quaternion.Euler(0f, 180f, 0f));
                pieces++;
                stairSeals.Add(new StairSealSpec
                {
                    TopCenter = new Vector3(-31.95f, yF1, 2.0f),
                    OutDir = Vector3.left, // -X
                    RunLength = 6.78f,
                    HalfWidth = 1.38f,
                    CheekThickness = 0.42f,
                    AddEndPedestals = true
                });
            }

            // Ground Veranda Floor (Y=4m) & 2nd-Floor Balcony Deck (Y=11m), overlapping 0.3m East into X=-23.7 for ZERO gap!
            for (int tier = 0; tier < 2; tier++)
            {
                float ly = tier == 0 ? yF1 : yF2;
                Place(k.V1FloorMidA4x, grpLeftLoggia, new Vector3(-32f, ly, -8f), Quaternion.identity, new Vector3(1.04f, 1f, 1f));
                Place(k.V1FloorMidA4x, grpLeftLoggia, new Vector3(-32f, ly, 0f), Quaternion.identity, new Vector3(1.04f, 1f, 1f));
                pieces += 2;
            }

            // 1-Story Stone Colonnade Pillars (Y=4..11m)
            float[] loggiaZ = { -7.5f, -3.5f, 0.2f, 3.8f, 7.5f };
            foreach (float lz in loggiaZ)
            {
                Place(k.V1ColMidA, grpLeftLoggia, new Vector3(-31.5f, yF1, lz), Quaternion.identity);
                pieces++;
            }
            Place(k.V1ColMidA, grpLeftLoggia, new Vector3(-27.5f, yF1, -7.5f), Quaternion.identity);
            Place(k.V1ColMidA, grpLeftLoggia, new Vector3(-27.5f, yF1, 7.5f), Quaternion.identity);
            pieces += 2;

            // Ground & 2nd-Floor Terrace Balustrades (connected right into X=-24 wall!)
            for (int tier = 0; tier < 2; tier++)
            {
                float ry = tier == 0 ? yF1 : yF2;
                Place(k.V1RailMid, grpLeftLoggia, new Vector3(-28f, ry, -7.85f), Quaternion.identity); // South [-32..-28]
                Place(k.V1RailMid, grpLeftLoggia, new Vector3(-24f, ry, -7.85f), Quaternion.identity); // South [-28..-24]
                Place(k.V1RailMid, grpLeftLoggia, new Vector3(-28f, ry, 7.85f), Quaternion.identity);  // North [-32..-28]
                Place(k.V1RailMid, grpLeftLoggia, new Vector3(-24f, ry, 7.85f), Quaternion.identity);  // North [-28..-24]

                Place(k.V1RailMid, grpLeftLoggia, new Vector3(-31.85f, ry, -8f), Quaternion.Euler(0f, 90f, 0f)); // West [-8..-4]
                Place(tier == 1 ? k.V1RailMidDM : k.V1RailMid, grpLeftLoggia, new Vector3(-31.85f, ry, -4f), Quaternion.Euler(0f, 90f, 0f)); // West [-4..0]
                if (tier == 1)
                {
                    Place(k.V1RailMid, grpLeftLoggia, new Vector3(-31.85f, ry, 0f), Quaternion.Euler(0f, 90f, 0f)); // West [0..+4] (open on F1 for stairs)
                    pieces++;
                }
                Place(k.V1RailMidDM, grpLeftLoggia, new Vector3(-31.85f, ry, 4f), Quaternion.Euler(0f, 90f, 0f)); // West [+4..+8]
                pieces += 7;
            }

            // =========================================================================================
            // 5. FRONT-RIGHT 3-LEVEL MANSARD TURRET (X=[+12 .. +28], Z=[-8 .. +8], 16m x 16m on 4m grid!)
            //    + 2-STORY PROJECTING SOUTH BAY EXTENSION (X=[+16 .. +24], Z=[-12 .. -8]) TOPPED BY
            //      3RD-FLOOR ATTIC DORMER BALCONY & DOUBLE DOORS (Y=18m)!
            //    + CONNECTED EAST 2ND-FLOOR CONSERVATORY-OVERLOOK BALCONY & DOUBLE DOORS (Y=11m)!
            // =========================================================================================
            const float rtX0 = 12f, rtX1 = 28f, rtZ0 = -8f, rtZ1 = 8f;
            pieces += BuildBasePerimeter(k, grpRightTurret, rtX0, rtX1, rtZ0, rtZ1, y0);
            pieces += BuildV1WallPerimeter(k, grpRightTurret, rtX0, rtX1, rtZ0, rtZ1, yF1,
                null, null, null, null, v1WindowWalls, v1DoorWalls);
            // East door at Z=-2 ([-4..0]) on F2 (Y=11m) opens directly onto the East 2nd-Floor Overlook Balcony!
            pieces += BuildV1WallPerimeter(k, grpRightTurret, rtX0, rtX1, rtZ0, rtZ1, yF2,
                null, null, eastDoorCenter: -2f, westDoorCenter: null, v1WindowWalls, v1DoorWalls);
            pieces += BuildV1SteepMansardRoof(k, grpRightTurret, rtX0, rtX1, rtZ0, rtZ1, yF3);
            AddDarkBox(darkBoxMin, darkBoxMax, new Vector3(rtX0 + 0.7f, -0.7f, rtZ0 + 0.7f), new Vector3(rtX1 - 0.7f, yF3 + 0.3f, rtZ1 - 0.7f));

            // 2-Story Projecting Front Bay Extension (X=[+16..+24], Z=[-12..-8], Y=0..18m) + 3rd-Floor Walk-Out Balcony (Y=18m)!
            Place(k.V2BaseCorA, grpRightTurret, new Vector3(20f, y0, -12f), Quaternion.Euler(0f, 180f, 0f)); // SW foundation
            Place(k.V2BaseCorA, grpRightTurret, new Vector3(24f, y0, -8f), Quaternion.Euler(0f, 90f, 0f));   // SE foundation
            Place(k.V1WallCorA, grpRightTurret, new Vector3(20f, yF1, -12f), Quaternion.Euler(0f, 180f, 0f)); // F1 SW
            Place(k.V1WallCorA, grpRightTurret, new Vector3(24f, yF1, -8f), Quaternion.Euler(0f, 90f, 0f));   // F1 SE
            Place(k.V1WallCorA, grpRightTurret, new Vector3(20f, yF2, -12f), Quaternion.Euler(0f, 180f, 0f)); // F2 SW
            Place(k.V1WallCorA, grpRightTurret, new Vector3(24f, yF2, -8f), Quaternion.Euler(0f, 90f, 0f));   // F2 SE
            // Solid 3rd-Floor Bay Balcony Deck (Y=18m, overlapping into Z=-8) + 3-sided railings + 3rd-floor dormer doorway!
            Place(k.V1FloorMidA, grpRightTurret, new Vector3(16f, yF3 + 0.1f, -12f), Quaternion.identity, new Vector3(1f, 1f, 1.08f));
            Place(k.V1FloorMidA, grpRightTurret, new Vector3(20f, yF3 + 0.1f, -12f), Quaternion.identity, new Vector3(1f, 1f, 1.08f));
            Place(k.V1RailMidDM, grpRightTurret, new Vector3(20f, yF3 + 0.1f, -11.85f), Quaternion.identity);
            Place(k.V1RailMid, grpRightTurret, new Vector3(24f, yF3 + 0.1f, -11.85f), Quaternion.identity);
            Place(k.V1RailMid, grpRightTurret, new Vector3(16.15f, yF3 + 0.1f, -11.85f), Quaternion.Euler(0f, 90f, 0f));
            Place(k.V1RailMid, grpRightTurret, new Vector3(23.85f, yF3 + 0.1f, -7.85f), Quaternion.Euler(0f, 270f, 0f));
            pieces += 12;
            AddDarkBox(darkBoxMin, darkBoxMax, new Vector3(16.7f, -0.7f, -11.3f), new Vector3(23.3f, yF3 - 0.05f, -7.5f));

            // 3rd-Floor Pitched Gothic Dormer Gable + Closed Wooden Double Doors opening directly onto the Y=18m Bay Balcony!
            if (k.V2RoofCrestC != null)
            {
                Place(k.V2RoofCrestC, grpRightTurret, new Vector3(20f, yF3 + 3.85f, rtZ0 + 3.35f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.75f, 0.95f, 0.95f));
                Place(k.V2RoofCrestC, grpRightTurret, new Vector3(rtX1 - 3.45f, yF3 + 1.45f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.82f, 0.95f, 0.95f));
                Place(k.V2RoofCrestC, grpRightTurret, new Vector3(20f, yF3 + 8.95f, -3.8f), Quaternion.identity);
                pieces += 3;
            }
            PlaceFramedDoubleDoors(k, grpGlazingAndDoors, new Vector3(20f, yF3 + 0.12f, -8.55f), Quaternion.Euler(0f, 180f, 0f), ref pieces, ref doors);
            // Solid dark stone dormer cheeks enclosing the sides between the 3rd-floor dormer doors (Z=-8.55) and sloped mansard roof!
            stoneBoxSeals.Add(new BoxSealSpec { Min = new Vector3(18.1f, yF3, -8.55f), Max = new Vector3(21.9f, yF3 + 4.35f, -6.2f) });

            BuildGothicSpireObject(grpRightTurret, new Vector3(20f, yF3 + 8.85f, 0f), baseRadius: 2.9f, spireHeight: 3.5f, finialHeight: 2.1f, SmallSpireMeshPath, "Turret_Cap_Finial");
            pieces++;

            // Connected East 2nd-Floor Overlook Balcony (X=[+28 .. +32], Z=[-6 .. +2], Y=11m, centered on East door Z=-2!)
            Place(k.V1FloorMidA, grpRightTurret, new Vector3(27.7f, yF2, -6f), Quaternion.identity, new Vector3(1.08f, 1f, 1f));
            Place(k.V1FloorMidA, grpRightTurret, new Vector3(27.7f, yF2, -2f), Quaternion.identity, new Vector3(1.08f, 1f, 1f));
            // Solid stone column pedestals from ground (Y=0..4m) + stone columns (Y=4..11m) supporting the East balcony!
            Place(k.V2ColBaseA, grpRightTurret, new Vector3(31.5f, y0, -5.5f), Quaternion.identity, new Vector3(1.2f, 1.02f, 1.2f));
            Place(k.V2ColBaseA, grpRightTurret, new Vector3(31.5f, y0, 1.5f), Quaternion.identity, new Vector3(1.2f, 1.02f, 1.2f));
            Place(k.V1ColMidA, grpRightTurret, new Vector3(31.5f, yF1, -5.5f), Quaternion.identity);
            Place(k.V1ColMidA, grpRightTurret, new Vector3(31.5f, yF1, 1.5f), Quaternion.identity);
            Place(k.V1RailMid, grpRightTurret, new Vector3(31.85f, yF2, -2f), Quaternion.Euler(0f, 270f, 0f));  // East [-6..-2]
            Place(k.V1RailMidDM, grpRightTurret, new Vector3(31.85f, yF2, 2f), Quaternion.Euler(0f, 270f, 0f)); // East [-2..+2]
            Place(k.V1RailMid, grpRightTurret, new Vector3(32f, yF2, -5.85f), Quaternion.identity);             // South [28..32]
            Place(k.V1RailMid, grpRightTurret, new Vector3(32f, yF2, 1.85f), Quaternion.identity);              // North [28..32]
            pieces += 10;

            // =========================================================================================
            // 6. REAR MANSARD WING (16m x 16m: X=[-16 .. 0], Z=[+12 .. +28]) + REAR PORCH & 2ND-FLOOR BALCONY
            //    + SKINNY 4-LEVEL REAR NEEDLE-SPIRE ATTIC TOWER (8m x 8m: X=[+2 .. +10], Z=[+8 .. +16], 36.8m!)
            //    + SEALED WROUGHT-IRON CONSERVATORY ON SOLID STONE PLINTH WITH DOUBLE DOORS
            // =========================================================================================
            pieces += BuildBasePerimeter(k, grpRearAndTowers, -16f, 0f, 12f, 28f, y0);
            // North doors at X=-6 ([-8..-4], exact 4m bay inside the [-12..-4] porch/balcony!) on BOTH F1 (Y=4m) and F2 (Y=11m)!
            pieces += BuildV1WallPerimeter(k, grpRearAndTowers, -16f, 0f, 12f, 28f, yF1,
                null, northDoorCenter: -6f, null, null, v1WindowWalls, v1DoorWalls);
            pieces += BuildV1WallPerimeter(k, grpRearAndTowers, -16f, 0f, 12f, 28f, yF2,
                null, northDoorCenter: -6f, null, null, v1WindowWalls, v1DoorWalls);
            pieces += BuildV1SteepMansardRoof(k, grpRearAndTowers, -16f, 0f, 12f, 28f, yF3);
            if (k.V2RoofCrestC != null)
            {
                Place(k.V2RoofCrestC, grpRearAndTowers, new Vector3(-8f, yF3 + 1.45f, 24.55f), Quaternion.Euler(0f, 0f, 0f));
                pieces++;
            }
            if (k.V2Chimney != null)
            {
                Place(k.V2Chimney, grpRearAndTowers, new Vector3(-12f, yF3 + 8.5f, 20f), Quaternion.Euler(-2.1f, 90f, 1.4f));
                pieces++;
            }
            AddDarkBox(darkBoxMin, darkBoxMax, new Vector3(-15.3f, -0.7f, 11.5f), new Vector3(-0.7f, yF3 + 0.3f, 27.3f));

            // Connected Rear Covered Back Porch (Y=4m) & 2nd-Floor Widow's Balcony (Y=11m): X=[-12 .. -4], Z=[+28 .. +32]
            Place(k.V2BaseCorA, grpRearAndTowers, new Vector3(-8f, y0, 32f), Quaternion.Euler(0f, 0f, 0f));    // NE [-8..-4]x[28..32]
            Place(k.V2BaseCorA, grpRearAndTowers, new Vector3(-12f, y0, 28f), Quaternion.Euler(0f, 270f, 0f)); // NW [-12..-8]x[28..32]
            AddDarkBox(darkBoxMin, darkBoxMax, new Vector3(-11.4f, -0.7f, 27.5f), new Vector3(-4.6f, yF1 - 0.05f, 31.4f));

            // Sealed 4m Rear Stone Staircase descending North (+Z) from Z=+32 (Y=4m) to Z=+38.72? Keep inside Z=+39 back fence -> descend East (+X) from X=-4!
            // Placing stairs on East face of Rear Porch (X=-4, Z=[28..32]) descending East (+X) from X=-4 to X=+2.72 keeps ample rear yard!
            if (k.V2BaseStairsA != null)
            {
                Place(k.V2BaseStairsA, grpRearAndTowers, new Vector3(-3.98f, y0, 28.85f), Quaternion.Euler(0f, 0f, 0f));
                pieces++;
                stairSeals.Add(new StairSealSpec
                {
                    TopCenter = new Vector3(-4.05f, yF1, 30.0f),
                    OutDir = Vector3.right, // +X
                    RunLength = 6.78f,
                    HalfWidth = 1.38f,
                    CheekThickness = 0.42f,
                    AddEndPedestals = true
                });
            }

            for (int tier = 0; tier < 2; tier++)
            {
                float py = tier == 0 ? yF1 : yF2;
                Place(k.V1FloorMidA, grpRearAndTowers, new Vector3(-12f, py, 27.7f), Quaternion.identity, new Vector3(1f, 1f, 1.08f));
                Place(k.V1FloorMidA, grpRearAndTowers, new Vector3(-8f, py, 27.7f), Quaternion.identity, new Vector3(1f, 1f, 1.08f));
                pieces += 2;
            }
            Place(k.V1ColMidA, grpRearAndTowers, new Vector3(-11.5f, yF1, 31.5f), Quaternion.identity);
            Place(k.V1ColMidA, grpRearAndTowers, new Vector3(-4.5f, yF1, 31.5f), Quaternion.identity);
            // Ground porch railings (East open for stairs) + Full 2nd-floor balcony railings
            Place(k.V1RailMid, grpRearAndTowers, new Vector3(-8f, yF1, 31.85f), Quaternion.identity);
            Place(k.V1RailMid, grpRearAndTowers, new Vector3(-4f, yF1, 31.85f), Quaternion.identity);
            Place(k.V1RailMid, grpRearAndTowers, new Vector3(-11.85f, yF1, 28f), Quaternion.Euler(0f, 90f, 0f));

            Place(k.V1RailMidDM, grpRearAndTowers, new Vector3(-8f, yF2, 31.85f), Quaternion.identity);
            Place(k.V1RailMid, grpRearAndTowers, new Vector3(-4f, yF2, 31.85f), Quaternion.identity);
            Place(k.V1RailMid, grpRearAndTowers, new Vector3(-11.85f, yF2, 28f), Quaternion.Euler(0f, 90f, 0f));
            Place(k.V1RailMid, grpRearAndTowers, new Vector3(-4.15f, yF2, 32f), Quaternion.Euler(0f, 270f, 0f));
            pieces += 9;

            // ABNORMAL HORROR FEATURE: Skinny 4-Level Rear-East Needle-Spire Attic Watch-Tower (8m x 8m on exact 4m grid: X=[+4..+12], Z=[+12..+20])
            // Sits 100% flush behind the Central Hall (Z=+12) and East wall (X=+12) with a razor-steep witch-needle spire (Y=0 .. 37.2m)!
            pieces += BuildBasePerimeter(k, grpRearAndTowers, 4f, 12f, 12f, 20f, y0);
            pieces += BuildV1WallPerimeter(k, grpRearAndTowers, 4f, 12f, 12f, 20f, yF1, null, null, null, null, v1WindowWalls, v1DoorWalls);
            pieces += BuildV1WallPerimeter(k, grpRearAndTowers, 4f, 12f, 12f, 20f, yF2, null, null, null, null, v1WindowWalls, v1DoorWalls);
            pieces += BuildV1WallPerimeter(k, grpRearAndTowers, 4f, 12f, 12f, 20f, yF3, null, null, null, null, v1WindowWalls, v1DoorWalls);
            Place(k.V1FloorMidA4x, grpRearAndTowers, new Vector3(3.5f, yF4, 11.5f), Quaternion.identity, new Vector3(1.12f, 1f, 1.12f));
            BuildGothicSpireObject(grpRearAndTowers, new Vector3(8f, yF4 + 0.05f, 16f), baseRadius: 5.4f, spireHeight: 9.6f, finialHeight: 2.6f, RearNeedleSpireMeshPath, "Rear_Needle_Spire");
            pieces += 2;
            AddDarkBox(darkBoxMin, darkBoxMax, new Vector3(4.7f, -0.7f, 12.7f), new Vector3(11.3f, yF4 - 0.05f, 19.3f));

            // OLD HAUNTED BACKYARD STONE & TIMBER WATER WELL behind the house (GreenHouse & its floor slab removed per user adjustment!)
            pieces += BuildHauntedBackyardWell(k, grpRearAndTowers, new Vector3(14.5f, 0f, 24.5f), y0);

            // =========================================================================================
            // 7. POPULATE WOODEN DOORS, DIRTY WINDOW GLASS, AND EERIE BOARDED-UP WINDOWS!
            // =========================================================================================
            int placedDoors = PopulateV1Doors(v1DoorWalls, k.V1DoorA, grpGlazingAndDoors);
            int placedGlass = PopulateV1WindowGlassAndBoards(v1WindowWalls, k.V1GlassA, k.WoodBoardA, grpGlazingAndDoors, out int boardPieces);
            doors += placedDoors;
            windows += placedGlass;
            pieces += placedDoors + placedGlass + boardPieces;

            // =========================================================================================
            // 8. COMPLETE 4-SIDED PERIMETER FENCE (INCLUDING UPRIGHT BACK FENCE & REAR GATE!),
            //    SEALED GATEHOUSE, FAMILY GRAVEYARD, DEAD TREES, RUSTED CAR & COURTYARD LANTERN POLES
            // =========================================================================================
            pieces += BuildPerimeterWallGatesAndHorrorGrounds(k, grpPerimeterWall, darkBoxMin, darkBoxMax, stairSeals, ref doors);

            // =========================================================================================
            // 9. SOLID WEATHERED-STONE STAIRCASE CHEEK-WALLS & UNDER-SEALS + DARK LIGHT-BLOCKERS
            // =========================================================================================
            BuildSolidStoneSealsMesh(k, grpUnderSeals, stairSeals, stoneBoxSeals);
            BuildMultiWingInteriorLightBlockers(grpBlockers, darkBoxMin, darkBoxMax);

            return root;
        }

        #region Modular Wing & Roof Builders

        private static int BuildBasePerimeter(KitPrefabs k, Transform parent, float x0, float x1, float z0, float z1, float y)
        {
            if (k.V2BaseCorA == null || k.V2BaseMidA == null) return 0;
            int c = 0;

            Place(k.V2BaseCorA, parent, new Vector3(x1 - 4f, y, z1), Quaternion.Euler(0f, 0f, 0f));
            Place(k.V2BaseCorA, parent, new Vector3(x1, y, z0 + 4f), Quaternion.Euler(0f, 90f, 0f));
            Place(k.V2BaseCorA, parent, new Vector3(x0 + 4f, y, z0), Quaternion.Euler(0f, 180f, 0f));
            Place(k.V2BaseCorA, parent, new Vector3(x0, y, z1 - 4f), Quaternion.Euler(0f, 270f, 0f));
            c += 4;

            for (float x = x0 + 4f; x <= x1 - 8f + 0.01f; x += 4f)
            {
                Place(k.V2BaseMidA, parent, new Vector3(x, y, z1), Quaternion.Euler(0f, 0f, 0f));
                c++;
            }
            for (float x = x0 + 8f; x <= x1 - 4f + 0.01f; x += 4f)
            {
                Place(k.V2BaseMidA, parent, new Vector3(x, y, z0), Quaternion.Euler(0f, 180f, 0f));
                c++;
            }
            for (float z = z0 + 8f; z <= z1 - 4f + 0.01f; z += 4f)
            {
                Place(k.V2BaseMidA, parent, new Vector3(x1, y, z), Quaternion.Euler(0f, 90f, 0f));
                c++;
            }
            for (float z = z0 + 4f; z <= z1 - 8f + 0.01f; z += 4f)
            {
                Place(k.V2BaseMidA, parent, new Vector3(x0, y, z), Quaternion.Euler(0f, 270f, 0f));
                c++;
            }
            return c;
        }

        /// <summary>
        /// Builds a 7m-tall dark Victorian Villa1 exterior wall ring around [x0..x1] x [z0..z1],
        /// supporting doorways on ALL 4 sides (South, North, East, and West) so every balcony has a real door!
        /// </summary>
        private static int BuildV1WallPerimeter(
            KitPrefabs k,
            Transform parent,
            float x0, float x1, float z0, float z1, float y,
            float? southDoorCenter,
            float? northDoorCenter,
            float? eastDoorCenter,
            float? westDoorCenter,
            List<Transform> windowWalls,
            List<Transform> doorWalls)
        {
            if (k.V1WallCorA == null || k.V1WallMidA == null) return 0;
            int c = 0;

            Place(k.V1WallCorA, parent, new Vector3(x1 - 4f, y, z1), Quaternion.Euler(0f, 0f, 0f));
            Place(k.V1WallCorA, parent, new Vector3(x1, y, z0 + 4f), Quaternion.Euler(0f, 90f, 0f));
            Place(k.V1WallCorA, parent, new Vector3(x0 + 4f, y, z0), Quaternion.Euler(0f, 180f, 0f));
            Place(k.V1WallCorA, parent, new Vector3(x0, y, z1 - 4f), Quaternion.Euler(0f, 270f, 0f));
            c += 4;

            // North edge (+Z, Yaw=0, segment covers [x .. x+4], center = x + 2)
            for (float x = x0 + 4f; x <= x1 - 8f + 0.01f; x += 4f)
            {
                bool isDoor = northDoorCenter.HasValue && Mathf.Abs((x + 2f) - northDoorCenter.Value) < 1.9f;
                GameObject pf = isDoor && k.V1WallMidB != null ? k.V1WallMidB : k.V1WallMidA;
                GameObject w = Place(pf, parent, new Vector3(x, y, z1), Quaternion.Euler(0f, 0f, 0f));
                if (isDoor) doorWalls.Add(w.transform); else windowWalls.Add(w.transform);
                c++;
            }

            // South edge (-Z, Yaw=180, segment covers [x-4 .. x], center = x - 2)
            for (float x = x0 + 8f; x <= x1 - 4f + 0.01f; x += 4f)
            {
                bool isDoor = southDoorCenter.HasValue && Mathf.Abs((x - 2f) - southDoorCenter.Value) < 1.9f;
                GameObject pf = isDoor && k.V1WallMidB != null ? k.V1WallMidB : k.V1WallMidA;
                GameObject w = Place(pf, parent, new Vector3(x, y, z0), Quaternion.Euler(0f, 180f, 0f));
                if (isDoor) doorWalls.Add(w.transform); else windowWalls.Add(w.transform);
                c++;
            }

            // East edge (+X, Yaw=90, segment covers [z-4 .. z], center = z - 2)
            int idxE = 0;
            for (float z = z0 + 8f; z <= z1 - 4f + 0.01f; z += 4f)
            {
                bool isDoor = eastDoorCenter.HasValue && Mathf.Abs((z - 2f) - eastDoorCenter.Value) < 1.9f;
                GameObject pf = isDoor && k.V1WallMidB != null
                    ? k.V1WallMidB
                    : ((idxE % 3 == 1 && k.V1WallMidE != null) ? k.V1WallMidE : k.V1WallMidA);
                GameObject w = Place(pf, parent, new Vector3(x1, y, z), Quaternion.Euler(0f, 90f, 0f));
                if (isDoor) doorWalls.Add(w.transform);
                else if (pf == k.V1WallMidA) windowWalls.Add(w.transform);
                idxE++;
                c++;
            }

            // West edge (-X, Yaw=270, segment covers [z .. z+4], center = z + 2)
            int idxW = 0;
            for (float z = z0 + 4f; z <= z1 - 8f + 0.01f; z += 4f)
            {
                bool isDoor = westDoorCenter.HasValue && Mathf.Abs((z + 2f) - westDoorCenter.Value) < 1.9f;
                GameObject pf = isDoor && k.V1WallMidB != null
                    ? k.V1WallMidB
                    : ((idxW % 3 == 2 && k.V1WallMidE != null) ? k.V1WallMidE : k.V1WallMidA);
                GameObject w = Place(pf, parent, new Vector3(x0, y, z), Quaternion.Euler(0f, 270f, 0f));
                if (isDoor) doorWalls.Add(w.transform);
                else if (pf == k.V1WallMidA) windowWalls.Add(w.transform);
                idxW++;
                c++;
            }

            return c;
        }

        private static int BuildV1SteepMansardRoof(
            KitPrefabs k,
            Transform parent,
            float x0, float x1, float z0, float z1, float y)
        {
            if (k.V1TopCorA == null || k.V1TopMidA == null || k.V1RoofMidA == null) return 0;
            int c = 0;

            Place(k.V1TopCorA, parent, new Vector3(x1 - 8f, y, z1), Quaternion.Euler(0f, 0f, 0f));
            Place(k.V1TopCorA, parent, new Vector3(x1, y, z0 + 8f), Quaternion.Euler(0f, 90f, 0f));
            Place(k.V1TopCorA, parent, new Vector3(x0 + 8f, y, z0), Quaternion.Euler(0f, 180f, 0f));
            Place(k.V1TopCorA, parent, new Vector3(x0, y, z1 - 8f), Quaternion.Euler(0f, 270f, 0f));
            c += 4;

            for (float x = x0 + 8f; x <= x1 - 12f + 0.01f; x += 4f)
            {
                Place(k.V1TopMidA, parent, new Vector3(x, y, z1), Quaternion.Euler(0f, 0f, 0f));
                c++;
            }
            for (float x = x0 + 12f; x <= x1 - 8f + 0.01f; x += 4f)
            {
                Place(k.V1TopMidA, parent, new Vector3(x, y, z0), Quaternion.Euler(0f, 180f, 0f));
                c++;
            }
            for (float z = z0 + 12f; z <= z1 - 8f + 0.01f; z += 4f)
            {
                Place(k.V1TopMidA, parent, new Vector3(x1, y, z), Quaternion.Euler(0f, 90f, 0f));
                c++;
            }
            for (float z = z0 + 8f; z <= z1 - 12f + 0.01f; z += 4f)
            {
                Place(k.V1TopMidA, parent, new Vector3(x0, y, z), Quaternion.Euler(0f, 270f, 0f));
                c++;
            }

            float roofY = y + 9.10f;
            for (float x = x0 + 4f; x <= x1 - 8f + 0.01f; x += 4f)
            {
                for (float z = z0 + 4f; z <= z1 - 8f + 0.01f; z += 4f)
                {
                    Place(k.V1RoofMidA, parent, new Vector3(x, roofY, z), Quaternion.identity);
                    c++;
                }
            }

            return c;
        }

        private static void PlaceFramedDoubleDoors(
            KitPrefabs k,
            Transform parent,
            Vector3 centerBottomPos,
            Quaternion facingRot,
            ref int pieces,
            ref int doors)
        {
            if (k.V1DoorA == null) return;
            Mesh dm = GetFirstSharedMesh(k.V1DoorA);
            if (dm == null) return;
            Bounds db = dm.bounds;
            float leafW = db.size.x;

            for (int side = -1; side <= 1; side += 2)
            {
                float shiftX = side * (leafW * 0.48f);
                Vector3 localOffset = new Vector3(shiftX - db.center.x, -db.min.y, -db.center.z);
                Place(k.V1DoorA, parent, centerBottomPos + facingRot * localOffset, facingRot);
                pieces++;
                doors++;
            }
        }

        private static void BuildGothicSpireObject(
            Transform parent,
            Vector3 localPos,
            float baseRadius,
            float spireHeight,
            float finialHeight,
            string meshAssetPath,
            string objName)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(SpireMatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, SpireMatPath);
            }
            mat.SetColor("_BaseColor", new Color(0.16f, 0.17f, 0.19f, 1f));
            mat.SetFloat("_Smoothness", 0.16f);
            mat.SetFloat("_Metallic", 0.15f);
            EditorUtility.SetDirty(mat);

            const int sides = 8;
            const int rings = 5;
            List<Vector3> verts = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<int> tris = new List<int>();

            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float y = t * spireHeight;
                float rad = baseRadius * Mathf.Pow(1f - t, 1.38f) + 0.05f * (1f - t);

                for (int s = 0; s < sides; s++)
                {
                    float ang = (s / (float)sides) * Mathf.PI * 2f + Mathf.PI / 8f;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    verts.Add(dir * rad + Vector3.up * y);
                    normals.Add((dir + Vector3.up * 0.45f).normalized);
                }
            }

            for (int r = 0; r < rings; r++)
            {
                int row0 = r * sides;
                int row1 = (r + 1) * sides;
                for (int s = 0; s < sides; s++)
                {
                    int next = (s + 1) % sides;
                    tris.Add(row0 + s); tris.Add(row1 + s); tris.Add(row0 + next);
                    tris.Add(row0 + next); tris.Add(row1 + s); tris.Add(row1 + next);
                }
            }

            int centerBotIdx = verts.Count;
            verts.Add(Vector3.zero);
            normals.Add(Vector3.down);
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                tris.Add(centerBotIdx); tris.Add(s); tris.Add(next);
            }

            AppendBox(verts, normals, tris,
                new Vector3(-0.07f, spireHeight - 0.3f, -0.07f),
                new Vector3(0.07f, spireHeight + finialHeight, 0.07f));
            AppendBox(verts, normals, tris,
                new Vector3(-0.52f, spireHeight + finialHeight * 0.58f, -0.04f),
                new Vector3(0.52f, spireHeight + finialHeight * 0.66f, 0.04f));
            AppendBox(verts, normals, tris,
                new Vector3(-0.18f, spireHeight + 0.15f, -0.18f),
                new Vector3(0.18f, spireHeight + 0.45f, 0.18f));

            Mesh meshAsset = SaveOrUpdateMeshAsset(meshAssetPath, Path.GetFileNameWithoutExtension(meshAssetPath), verts, normals, tris, null);

            GameObject go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = meshAsset;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>
        /// Builds a detailed, eerie Gothic Horror Stone & Timber Water Well behind the house,
        /// connected to the rear porch stairs by a weathered backyard wooden/stone footpath.
        /// </summary>
        private static int BuildHauntedBackyardWell(KitPrefabs k, Transform parent, Vector3 wellPos, float y0)
        {
            int c = 0;
            Transform wellRoot = CreateGroup(parent, "Old_Backyard_Well");
            wellRoot.localPosition = new Vector3(wellPos.x, 0f, wellPos.z);
            wellRoot.localRotation = Quaternion.Euler(0f, -22f, 0f);

            // 1. URP Materials using Flooded_Grounds' real cobblestone & weathered dark wood textures
            Material stoneMat = AssetDatabase.LoadAssetAtPath<Material>(WellStoneMatPath);
            if (stoneMat == null)
            {
                stoneMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(stoneMat, WellStoneMatPath);
            }
            if (k.CobbleRocks != null && k.CobbleRocks.Length > 0 && k.CobbleRocks[0] != null)
            {
                Renderer rr = k.CobbleRocks[0].GetComponentInChildren<Renderer>(true);
                if (rr != null && rr.sharedMaterial != null)
                {
                    Texture alb = ExtractSavedTexture(rr.sharedMaterial, "_MainTex", "_BaseMap");
                    Texture nrm = ExtractSavedTexture(rr.sharedMaterial, "_BumpMap");
                    if (alb != null)
                    {
                        stoneMat.SetTexture("_BaseMap", alb);
                        stoneMat.SetTextureScale("_BaseMap", new Vector2(2.2f, 1.4f));
                    }
                    if (nrm != null)
                    {
                        stoneMat.SetTexture("_BumpMap", nrm);
                        stoneMat.SetTextureScale("_BumpMap", new Vector2(2.2f, 1.4f));
                        stoneMat.EnableKeyword("_NORMALMAP");
                    }
                }
            }
            stoneMat.SetColor("_BaseColor", new Color(0.58f, 0.60f, 0.56f, 1f));
            stoneMat.SetFloat("_Smoothness", 0.14f);
            stoneMat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(stoneMat);

            Material woodMat = AssetDatabase.LoadAssetAtPath<Material>(WellWoodMatPath);
            if (woodMat == null)
            {
                woodMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(woodMat, WellWoodMatPath);
            }
            if (k.OuthouseA != null)
            {
                Renderer wr = k.OuthouseA.GetComponentInChildren<Renderer>(true);
                if (wr != null && wr.sharedMaterial != null)
                {
                    Texture alb = wr.sharedMaterial.GetTexture("_BaseMap");
                    if (alb == null) alb = ExtractSavedTexture(wr.sharedMaterial, "_BaseMap", "_MainTex");
                    Texture nrm = wr.sharedMaterial.GetTexture("_BumpMap");
                    if (nrm == null) nrm = ExtractSavedTexture(wr.sharedMaterial, "_BumpMap");
                    if (alb != null)
                    {
                        woodMat.SetTexture("_BaseMap", alb);
                        woodMat.SetTextureScale("_BaseMap", new Vector2(0.55f, 0.55f));
                    }
                    if (nrm != null)
                    {
                        woodMat.SetTexture("_BumpMap", nrm);
                        woodMat.SetTextureScale("_BumpMap", new Vector2(0.55f, 0.55f));
                        woodMat.EnableKeyword("_NORMALMAP");
                    }
                }
            }
            woodMat.SetColor("_BaseColor", new Color(0.52f, 0.48f, 0.44f, 1f));
            woodMat.SetFloat("_Smoothness", 0.10f);
            woodMat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(woodMat);

            Material waterMat = AssetDatabase.LoadAssetAtPath<Material>(WellWaterMatPath);
            if (waterMat == null)
            {
                waterMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(waterMat, WellWaterMatPath);
            }
            waterMat.SetColor("_BaseColor", new Color(0.015f, 0.028f, 0.025f, 1f));
            waterMat.SetFloat("_Smoothness", 0.92f);
            waterMat.SetFloat("_Metallic", 0.08f);
            EditorUtility.SetDirty(waterMat);

            Material ironMat = AssetDatabase.LoadAssetAtPath<Material>(SpireMatPath);

            // 2. Cylindrical Mossy Stone Apron, Masonry Well Curb, Coping Rim & Deep Inner Shaft
            List<Vector3> sVerts = new List<Vector3>();
            List<Vector3> sNorms = new List<Vector3>();
            List<Vector2> sUvs = new List<Vector2>();
            List<int> sTris = new List<int>();

            const int segs = 16;
            // Circular stone apron ring around well base (rInner=0.84, rOuter=2.10, Y=-0.55 .. +0.12)
            AddHollowCylinder(sVerts, sNorms, sUvs, sTris, Vector3.zero, 0.84f, 2.10f, -0.55f, 0.12f, segs);
            // Main circular stone masonry well wall (rInner=0.84, rOuter=1.20, Y=0.10 .. 1.02)
            AddHollowCylinder(sVerts, sNorms, sUvs, sTris, Vector3.zero, 0.84f, 1.20f, 0.10f, 1.02f, segs);
            // Overhanging bevelled stone coping rim at top of well (rInner=0.80, rOuter=1.30, Y=1.02 .. 1.18)
            AddHollowCylinder(sVerts, sNorms, sUvs, sTris, Vector3.zero, 0.80f, 1.30f, 1.02f, 1.18f, segs);
            // Deep dark inner masonry shaft descending underground (rInner=0.82, rOuter=0.92, Y=-2.60 .. 0.12)
            AddHollowCylinder(sVerts, sNorms, sUvs, sTris, Vector3.zero, 0.82f, 0.92f, -2.60f, 0.12f, segs);

            Mesh wellStoneMesh = SaveOrUpdateMeshAsset(WellStoneMeshPath, "Bungalow_WellStone", sVerts, sNorms, sTris, sUvs);
            GameObject stoneGo = new GameObject("Well_Stone_Masonry");
            stoneGo.transform.SetParent(wellRoot, false);
            stoneGo.AddComponent<MeshFilter>().sharedMesh = wellStoneMesh;
            stoneGo.AddComponent<MeshRenderer>().sharedMaterial = stoneMat;
            stoneGo.AddComponent<MeshCollider>().sharedMesh = wellStoneMesh;
            c++;

            // 3. Eerie Dark Reflective Water Surface Deep Inside the Well Shaft (Y = -1.35m)
            List<Vector3> wVerts = new List<Vector3>();
            List<Vector3> wNorms = new List<Vector3>();
            List<Vector2> wUvs = new List<Vector2>();
            List<int> wTris = new List<int>();
            AddSolidCylinder(wVerts, wNorms, wUvs, wTris, new Vector3(0f, -1.45f, 0f), 0.83f, 0.12f, segs);
            Mesh waterMesh = SaveOrUpdateMeshAsset(WellWaterMeshPath, "Bungalow_WellWater", wVerts, wNorms, wTris, wUvs);
            GameObject waterGo = new GameObject("Well_Abyss_Water");
            waterGo.transform.SetParent(wellRoot, false);
            waterGo.AddComponent<MeshFilter>().sharedMesh = waterMesh;
            waterGo.AddComponent<MeshRenderer>().sharedMaterial = waterMat;

            // 4. Weathered Timber Support Posts, Angled Braces, Crooked Pitched Shingle Canopy, Windlass Drum, Rope & Hanging Bucket
            List<Vector3> tVerts = new List<Vector3>();
            List<Vector3> tNorms = new List<Vector3>();
            List<Vector2> tUvs = new List<Vector2>();
            List<int> tTris = new List<int>();

            // Left & right main timber upright posts (X = -1.08 and +1.08, rising from stone apron Y=0.10 to Y=2.55)
            AddOrientedBox(tVerts, tNorms, tUvs, tTris, Vector3.zero, Vector3.forward, Vector3.right, -1.17f, -0.99f, -0.09f, 0.09f, 0.10f, 2.55f);
            AddOrientedBox(tVerts, tNorms, tUvs, tTris, Vector3.zero, Vector3.forward, Vector3.right, 0.99f, 1.17f, -0.09f, 0.09f, 0.10f, 2.52f);
            // Timber base cross-feet & top tie-beam + ridge purlin
            AddOrientedBox(tVerts, tNorms, tUvs, tTris, Vector3.zero, Vector3.forward, Vector3.right, -1.20f, -0.96f, -0.52f, 0.52f, 0.10f, 0.24f);
            AddOrientedBox(tVerts, tNorms, tUvs, tTris, Vector3.zero, Vector3.forward, Vector3.right, 0.96f, 1.20f, -0.52f, 0.52f, 0.10f, 0.24f);
            AddOrientedBox(tVerts, tNorms, tUvs, tTris, Vector3.zero, Vector3.forward, Vector3.right, -1.24f, 1.24f, -0.08f, 0.08f, 2.40f, 2.56f);
            AddOrientedBox(tVerts, tNorms, tUvs, tTris, Vector3.zero, Vector3.forward, Vector3.right, -1.42f, 1.42f, -0.06f, 0.06f, 3.16f, 3.30f);
            // Center vertical king-post supporting the pitched roof ridge
            AddOrientedBox(tVerts, tNorms, tUvs, tTris, Vector3.zero, Vector3.forward, Vector3.right, -0.07f, 0.07f, -0.07f, 0.07f, 2.54f, 3.24f);

            // Steeply pitched double-slope wooden shingle gable roof (slightly sagged horror profile: Y=2.36 at eaves Z=+-1.12 up to Y=3.28 at Z=0)
            AddThickRoofSlope(tVerts, tNorms, tUvs, tTris, xMin: -1.45f, xMax: 1.45f, z0: 0.0f, y0: 3.28f, z1: 1.14f, y1: 2.34f, thickness: 0.09f);
            AddThickRoofSlope(tVerts, tNorms, tUvs, tTris, xMin: -1.45f, xMax: 1.45f, z0: -1.14f, y0: 2.30f, z1: 0.0f, y1: 3.28f, thickness: 0.09f);

            // Horizontal cylindrical wooden windlass roller log (X=[-0.98..+0.98] at Y=1.74) + coiled rope collar + vertical hanging rope
            AddHorizontalXTube(tVerts, tNorms, tUvs, tTris, -0.98f, 0.98f, 1.74f, 0f, 0.11f, 10);
            AddHorizontalXTube(tVerts, tNorms, tUvs, tTris, -0.22f, 0.22f, 1.74f, 0f, 0.145f, 10);
            AddSolidCylinder(tVerts, tNorms, tUvs, tTris, new Vector3(0.04f, 0.72f, 0.09f), 0.024f, 1.02f, 8);

            // Old wooden water bucket dangling ominously inside the mouth of the well (Y=0.34 .. 0.74)
            AddHollowCylinder(tVerts, tNorms, tUvs, tTris, new Vector3(0.04f, 0f, 0.09f), 0.16f, 0.21f, 0.34f, 0.74f, 10);
            AddSolidCylinder(tVerts, tNorms, tUvs, tTris, new Vector3(0.04f, 0.34f, 0.09f), 0.19f, 0.04f, 10);

            Mesh wellTimberMesh = SaveOrUpdateMeshAsset(WellTimberMeshPath, "Bungalow_WellTimber", tVerts, tNorms, tTris, tUvs);
            GameObject timberGo = new GameObject("Well_Timber_Canopy_And_Bucket");
            timberGo.transform.SetParent(wellRoot, false);
            timberGo.AddComponent<MeshFilter>().sharedMesh = wellTimberMesh;
            timberGo.AddComponent<MeshRenderer>().sharedMaterial = woodMat;
            timberGo.AddComponent<MeshCollider>().sharedMesh = wellTimberMesh;
            c++;

            // 5. Rusted Wrought-Iron Hand Crank, Axle & Bucket Barrel Hoops
            List<Vector3> iVerts = new List<Vector3>();
            List<Vector3> iNorms = new List<Vector3>();
            List<Vector2> iUvs = new List<Vector2>();
            List<int> iTris = new List<int>();

            AddHorizontalXTube(iVerts, iNorms, iUvs, iTris, -1.24f, 1.34f, 1.74f, 0f, 0.032f, 8); // Iron windlass axle
            AddOrientedBox(iVerts, iNorms, iUvs, iTris, Vector3.zero, Vector3.forward, Vector3.right, 1.30f, 1.36f, -0.03f, 0.36f, 1.71f, 1.77f); // Crank arm
            AddHorizontalXTube(iVerts, iNorms, iUvs, iTris, 1.33f, 1.56f, 1.74f, 0.33f, 0.028f, 8); // Crank grip handle
            AddHollowCylinder(iVerts, iNorms, iUvs, iTris, new Vector3(0.04f, 0f, 0.09f), 0.205f, 0.222f, 0.40f, 0.44f, 10); // Lower iron bucket hoop
            AddHollowCylinder(iVerts, iNorms, iUvs, iTris, new Vector3(0.04f, 0f, 0.09f), 0.205f, 0.222f, 0.65f, 0.69f, 10); // Upper iron bucket hoop

            Mesh wellIronMesh = SaveOrUpdateMeshAsset(WellIronMeshPath, "Bungalow_WellIron", iVerts, iNorms, iTris, iUvs);
            GameObject ironGo = new GameObject("Well_WroughtIron_Crank_And_Hoops");
            ironGo.transform.SetParent(wellRoot, false);
            ironGo.AddComponent<MeshFilter>().sharedMesh = wellIronMesh;
            ironGo.AddComponent<MeshRenderer>().sharedMaterial = ironMat;
            c++;

            // 6. Half-pried weathered wooden planks resting across one side of the stone well rim
            if (k.WoodBoardA != null)
            {
                Place(k.WoodBoardA, wellRoot, new Vector3(0.95f, 1.21f, -0.46f), Quaternion.Euler(90f, 14f, 0f), new Vector3(1.10f, 0.22f, 1.2f));
                Place(k.WoodBoardA, wellRoot, new Vector3(0.88f, 1.23f, -0.78f), Quaternion.Euler(87f, -9f, 0f), new Vector3(0.95f, 0.18f, 1.2f));
                c += 2;
            }

            // 7. Weathered Wooden Boardwalk / Footpath connecting Rear Porch Stairs (X=+2.8, Z=+30.0) to the Backyard Well (X=+14.5, Z=+24.5)
            if (k.WoodPathA != null)
            {
                // Struct_WoodPath_A spans local X=[0..8.2m], Z=[-2..+2m], Y=0.13m
                Place(k.WoodPathA, parent, new Vector3(3.2f, y0 + 0.03f, 29.8f), Quaternion.Euler(0f, 26f, 0f), new Vector3(0.85f, 1f, 0.48f));
                Place(k.WoodPathA, parent, new Vector3(8.8f, y0 + 0.03f, 27.1f), Quaternion.Euler(0f, 24f, 0f), new Vector3(0.75f, 1f, 0.48f));
                c += 2;
            }

            // 8. Gnarled Dead Tree & Mossy Cobble Boulders beside the Haunted Backyard Well
            if (k.DeadTree != null)
            {
                Place(k.DeadTree, parent, new Vector3(wellPos.x + 4.4f, y0 - 0.1f, wellPos.z + 2.8f), Quaternion.Euler(0f, 68f, 0f), new Vector3(0.82f, 0.88f, 0.82f));
                c++;
            }
            if (k.CobbleRocks != null && k.CobbleRocks.Length > 0)
            {
                Place(k.CobbleRocks[0], wellRoot, new Vector3(-1.85f, -0.18f, 1.15f), Quaternion.Euler(0f, 35f, 0f), Vector3.one * 0.48f);
                Place(k.CobbleRocks[1 % k.CobbleRocks.Length], wellRoot, new Vector3(1.75f, -0.20f, -1.25f), Quaternion.Euler(0f, 140f, 0f), Vector3.one * 0.42f);
                c += 2;
            }

            return c;
        }

        private static void AddHollowCylinder(
            List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris,
            Vector3 center, float rInner, float rOuter, float yMin, float yMax, int segs)
        {
            for (int s = 0; s < segs; s++)
            {
                float a0 = (s / (float)segs) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)segs) * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));

                Vector3 ob0 = center + d0 * rOuter + Vector3.up * yMin;
                Vector3 ob1 = center + d1 * rOuter + Vector3.up * yMin;
                Vector3 ot0 = center + d0 * rOuter + Vector3.up * yMax;
                Vector3 ot1 = center + d1 * rOuter + Vector3.up * yMax;

                Vector3 ib0 = center + d0 * rInner + Vector3.up * yMin;
                Vector3 ib1 = center + d1 * rInner + Vector3.up * yMin;
                Vector3 it0 = center + d0 * rInner + Vector3.up * yMax;
                Vector3 it1 = center + d1 * rInner + Vector3.up * yMax;

                AddQuad(verts, normals, uvs, tris, ob0, ot0, ot1, ob1); // Outer wall
                AddQuad(verts, normals, uvs, tris, ib1, it1, it0, ib0); // Inner wall
                AddQuad(verts, normals, uvs, tris, it0, it1, ot1, ot0); // Top rim
                AddQuad(verts, normals, uvs, tris, ob0, ob1, ib1, ib0); // Bottom cap
            }
        }

        private static void AddSolidCylinder(
            List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris,
            Vector3 bottomCenter, float radius, float height, int segs)
        {
            float y0 = bottomCenter.y;
            float y1 = y0 + height;
            Vector3 c = new Vector3(bottomCenter.x, 0f, bottomCenter.z);
            for (int s = 0; s < segs; s++)
            {
                float a0 = (s / (float)segs) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)segs) * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));

                Vector3 b0 = c + d0 * radius + Vector3.up * y0;
                Vector3 b1 = c + d1 * radius + Vector3.up * y0;
                Vector3 t0 = c + d0 * radius + Vector3.up * y1;
                Vector3 t1 = c + d1 * radius + Vector3.up * y1;

                AddQuad(verts, normals, uvs, tris, b0, t0, t1, b1);

                int tb = verts.Count;
                verts.Add(c + Vector3.up * y1);
                verts.Add(t0);
                verts.Add(t1);
                normals.Add(Vector3.up);
                normals.Add(Vector3.up);
                normals.Add(Vector3.up);
                uvs.Add(new Vector2(0.5f, 0.5f));
                uvs.Add(new Vector2(0.5f + d0.x * 0.5f, 0.5f + d0.z * 0.5f));
                uvs.Add(new Vector2(0.5f + d1.x * 0.5f, 0.5f + d1.z * 0.5f));
                tris.Add(tb + 0); tris.Add(tb + 2); tris.Add(tb + 1);
            }
        }

        private static void AddHorizontalXTube(
            List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris,
            float x0, float x1, float cy, float cz, float radius, int segs)
        {
            for (int s = 0; s < segs; s++)
            {
                float a0 = (s / (float)segs) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)segs) * Mathf.PI * 2f;
                Vector3 r0 = new Vector3(0f, Mathf.Cos(a0), Mathf.Sin(a0)) * radius;
                Vector3 r1 = new Vector3(0f, Mathf.Cos(a1), Mathf.Sin(a1)) * radius;

                Vector3 p00 = new Vector3(x0, cy, cz) + r0;
                Vector3 p01 = new Vector3(x0, cy, cz) + r1;
                Vector3 p10 = new Vector3(x1, cy, cz) + r0;
                Vector3 p11 = new Vector3(x1, cy, cz) + r1;

                AddQuad(verts, normals, uvs, tris, p00, p01, p11, p10);
            }
        }

        private static void AddThickRoofSlope(
            List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris,
            float xMin, float xMax, float z0, float y0, float z1, float y1, float thickness)
        {
            Vector3 t00 = new Vector3(xMin, y0, z0);
            Vector3 t10 = new Vector3(xMax, y0, z0);
            Vector3 t01 = new Vector3(xMin, y1, z1);
            Vector3 t11 = new Vector3(xMax, y1, z1);

            Vector3 b00 = t00 - Vector3.up * thickness;
            Vector3 b10 = t10 - Vector3.up * thickness;
            Vector3 b01 = t01 - Vector3.up * thickness;
            Vector3 b11 = t11 - Vector3.up * thickness;

            AddQuad(verts, normals, uvs, tris, t00, t01, t11, t10); // Upper shingle surface
            AddQuad(verts, normals, uvs, tris, b10, b11, b01, b00); // Underside soffit
            AddQuad(verts, normals, uvs, tris, b00, b01, t01, t00); // Left bargeboard
            AddQuad(verts, normals, uvs, tris, t10, t11, b11, b10); // Right bargeboard
            AddQuad(verts, normals, uvs, tris, b10, b00, t00, t10); // z0 edge
            AddQuad(verts, normals, uvs, tris, b01, b11, t11, t01); // z1 edge
        }

        #endregion

        #region Estate Wall, Front & Rear Gates, Sealed Gatehouse, Graveyard & Horror Grounds

        private static int BuildPerimeterWallGatesAndHorrorGrounds(
            KitPrefabs k,
            Transform parent,
            List<Vector3> darkMin,
            List<Vector3> darkMax,
            List<StairSealSpec> stairSeals,
            ref int doorCount)
        {
            int c = 0;
            float y = BaseEmbedOffset;

            // Expanded compound bounds: X=[-46 .. +46] (92m wide), Z=[-44 .. +38] (82m deep) inside the flat clearing!
            const float xMin = -46f, xMax = 46f;
            const float zMin = -44f, zMax = 38f;

            // 1. Grand Front Wrought-Iron Gateway Arch centered at (0, y, zMin = -44) facing South (-Z)
            if (k.GateArchA != null)
            {
                Place(k.GateArchA, parent, new Vector3(0f, y, zMin), Quaternion.identity);
                c++;
            }
            if (k.GateDoor != null)
            {
                Place(k.GateDoor, parent, new Vector3(2.72f, y + 0.04f, zMin), Quaternion.Euler(0f, 22f, 0f));
                c++;
                doorCount++;
            }
            if (k.GateDoorDM != null)
            {
                Place(k.GateDoorDM, parent, new Vector3(-2.72f, y + 0.04f, zMin), Quaternion.Euler(0f, 168f, 0f));
                c++;
                doorCount++;
            }

            // 2. Front South Wall Left & Right Runs
            c += BuildFenceRun(k, parent, new Vector3(xMin, y, zMin), new Vector3(-5.2f, y, zMin), includeStartCol: true, includeEndCol: false, seedOffset: 1);
            c += BuildFenceRun(k, parent, new Vector3(5.2f, y, zMin), new Vector3(xMax, y, zMin), includeStartCol: false, includeEndCol: true, seedOffset: 10);

            // 3. East Wall: (xMax, zMin) -> (xMax, zMax)
            c += BuildFenceRun(k, parent, new Vector3(xMax, y, zMin), new Vector3(xMax, y, zMax), includeStartCol: false, includeEndCol: true, seedOffset: 20);

            // 4. North Rear Back Fence WITH Locked Rear Wrought-Iron Service Gate at (-8, y, zMax = +38)!
            //    Uses pure Y-axis Yaw rotation in BuildFenceRun so the North Back Fence NEVER flips upside-down!
            if (k.GateArchA != null && k.GateDoor != null)
            {
                Place(k.GateArchA, parent, new Vector3(-8f, y, zMax), Quaternion.Euler(0f, 180f, 0f));
                Place(k.GateDoor, parent, new Vector3(-5.28f, y + 0.04f, zMax), Quaternion.Euler(0f, 0f, 0f));
                Place(k.GateDoor, parent, new Vector3(-10.72f, y + 0.04f, zMax), Quaternion.Euler(0f, 180f, 0f));
                c += 3;
                doorCount += 2;

                c += BuildFenceRun(k, parent, new Vector3(xMax, y, zMax), new Vector3(-2.8f, y, zMax), includeStartCol: false, includeEndCol: false, seedOffset: 30);
                c += BuildFenceRun(k, parent, new Vector3(-13.2f, y, zMax), new Vector3(xMin, y, zMax), includeStartCol: false, includeEndCol: true, seedOffset: 37);
            }
            else
            {
                c += BuildFenceRun(k, parent, new Vector3(xMax, y, zMax), new Vector3(xMin, y, zMax), includeStartCol: false, includeEndCol: true, seedOffset: 30);
            }

            // 5. West Wall: (xMin, zMax) -> (xMin, zMin)
            c += BuildFenceRun(k, parent, new Vector3(xMin, y, zMax), new Vector3(xMin, y, zMin), includeStartCol: false, includeEndCol: false, seedOffset: 40);

            // 6. Abandoned Gatekeeper's Watch-Lodge (GuardHouse_A) WITH Sealed Wooden Door, Crossed Planks & Sealed Step Base!
            if (k.GuardHouseA != null)
            {
                Vector3 ghPos = new Vector3(-36.0f, y, -34.0f);
                Place(k.GuardHouseA, parent, ghPos, Quaternion.Euler(0f, 90f, 0f)); // Front brick porch faces East (+X) at X ~ -30.5
                c++;
                AddDarkBox(darkMin, darkMax, ghPos + new Vector3(-3.3f, -0.5f, -3.3f), ghPos + new Vector3(3.3f, 10.5f, 3.3f));

                // Seal the open brick doorway of GuardHouse_A (facing +X at ghPos + (+4.15, 0.95, 0)) + stone under-block under its wooden steps!
                if (k.V1DoorA != null)
                {
                    Place(k.V1DoorA, parent, ghPos + new Vector3(4.10f, 0.88f, -0.78f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.02f, 0.82f, 1f));
                    c++;
                    doorCount++;
                }
                if (k.WoodBoardA != null)
                {
                    Place(k.WoodBoardA, parent, ghPos + new Vector3(4.22f, 1.35f, -0.85f), Quaternion.Euler(0f, 90f, 8f), new Vector3(1.05f, 0.65f, 1f));
                    Place(k.WoodBoardA, parent, ghPos + new Vector3(4.24f, 1.95f, -0.85f), Quaternion.Euler(0f, 90f, -11f), new Vector3(1.05f, 0.55f, 1f));
                    c += 2;
                }
                // Ramped stone under-seal beneath GuardHouse_A's wooden steps so treads stay visible on top while open sides below are 100% closed!
                stairSeals.Add(new StairSealSpec
                {
                    TopCenter = ghPos + new Vector3(4.18f, 0.84f, 0f),
                    OutDir = Vector3.right,
                    RunLength = 1.15f,
                    HalfWidth = 1.12f,
                    CheekThickness = 0.18f,
                    AddEndPedestals = false
                });
            }

            // 7. Dilapidated Wooden Woodshed / Outhouse tucked in the dark North-West rear corner
            if (k.OuthouseA != null)
            {
                Place(k.OuthouseA, parent, new Vector3(-40.5f, y, 32.5f), Quaternion.Euler(0f, 142f, 0f));
                c++;
            }

            // 8. Overgrown Family Graveyard / Cemetery Plot in the shadowed West Yard (X=[-43 .. -33], Z=[+12 .. +28])!
            c += BuildFamilyGraveyard(k, parent, y);

            // 9. Abandoned Rusted Vintage Car (preserving user's exact grounded scene adjustment: 11.489, -0.63, -27.521)!
            if (k.RustyCarDM != null)
            {
                Place(k.RustyCarDM, parent, new Vector3(11.489f, -0.63f, -27.521f), Quaternion.Euler(1.5f, -28f, -2.2f));
                c++;
            }

            // 10. Leaning Wrought-Iron Courtyard Streetlight Poles along the Cobblestone Driveway (built-in curved lamp arms, no floating indoor lamps!)
            if (k.PoleB != null)
            {
                Place(k.PoleB, parent, new Vector3(-5.8f, y, -34.0f), Quaternion.Euler(2.5f, 0f, -3.2f), new Vector3(0.65f, 0.55f, 0.65f));
                Place(k.PoleB, parent, new Vector3(2.8f, y, -22.5f), Quaternion.Euler(-1.8f, 180f, 2.6f), new Vector3(0.65f, 0.55f, 0.65f));
                c += 2;
            }

            // 11. Weathered Stone Courtyard Driveway from Forest_Access_Road (Z=-58) through Front Iron Gates (Z=-44) to Grand Stairs (Z=-16.8)
            if (k.PavementMid != null)
            {
                for (float z = -56f; z <= -18f; z += 9.4f)
                {
                    GameObject p = Place(k.PavementMid, parent, new Vector3(-2f, 0f, z), Quaternion.Euler(0f, 90f, 0f), new Vector3(1f, 0.25f, 0.80f));
                    Bounds pb = CalculateLocalBoundsRelativeToRoot(p, parent.parent);
                    float t = Mathf.InverseLerp(-44f, -19f, z);
                    float targetCenterX = Mathf.Lerp(0f, -2f, Mathf.SmoothStep(0f, 1f, t));
                    p.transform.localPosition += new Vector3(targetCenterX - pb.center.x, 0.08f - pb.max.y, 0f);
                    c++;
                }
            }

            return c;
        }

        private static int BuildFamilyGraveyard(KitPrefabs k, Transform parent, float y)
        {
            int c = 0;
            Transform cem = CreateGroup(parent, "Family_Cemetery_Plot");

            // Low rusted iron cemetery railing enclosing X=[-43 .. -33.5], Z=[+12 .. +26]
            if (k.LowFenceMid != null && k.LowFenceMidDM != null)
            {
                Place(k.LowFenceMid, cem, new Vector3(-33.5f, y, 12f), Quaternion.Euler(0f, 0f, 0f), new Vector3(1.45f, 1f, 1f));
                Place(k.LowFenceMidDM, cem, new Vector3(-33.5f, y, 26f), Quaternion.Euler(0f, 0f, 0f), new Vector3(1.45f, 1f, 1f));
                Place(k.LowFenceMidDM, cem, new Vector3(-33.5f, y, 18.8f), Quaternion.Euler(0f, 90f, 0f));
                Place(k.LowFenceMid, cem, new Vector3(-33.5f, y, 25.8f), Quaternion.Euler(0f, 90f, 0f));
                c += 4;
            }

            // 11 Crooked Weathered Headstones & Stone Obelisks
            Vector3[] graveSpots =
            {
                new Vector3(-41.2f, y, 14.2f), new Vector3(-38.4f, y, 14.5f), new Vector3(-35.6f, y, 14.0f),
                new Vector3(-41.5f, y, 18.0f), new Vector3(-38.6f, y, 18.4f), new Vector3(-35.8f, y, 17.9f),
                new Vector3(-41.0f, y, 21.8f), new Vector3(-38.2f, y, 22.1f), new Vector3(-35.5f, y, 21.6f),
                new Vector3(-40.2f, y, 24.6f), new Vector3(-36.9f, y, 24.4f)
            };
            for (int i = 0; i < graveSpots.Length; i++)
            {
                GameObject gp = k.Gravestones != null && k.Gravestones.Length > 0 ? k.Gravestones[i % k.Gravestones.Length] : null;
                if (gp == null) continue;
                float tiltX = ((i * 7) % 9) - 4f;
                float tiltZ = ((i * 11) % 11) - 5f;
                float yaw = 82f + ((i * 13) % 18) - 9f; // Facing East toward the house
                Place(gp, cem, graveSpots[i], Quaternion.Euler(tiltX, yaw, tiltZ));
                c++;
            }

            // Twisted Leafless Dead Horror Trees looming inside the walled grounds!
            if (k.DeadTree != null)
            {
                Place(k.DeadTree, cem, new Vector3(-42.0f, y - 0.1f, 27.5f), Quaternion.Euler(0f, 35f, 0f), new Vector3(0.85f, 0.90f, 0.85f));
                Place(k.DeadTree, cem, new Vector3(-24.0f, y - 0.1f, -29.0f), Quaternion.Euler(0f, 145f, 0f), new Vector3(0.78f, 0.85f, 0.78f));
                Place(k.DeadTree, cem, new Vector3(34.5f, y - 0.1f, -24.0f), Quaternion.Euler(0f, 230f, 0f), new Vector3(0.90f, 0.95f, 0.90f));
                c += 3;
            }

            // Mossy boulders clustered around the graveyard & tower corners
            if (k.CobbleRocks != null && k.CobbleRocks.Length > 0)
            {
                Vector3[] rockPos =
                {
                    new Vector3(-42.2f, y - 0.15f, 12.6f),
                    new Vector3(-34.2f, y - 0.15f, 25.2f),
                    new Vector3(28.5f, y - 0.15f, -9.2f),
                    new Vector3(-25.0f, y - 0.15f, -12.8f)
                };
                for (int i = 0; i < rockPos.Length; i++)
                {
                    GameObject rp = k.CobbleRocks[i % k.CobbleRocks.Length];
                    if (rp != null)
                    {
                        Place(rp, cem, rockPos[i], Quaternion.Euler(0f, i * 77f, 0f), Vector3.one * 0.65f);
                        c++;
                    }
                }
            }

            return c;
        }

        private static int BuildFenceRun(
            KitPrefabs k,
            Transform parent,
            Vector3 start,
            Vector3 end,
            bool includeStartCol,
            bool includeEndCol,
            int seedOffset)
        {
            if (k.FenceMidB == null || k.FenceCol == null) return 0;
            int c = 0;

            Vector3 delta = end - start;
            delta.y = 0f;
            float totalLen = delta.magnitude;
            if (totalLen < 0.5f) return 0;

            int segments = Mathf.Max(1, Mathf.RoundToInt(totalLen / 6.35f));
            float segLen = totalLen / segments;
            Vector3 dir = delta.normalized;

            // CRITICAL FIX: Pure Y-axis Yaw rotation so dir=(-1,0,0) on the North Back Fence rotates 180 deg around Y (upright!)
            // instead of Quaternion.FromToRotation(right, left) flipping 180 deg around Z underground!
            float yawDeg = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
            Quaternion wallRot = Quaternion.Euler(0f, yawDeg, 0f);
            float scaleX = segLen / 6.38f;

            if (includeStartCol)
            {
                Place(k.FenceCol, parent, start, wallRot);
                c++;
            }

            for (int i = 0; i < segments; i++)
            {
                Vector3 p1 = start + dir * ((i + 1) * segLen);
                Place(k.FenceMidB, parent, p1, wallRot, new Vector3(scaleX, 1f, 1f));
                c++;

                bool placeCol = (i < segments - 1) || includeEndCol;
                if (placeCol)
                {
                    bool useDamaged = ((i + seedOffset) % 4 == 2) && k.FenceColDM != null;
                    Place(useDamaged ? k.FenceColDM : k.FenceCol, parent, p1, wallRot);
                    c++;
                }
            }

            return c;
        }

        #endregion

        #region Doors, Window Glass, Boarded Windows & Solid Under-Seals

        private static int PopulateV1Doors(List<Transform> doorWalls, GameObject doorA, Transform parent)
        {
            if (doorA == null) return 0;
            Mesh dm = GetFirstSharedMesh(doorA);
            if (dm == null) return 0;
            Bounds db = dm.bounds;

            int count = 0;
            foreach (Transform wall in doorWalls)
            {
                Mesh wm = GetFirstSharedMesh(wall.gameObject);
                if (wm == null) continue;
                Bounds wb = wm.bounds;

                float leafW = db.size.x;
                for (int side = -1; side <= 1; side += 2)
                {
                    float shiftX = side * (leafW * 0.48f);
                    Vector3 offset = new Vector3(
                        wb.center.x + shiftX - db.center.x,
                        wb.min.y - db.min.y + 0.04f,
                        wb.center.z - db.center.z);
                    Place(doorA, parent, wall.localPosition + wall.localRotation * offset, wall.localRotation);
                    count++;
                }
            }
            return count;
        }

        private static int PopulateV1WindowGlassAndBoards(
            List<Transform> windowWalls,
            GameObject glassA,
            GameObject woodBoardA,
            Transform parent,
            out int boardCount)
        {
            boardCount = 0;
            if (glassA == null) return 0;
            Mesh gm = GetFirstSharedMesh(glassA);
            if (gm == null) return 0;
            Bounds gb = gm.bounds;

            Bounds bb = new Bounds(new Vector3(-0.85f, 1.55f, -0.03f), new Vector3(1.7f, 3.1f, 0.07f));
            if (woodBoardA != null)
            {
                Mesh bm = GetFirstSharedMesh(woodBoardA);
                if (bm != null) bb = bm.bounds;
            }

            int count = 0;
            for (int i = 0; i < windowWalls.Count; i++)
            {
                Transform wall = windowWalls[i];
                Mesh wm = GetFirstSharedMesh(wall.gameObject);
                if (wm == null) continue;
                Bounds wb = wm.bounds;

                Vector3 winCenterLocal = new Vector3(
                    wb.center.x - gb.center.x,
                    wb.center.y - gb.center.y,
                    wb.center.z - gb.center.z);
                Place(glassA, parent, wall.localPosition + wall.localRotation * winCenterLocal, wall.localRotation);
                count++;

                // Nail crooked horror wooden planks across ~28% of windows (especially 1st floor & eerie tower/attic windows!)
                if (woodBoardA != null && ((i * 5 + 2) % 7 < 2))
                {
                    float tilt = ((i % 2 == 0) ? 7.5f : -9.0f);
                    // Villa1 exterior face is +Z in wall-local space (wb.max.z ~ +0.43)
                    Vector3 boardOffset = new Vector3(
                        wb.center.x - bb.center.x,
                        wb.center.y - bb.center.y - 0.15f,
                        wb.max.z + 0.04f - bb.center.z);
                    Quaternion boardRot = wall.localRotation * Quaternion.Euler(0f, 0f, tilt);
                    Place(woodBoardA, parent, wall.localPosition + wall.localRotation * boardOffset, boardRot, new Vector3(1.12f, 0.92f, 1f));
                    boardCount++;
                }
            }
            return count;
        }

        private struct StairSealSpec
        {
            public Vector3 TopCenter;
            public Vector3 OutDir;
            public float RunLength;
            public float HalfWidth;
            public float CheekThickness;
            public bool AddEndPedestals;
        }

        private struct BoxSealSpec
        {
            public Vector3 Min;
            public Vector3 Max;
        }

        /// <summary>
        /// Generates a single lightweight solid weathered-stone mesh that completely seals BOTH side cheek-walls
        /// and the open underside/back of every exterior staircase, plus solid stone plinths under the conservatory & gatehouse steps.
        /// </summary>
        private static void BuildSolidStoneSealsMesh(
            KitPrefabs k,
            Transform parent,
            List<StairSealSpec> stairs,
            List<BoxSealSpec> boxes)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(StoneSealMatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, StoneSealMatPath);
            }

            // Match weathered grey Villa2 stone color & roughness
            Texture stoneTex = null;
            if (k.V2MatSourcePrefab != null)
            {
                Renderer r = k.V2MatSourcePrefab.GetComponentInChildren<Renderer>(true);
                if (r != null && r.sharedMaterial != null)
                {
                    stoneTex = r.sharedMaterial.GetTexture("_DetailAlbedoMap");
                }
            }
            if (stoneTex != null)
            {
                mat.SetTexture("_BaseMap", stoneTex);
                mat.SetTextureScale("_BaseMap", new Vector2(0.45f, 0.45f));
            }
            mat.SetColor("_BaseColor", new Color(0.44f, 0.44f, 0.43f, 1f));
            mat.SetFloat("_Smoothness", 0.10f);
            mat.SetFloat("_Metallic", 0.0f);
            EditorUtility.SetDirty(mat);

            List<Vector3> verts = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            foreach (StairSealSpec s in stairs)
            {
                Vector3 fwd = s.OutDir.normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                float topY = s.TopCenter.y;
                const float botY = -0.70f;

                // 1. Solid sloped stone wedge directly underneath the stair treads (inset 0.08m below step treads so treads stay crisp,
                //    completely closing the open back & open side underneath Villa2_Base_Stairs_A!)
                Vector3 pTopBack = s.TopCenter - fwd * 0.35f;
                AddOrientedRampWedge(verts, normals, uvs, tris,
                    origin: pTopBack,
                    fwd: fwd,
                    right: right,
                    xMin: -s.HalfWidth,
                    xMax: s.HalfWidth,
                    zStart: 0f,
                    zEnd: s.RunLength + 0.15f,
                    yStartTop: topY - 0.18f,
                    yEndTop: 0.12f,
                    yBottom: botY);

                // 2. Left & Right Ramped Stone Cheek-Wall Parapets flanking both sides of the steps!
                for (int side = -1; side <= 1; side += 2)
                {
                    float cx0 = side < 0 ? (-s.HalfWidth - s.CheekThickness) : (s.HalfWidth - 0.06f);
                    float cx1 = side < 0 ? (-s.HalfWidth + 0.06f) : (s.HalfWidth + s.CheekThickness);

                    AddOrientedRampWedge(verts, normals, uvs, tris,
                        origin: s.TopCenter,
                        fwd: fwd,
                        right: right,
                        xMin: cx0,
                        xMax: cx1,
                        zStart: -0.25f,
                        zEnd: s.RunLength + 0.05f,
                        yStartTop: topY + 0.55f,
                        yEndTop: 0.85f,
                        yBottom: botY);

                    if (s.AddEndPedestals)
                    {
                        float pedMid = (cx0 + cx1) * 0.5f;
                        AddOrientedBox(verts, normals, uvs, tris,
                            origin: s.TopCenter,
                            fwd: fwd,
                            right: right,
                            xMin: pedMid - 0.42f,
                            xMax: pedMid + 0.42f,
                            zStart: s.RunLength - 0.35f,
                            zEnd: s.RunLength + 0.50f,
                            yMin: botY,
                            yMax: 1.48f);
                    }
                }
            }

            foreach (BoxSealSpec b in boxes)
            {
                AddOrientedBox(verts, normals, uvs, tris,
                    Vector3.zero, Vector3.forward, Vector3.right,
                    b.Min.x, b.Max.x, b.Min.z, b.Max.z, b.Min.y, b.Max.y);
            }

            Mesh meshAsset = SaveOrUpdateMeshAsset(StoneSealMeshPath, "Bungalow_StoneUnderSeals", verts, normals, tris, uvs);

            GameObject go = new GameObject("Stone_StairCheeks_And_PlinthSeals");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = meshAsset;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            MeshCollider col = go.AddComponent<MeshCollider>();
            col.sharedMesh = meshAsset;
        }

        private static void AddOrientedBox(
            List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris,
            Vector3 origin, Vector3 fwd, Vector3 right,
            float xMin, float xMax, float zStart, float zEnd, float yMin, float yMax)
        {
            AddOrientedRampWedge(verts, normals, uvs, tris, origin, fwd, right, xMin, xMax, zStart, zEnd, yMax, yMax, yMin);
        }

        private static void AddOrientedRampWedge(
            List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris,
            Vector3 origin, Vector3 fwd, Vector3 right,
            float xMin, float xMax, float zStart, float zEnd, float yStartTop, float yEndTop, float yBottom)
        {
            Vector3 Pt(float x, float y, float z) => new Vector3(origin.x, 0f, origin.z) + right * x + fwd * z + Vector3.up * y;

            Vector3 b0 = Pt(xMin, yBottom, zStart);
            Vector3 b1 = Pt(xMax, yBottom, zStart);
            Vector3 b2 = Pt(xMax, yBottom, zEnd);
            Vector3 b3 = Pt(xMin, yBottom, zEnd);

            Vector3 t0 = Pt(xMin, yStartTop, zStart);
            Vector3 t1 = Pt(xMax, yStartTop, zStart);
            Vector3 t2 = Pt(xMax, yEndTop, zEnd);
            Vector3 t3 = Pt(xMin, yEndTop, zEnd);

            AddQuad(verts, normals, uvs, tris, b0, t0, t1, b1); // Back (-fwd)
            AddQuad(verts, normals, uvs, tris, b2, t2, t3, b3); // Front (+fwd)
            AddQuad(verts, normals, uvs, tris, b3, t3, t0, b0); // Left (-right)
            AddQuad(verts, normals, uvs, tris, b1, t1, t2, b2); // Right (+right)
            AddQuad(verts, normals, uvs, tris, t0, t3, t2, t1); // Top sloped face
            AddQuad(verts, normals, uvs, tris, b3, b0, b1, b2); // Bottom cap
        }

        private static void AddQuad(
            List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris,
            Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3)
        {
            Vector3 n = Vector3.Cross(v1 - v0, v2 - v0).normalized;
            int b = verts.Count;
            verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
            normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
            float w = Vector3.Distance(v0, v3);
            float h = Vector3.Distance(v0, v1);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(0f, h));
            uvs.Add(new Vector2(w, h));
            uvs.Add(new Vector2(w, 0f));
            tris.Add(b + 0); tris.Add(b + 1); tris.Add(b + 2);
            tris.Add(b + 0); tris.Add(b + 2); tris.Add(b + 3);
        }

        private static void AddDarkBox(List<Vector3> mins, List<Vector3> maxs, Vector3 min, Vector3 max)
        {
            mins.Add(min);
            maxs.Add(max);
        }

        private static void BuildMultiWingInteriorLightBlockers(Transform blockerParent, List<Vector3> mins, List<Vector3> maxs)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(BlockerMatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, BlockerMatPath);
            }
            mat.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.025f, 1f));
            mat.SetFloat("_Smoothness", 0.02f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(mat);

            List<Vector3> verts = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<int> tris = new List<int>();

            for (int i = 0; i < mins.Count; i++)
            {
                AppendBox(verts, normals, tris, mins[i], maxs[i]);
            }

            Mesh blockerAsset = SaveOrUpdateMeshAsset(BlockerMeshPath, "Bungalow_InteriorLightBlocker", verts, normals, tris, null);

            GameObject shellGo = new GameObject("Dark_Backing_Shell");
            shellGo.transform.SetParent(blockerParent, false);
            shellGo.AddComponent<MeshFilter>().sharedMesh = blockerAsset;
            MeshRenderer mr = shellGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
        }

        private static void AppendBox(List<Vector3> verts, List<Vector3> normals, List<int> tris, Vector3 min, Vector3 max)
        {
            Vector3[] corners =
            {
                new Vector3(min.x, min.y, min.z),
                new Vector3(max.x, min.y, min.z),
                new Vector3(max.x, max.y, min.z),
                new Vector3(min.x, max.y, min.z),
                new Vector3(min.x, min.y, max.z),
                new Vector3(max.x, min.y, max.z),
                new Vector3(max.x, max.y, max.z),
                new Vector3(min.x, max.y, max.z)
            };

            int[,] faces =
            {
                { 0, 3, 2, 1 },
                { 5, 6, 7, 4 },
                { 4, 7, 3, 0 },
                { 1, 2, 6, 5 },
                { 3, 7, 6, 2 },
                { 4, 0, 1, 5 }
            };

            Vector3[] faceNormals =
            {
                Vector3.back, Vector3.forward, Vector3.left, Vector3.right, Vector3.up, Vector3.down
            };

            for (int f = 0; f < 6; f++)
            {
                int b = verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    verts.Add(corners[faces[f, k]]);
                    normals.Add(faceNormals[f]);
                }
                tris.Add(b + 0); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 0); tris.Add(b + 2); tris.Add(b + 3);
            }
        }

        private static void TrimGrassStrictlyUnderEstateFootprint(TerrainData terrainData)
        {
            int detailRes = terrainData.detailResolution;
            int protoCount = terrainData.detailPrototypes.Length;
            if (detailRes <= 0 || protoCount <= 0) return;

            float worldSizeX = terrainData.size.x;
            float worldSizeZ = terrainData.size.z;
            float cx = TargetWorldPosition.x;
            float cz = TargetWorldPosition.z;

            int[][,] layers = new int[protoCount][,];
            for (int p = 0; p < protoCount; p++)
            {
                layers[p] = terrainData.GetDetailLayer(0, 0, detailRes, detailRes, p);
            }

            for (int y = 0; y < detailRes; y++)
            {
                float wz = (y / (float)(detailRes - 1)) * worldSizeZ;
                float lz = wz - cz;
                if (lz < -60f || lz > 40f) continue;

                for (int x = 0; x < detailRes; x++)
                {
                    float wx = (x / (float)(detailRes - 1)) * worldSizeX;
                    float lx = wx - cx;

                    // Tight footprints strictly under solid foundations, stairs, gatehouse, woodshed, backyard well & stone walkway
                    bool inMainHall = lx >= -24.3f && lx <= 12.3f && lz >= -4.3f && lz <= 12.3f;
                    bool inPortico = lx >= -6.3f && lx <= 2.3f && lz >= -10.3f && lz <= -3.5f;
                    bool inFrontStairs = lx >= -5.2f && lx <= 1.2f && lz >= -17.2f && lz <= -9.8f;
                    bool inLeftTower = lx >= -24.3f && lx <= -11.7f && lz >= -12.3f && lz <= 0.3f;
                    bool inWestLoggia = lx >= -32.3f && lx <= -23.5f && lz >= -8.3f && lz <= 8.3f;
                    bool inWestStairs = lx >= -39.2f && lx <= -31.8f && lz >= 0.0f && lz <= 4.1f;
                    bool inRightTurret = lx >= 11.7f && lx <= 28.3f && lz >= -8.3f && lz <= 8.3f;
                    bool inRightFrontBay = lx >= 15.7f && lx <= 24.3f && lz >= -12.3f && lz <= -7.8f;
                    bool inEastBalconyPiers = lx >= 30.6f && lx <= 32.4f && ((lz >= -6.4f && lz <= -4.6f) || (lz >= 0.6f && lz <= 2.4f));
                    bool inRearWing = lx >= -16.3f && lx <= 0.3f && lz >= 11.7f && lz <= 28.3f;
                    bool inRearPorch = lx >= -12.3f && lx <= -3.7f && lz >= 27.7f && lz <= 32.3f;
                    bool inRearStairs = lx >= -4.2f && lx <= 3.3f && lz >= 28.0f && lz <= 32.1f;
                    bool inRearTower = lx >= 3.7f && lx <= 12.3f && lz >= 11.7f && lz <= 20.3f;
                    bool inGateHouse = lx >= -40.5f && lx <= -30.4f && lz >= -38.5f && lz <= -29.4f;
                    bool inOuthouse = lx >= -42.2f && lx <= -38.8f && lz >= 30.8f && lz <= 34.2f;
                    bool inWalkway = lx >= -4.5f && lx <= 2.5f && lz >= -58.0f && lz <= -16.5f;

                    float dxWell = lx - 14.5f;
                    float dzWell = lz - 24.5f;
                    bool inBackyardWell = (dxWell * dxWell + dzWell * dzWell) <= (2.35f * 2.35f);

                    bool shouldClear =
                        inMainHall || inPortico || inFrontStairs || inLeftTower || inWestLoggia || inWestStairs ||
                        inRightTurret || inRightFrontBay || inEastBalconyPiers || inRearWing || inRearPorch ||
                        inRearStairs || inRearTower || inGateHouse || inOuthouse || inWalkway || inBackyardWell;

                    if (shouldClear)
                    {
                        for (int p = 0; p < protoCount; p++) layers[p][y, x] = 0;
                    }
                    else if (lx >= -44.5f && lx <= 44.5f && lz >= -42.5f && lz <= 37.5f)
                    {
                        // Heal any previously cleared grass cells inside the estate yard (such as the removed GreenHouse floor!)
                        int existingSum = 0;
                        for (int p = 0; p < protoCount; p++) existingSum += layers[p][y, x];
                        if (existingSum == 0)
                        {
                            float wave = Mathf.PerlinNoise(wx * 0.035f + 2.3f, wz * 0.035f + 5.7f);
                            int totalPatches = wave > 0.55f ? 4 : 3;
                            int pA = ((x * 73 + y * 37) & 0x7fffffff) % protoCount;
                            int pB = (pA + 1) % protoCount;
                            layers[pA][y, x] = (totalPatches + 1) / 2;
                            if (totalPatches > 1) layers[pB][y, x] = totalPatches / 2;
                        }
                    }
                }
            }

            for (int p = 0; p < protoCount; p++)
            {
                terrainData.SetDetailLayer(0, 0, p, layers[p]);
            }

            EditorUtility.SetDirty(terrainData);
        }

        #endregion

        #region Helpers

        private static GameObject Load(string path)
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) Debug.LogWarning($"[Phase2BungalowBuilder] Missing expected prefab: {path}");
            return go;
        }

        private static void RemoveExistingBungalowInstances(Scene worldScene)
        {
            foreach (GameObject root in worldScene.GetRootGameObjects())
            {
                if (root != null && root.name == BungalowRootName)
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static void EnsureOutputFolders()
        {
            string[] folders =
            {
                "Assets/World",
                "Assets/World/Prefabs",
                "Assets/World/Materials",
                "Assets/World/Materials/Converted",
                "Assets/World/Meshes"
            };
            foreach (string folder in folders)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    string parent = Path.GetDirectoryName(folder)?.Replace("\\", "/");
                    string name = Path.GetFileName(folder);
                    if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
                        AssetDatabase.CreateFolder(parent, name);
                }
            }
        }

        private static Mesh SaveOrUpdateMeshAsset(
            string assetPath,
            string meshName,
            List<Vector3> verts,
            List<Vector3> normals,
            List<int> tris,
            List<Vector2> uvs)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                existing.Clear();
                existing.name = meshName;
                existing.SetVertices(verts);
                existing.SetNormals(normals);
                if (uvs != null && uvs.Count == verts.Count) existing.SetUVs(0, uvs);
                existing.SetTriangles(tris, 0);
                existing.RecalculateBounds();
                EditorUtility.SetDirty(existing);
                return existing;
            }

            Mesh created = new Mesh { name = meshName };
            created.SetVertices(verts);
            created.SetNormals(normals);
            if (uvs != null && uvs.Count == verts.Count) created.SetUVs(0, uvs);
            created.SetTriangles(tris, 0);
            created.RecalculateBounds();
            AssetDatabase.CreateAsset(created, assetPath);
            return created;
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject Place(GameObject prefab, Transform parent, Vector3 localPos, Quaternion localRot)
        {
            return Place(prefab, parent, localPos, localRot, Vector3.one);
        }

        private static GameObject Place(GameObject prefab, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            if (prefab == null) return null;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = localRot;
            inst.transform.localScale = localScale;

            StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
            }

            foreach (Renderer ren in inst.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = ren.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null) continue;
                    if (m.shader == null || m.shader.name.Contains("Error") || !m.shader.name.StartsWith("Universal Render Pipeline"))
                    {
                        mats[i] = GetOrCreateUrpBuildingMaterial(m);
                        changed = true;
                    }
                }
                if (changed) ren.sharedMaterials = mats;
            }

            foreach (LODGroup lg in inst.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] lods = lg.GetLODs();
                if (lods.Length >= 2)
                {
                    lods[0].screenRelativeTransitionHeight = 0.015f;
                    for (int i = 1; i < lods.Length; i++)
                    {
                        lods[i].screenRelativeTransitionHeight = Mathf.Max(0.003f, 0.008f / (i + 1));
                    }
                    lg.SetLODs(lods);
                }
            }

            return inst;
        }

        private static Material GetOrCreateUrpBuildingMaterial(Material src)
        {
            if (src == null) return null;
            if (UrpMatCache.TryGetValue(src.name, out Material cached) && cached != null) return cached;

            string safeName = src.name.Replace(" ", "_").Replace("/", "_");
            string outPath = $"{ConvertedMatFolder}/BLD_{safeName}_URP.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(outPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, outPath);
            }

            Texture albedo = ExtractSavedTexture(src, "_MainTex", "_BaseMap", "_Albedo");
            Texture normal = ExtractSavedTexture(src, "_BumpMap", "_NormalMap");
            Texture metallic = ExtractSavedTexture(src, "_MetallicGlossMap", "_Spc");
            Texture occlusion = ExtractSavedTexture(src, "_OcclusionMap", "_AO");

            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", Color.white);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metallic != null)
            {
                mat.SetTexture("_MetallicGlossMap", metallic);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (occlusion != null)
            {
                mat.SetTexture("_OcclusionMap", occlusion);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            mat.SetFloat("_Smoothness", 0.14f);
            mat.SetFloat("_Metallic", 0.05f);
            mat.enableInstancing = true;

            EditorUtility.SetDirty(mat);
            UrpMatCache[src.name] = mat;
            return mat;
        }

        private static Texture ExtractSavedTexture(Material m, params string[] names)
        {
            SerializedObject so = new SerializedObject(m);
            SerializedProperty envs = so.FindProperty("m_SavedProperties.m_TexEnvs");
            if (envs == null) return null;

            for (int n = 0; n < names.Length; n++)
            {
                for (int i = 0; i < envs.arraySize; i++)
                {
                    SerializedProperty entry = envs.GetArrayElementAtIndex(i);
                    if (entry.FindPropertyRelative("first").stringValue == names[n])
                    {
                        Texture tex = entry.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;
                        if (tex != null) return tex;
                    }
                }
            }
            return null;
        }

        private static Mesh GetFirstSharedMesh(GameObject go)
        {
            if (go == null) return null;
            MeshFilter mf = go.GetComponentInChildren<MeshFilter>(true);
            return mf != null ? mf.sharedMesh : null;
        }

        private static Bounds CalculateHierarchyBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static Bounds CalculateLocalBoundsRelativeToRoot(GameObject target, Transform root)
        {
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one);

            Vector3 oldPos = root.position;
            Quaternion oldRot = root.rotation;
            root.position = Vector3.zero;
            root.rotation = Quaternion.identity;

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

            root.position = oldPos;
            root.rotation = oldRot;
            return b;
        }

        #endregion
    }
}
