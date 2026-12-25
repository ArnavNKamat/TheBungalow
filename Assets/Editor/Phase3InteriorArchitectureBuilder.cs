using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheBungalow.Editor
{
    /// <summary>
    /// Converts the approved Basement (Floor 0) and Ground Floor (Floor 1) greybox floor plans into actual,
    /// playable, fully-enclosed modular 3D architecture inside Assets/Scenes/Bungalow_Interior.unity -> Bungalow_Interior_Root
    /// using the imported Flooded_Grounds Villa2 (primary) and Villa1 (secondary) prefab kits.
    ///
    /// Preserves:
    /// - Exact room positions, dimensions, corridors, 2-turn mirror loops, and doorway connections from the greybox plans.
    /// - World_Main.unity, SampleScene.unity, Bungalow_Exterior.prefab, Floor_Plans_SideBySide, and all original Flooded_Grounds assets.
    ///
    /// Architectural Features Built:
    /// - Stacked 3D Interior under Bungalow_Interior_Root at (0, 0, -120):
    ///     * 01_Basement_Architecture (Y = 0.0 .. 4.0m): Rough stone/brick Villa2_Base walls, low beamed ceilings,
    ///       Cellar Landing, Boiler/Furnace, Generator/Breaker, Workshop, Dark Holding Vault, Cold Storage/Wine Cellar,
    ///       Flooded Cistern with raised stone walkway, Tunnel A/B mirror loop, Hidden Foundation Passage, Ancient
    ///       Pre-Mansion Stone Chamber, Unlockable Shortcut Stairs, AND a Concealed Underground Backdoor Service Tunnel
    ///       rising via Villa2_Base_Stairs_A to a ground-level storm-cellar exit outside the estate.
    ///     * 02_GroundFloor_Architecture (Y = 4.2 .. 10.2m): Colonial-bungalow Villa2 interior/exterior walls, framed
    ///       walkable doorways, windows ONLY on exterior-facing rooms (zero windows on interior-only/sealed rooms),
    ///       Big Living Room at Exit 1 Front Door, Permanently Locked Side Door (boarded), Bedroom (Player Start),
    ///       Washroom, Dining Room, Old Kitchen, Pantry (with Hatch to Basement), Store Rooms, Watchtower Inner Room
    ///       (interior access only), 2-turn mirror corridors (Corridor A/B/C), Villa2_IntStairs_B rising to Floor 2,
    ///       and clean floor cutouts aligning with Basement stairs & shortcut stairwell.
    /// - Zero furniture, clutter, enemies, puzzles, or gameplay scripts (strictly architecture only).
    /// </summary>
    public static class Phase3InteriorArchitectureBuilder
    {
        private const string InteriorScenePath = "Assets/Scenes/Bungalow_Interior.unity";
        private const string WorldScenePath    = "Assets/Scenes/World_Main.unity";
        // Generous 100m+ separation from Bungalow_Exterior (Z=-80..+80) and Floor_Plans_SideBySide (X=+95..+415) so ZERO overlap occurs!
        private static readonly Vector3 InteriorRootPosition = new Vector3(0f, 0f, -220f);

        private const float BasementY = 0.0f;
        private const float BasementH = 4.0f;      // Low oppressive pre-mansion basement height (matches Villa2_Base_Mid_B)
        private const float GroundY   = 4.2f;      // Directly stacked above Basement ceiling
        private const float GroundH   = 6.0f;      // Colonial bungalow ground floor height (matches Villa2_Wall_Int_A/B)

        private class ArchKit
        {
            // Villa2 Primary Kit
            public GameObject V2WallIntSolid;   // Villa2_Wall_Int_A (4 x 5.97 x 0.60)
            public GameObject V2WallIntDoor;    // Villa2_Wall_Int_B (4 x 5.97 x 0.65)
            public GameObject V2WallExtWin;     // Villa2_Wall_Mid_A (4 x 6.00 x 0.87)
            public GameObject V2WallExtDoor;    // Villa2_Wall_Mid_D (4 x 6.00 x 0.65)
            public GameObject V2WallExtSolid;   // Villa2_Wall_Mid_E (4 x 6.00 x 0.60)
            public GameObject V2BaseStoneA;     // Villa2_Base_Mid_A (4 x 4.00 x 0.79)
            public GameObject V2BaseStoneB;     // Villa2_Base_Mid_B (4 x 4.00 x 0.70)
            public GameObject V2BaseStairs;     // Villa2_Base_Stairs_A (6.78 x 4.00 x 2.71)
            public GameObject V2FloorTile;      // Villa2_Floor_Mid_A (4 x 0.31 x 4, min Z=-4..0)
            public GameObject V2IntStairsB;     // Villa2_IntStairs_B (4.23 x 6.03 x 8.33)
            public GameObject V2DoorA;          // Villa2_Door_A (1.00 x 4.48 x 0.21)
            public GameObject V2BeamA;          // Villa2_Deco_Beam_A (0.60 x 0.20 x 4.00)
            public GameObject V2WinGlass;       // Villa2_Deco_WindowGlass_A

            // Villa1 Secondary Compatible Accents
            public GameObject V1WallIntSolid;   // Villa1_Wall_Int_A (4 x 7.00 x 0.40)
            public GameObject V1WallIntDoor;    // Villa1_Wall_Int_B (4 x 7.01 x 0.82)
            public GameObject V1FloorTile;      // Villa1_Floor_Mid_A (4 x 0.21 x 4, min Z=0..4)
            public GameObject V1DoorA;          // Villa1_Door_A (1.61 x 4.06 x 0.30)

            // Structures1 Boards & Rocks (for Boarded Windows & Basement Cave Exit Mouth)
            public GameObject WoodBoardA;       // Struct_WoodBoard_A
            public GameObject[] CaveRocks;      // URP-converted Rock_CobbleRock_A..F

            // Real Vintage Horror Furniture from Flooded_Grounds/Prefabs/Props (already URP Lit!)
            public GameObject BedA, BedB;
            public GameObject SofaA, ChairA, ChairB;
            public GameObject LargeTableA, SmallTableA, SmallTableB;
            public GameObject CabinetA, CabinetB, ClockA;
            public GameObject LampA, LampB, LampC, LampD, LampE;
            public GameObject PaintingA, PaintingB, PaintingC, PaintingD;
            public GameObject RugA, RugB, RugC, RugD;
            public GameObject PulpitA, ChurchBenchA, ChurchBenchDM, VaseA, VaseB;
        }

        private struct RectZone
        {
            public float X0, X1, Z0, Z1;
            public RectZone(float x0, float x1, float z0, float z1)
            {
                X0 = x0; X1 = x1; Z0 = z0; Z1 = z1;
            }
        }

        [MenuItem("TheBungalow/Phase 3/Build Real Modular Architecture (Basement + Ground Floor)")]
        public static void BuildMenu()
        {
            BuildArchitecture();
        }

        [MenuItem("TheBungalow/Phase 3/Add Basement Escape Cave Mouth in World_Main")]
        public static void AddCaveToWorldMainMenu()
        {
            PlaceForestCaveMouthInWorldMain();
        }

        public static void BuildBatch()
        {
            BuildArchitecture();
            PlaceForestCaveMouthInWorldMain();
        }

        public static void BuildArchitecture()
        {
            if (!File.Exists(InteriorScenePath))
            {
                Debug.LogError($"[Phase3InteriorArchitectureBuilder] '{InteriorScenePath}' not found.");
                return;
            }

            ArchKit kit = LoadKit();
            if (kit.V2WallIntSolid == null || kit.V2WallIntDoor == null || kit.V2FloorTile == null || kit.V2BaseStoneB == null)
            {
                Debug.LogError("[Phase3InteriorArchitectureBuilder] Required Villa2 prefabs missing in Flooded_Grounds.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(InteriorScenePath, OpenSceneMode.Single);

            // Locate or create Bungalow_Interior_Root (repeatable, zero duplicates)
            GameObject root = FindRootByName(scene, "Bungalow_Interior_Root");
            if (root == null)
            {
                root = new GameObject("Bungalow_Interior_Root");
                SceneManager.MoveGameObjectToScene(root, scene);
            }
            root.transform.position = InteriorRootPosition;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            // Cleanly rebuild Basement & Ground Floor architecture groups without touching future upper floor groups
            DestroyChildIfExists(root.transform, "01_Basement_Architecture");
            DestroyChildIfExists(root.transform, "02_GroundFloor_Architecture");

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Material matWater = GetOrCreateWaterMat("Assets/World/Materials/Mat_Base_DeepCisternWater.mat", urpLit);

            int basePieces = BuildBasementArchitecture(root.transform, kit, matWater);
            int groundPieces = BuildGroundFloorArchitecture(root.transform, kit);
            DestroyChildIfExists(root.transform, "03_Interior_Furniture");
            int furnPieces = BuildInteriorFurniture(root.transform, kit);

            // Add subtle eerie interior preview lights so Unity Scene View & Game View aren't pitch black
            DestroyChildIfExists(root.transform, "00_Architecture_PreviewLights");
            BuildPreviewInteriorLights(root.transform);

            // Frame Preview Camera on the stacked real interior architecture
            GameObject camGo = FindRootByName(scene, "Preview Camera");
            if (camGo != null)
            {
                camGo.transform.position = InteriorRootPosition + new Vector3(0f, 52f, -68f);
                camGo.transform.LookAt(InteriorRootPosition + new Vector3(0f, 6f, 12f));
            }

            AssetDatabase.SaveAssets();
            // Also add ajar wooden door & brief eerie interior to Outhouse_A on Bungalow_Exterior inside Bungalow_Interior.unity
            EnhanceOuthouseInActiveScene(scene, kit);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"[Phase3InteriorArchitectureBuilder] Built modular Villa2/Villa1 architecture in '{InteriorScenePath}': Basement={basePieces} pieces (124m cave-mouth exit tunnel connecting to estate side + deep flooded cistern), GroundFloor={groundPieces} pieces (boarded windows), Furniture={furnPieces} pieces.");
        }

        /// <summary>
        /// Places a realistic rocky forest cave mouth (Basement_Escape_Cave_Mouth) on the far side of Forest_Access_Road
        /// inside Assets/Scenes/World_Main.unity (tucked into the wooded hillside at X=206, Z=595 facing East toward the road),
        /// representing where the Basement's flat underground escape tunnel emerges outside the estate!
        /// Keeps all other World_Main objects untouched.
        /// </summary>
        public static void PlaceForestCaveMouthInWorldMain()
        {
            if (!File.Exists(WorldScenePath))
            {
                Debug.LogError($"[Phase3InteriorArchitectureBuilder] '{WorldScenePath}' not found.");
                return;
            }

            ArchKit k = LoadKit();
            Scene worldScene = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Single);
            Terrain terrain = UnityEngine.Object.FindAnyObjectByType<Terrain>();
            if (terrain == null || terrain.terrainData == null)
            {
                Debug.LogError("[Phase3InteriorArchitectureBuilder] Terrain not found in World_Main.unity.");
                return;
            }

            // Repeatable: replace any previous Basement_Escape_Cave_Mouth cleanly
            GameObject oldCave = FindRootByName(worldScene, "Basement_Escape_Cave_Mouth");
            if (oldCave != null) UnityEngine.Object.DestroyImmediate(oldCave);

            // Positioned on the opposite (West) wooded hillside across Forest_Access_Road (~26m West of road at Z=595), facing East (+X)
            float cx = 204f;
            float cz = 595f;
            float cy = terrain.SampleHeight(new Vector3(cx, 0f, cz)) + terrain.transform.position.y;

            GameObject caveRoot = new GameObject("Basement_Escape_Cave_Mouth");
            SceneManager.MoveGameObjectToScene(caveRoot, worldScene);
            caveRoot.transform.position = new Vector3(cx, cy - 0.15f, cz);
            caveRoot.transform.rotation = Quaternion.Euler(0f, 82f, 0f); // Mouth opens East toward Forest_Access_Road & trees

            // Recessed dark stone tunnel throat extending 10m back into the hillside (local Z = -10..0)
            if (k.V2BaseStoneB != null)
            {
                PlaceModularWall(caveRoot.transform, "CaveThroat_W", new Vector3(-2.2f, 0f, -10f), new Vector3(-2.2f, 0f, 0f), k.V2BaseStoneB, k.V2WallIntDoor, 3.8f, null);
                PlaceModularWall(caveRoot.transform, "CaveThroat_E", new Vector3( 2.2f, 0f, -10f), new Vector3( 2.2f, 0f, 0f), k.V2BaseStoneB, k.V2WallIntDoor, 3.8f, null);
            }
            if (k.V2FloorTile != null)
            {
                TileFloorPlane(caveRoot.transform, k.V2FloorTile, new RectZone(-2.2f, 2.2f, -10f, 1.5f), 0.05f, null);
                TileFloorPlane(caveRoot.transform, k.V2FloorTile, new RectZone(-2.2f, 2.2f, -10f, 0.5f), 3.9f, null);
            }

            // Pitch-dark cave interior depth blocker at back of throat (Z = -9.5) so it looks deep & mysterious from outside
            Material darkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/World/Materials/Mat_InteriorLightBlocker.mat");
            GameObject backSeal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backSeal.name = "Cave_DeepShadowSeal";
            backSeal.transform.SetParent(caveRoot.transform, false);
            backSeal.transform.localPosition = new Vector3(0f, 2.0f, -9.6f);
            backSeal.transform.localScale = new Vector3(4.6f, 4.2f, 0.5f);
            if (darkMat != null) backSeal.GetComponent<MeshRenderer>().sharedMaterial = darkMat;

            // Jagged mossy rock boulders framing a natural woodland cave arch (URP Rock_CobbleRock_A..F)
            if (k.CaveRocks != null && k.CaveRocks.Length > 0)
            {
                System.Random rng = new System.Random(9941);
                for (float z = -8.5f; z <= 1.2f; z += 2.2f)
                {
                    PlaceScaledPrefab(k.CaveRocks[rng.Next(k.CaveRocks.Length)], caveRoot.transform, $"CaveBoulder_L_{z:F0}",
                        new Vector3(-3.0f, 1.4f, z), Quaternion.Euler(rng.Next(-14, 14), rng.Next(0, 360), rng.Next(-14, 14)),
                        new Vector3(2.2f, 2.8f, 2.2f));
                    PlaceScaledPrefab(k.CaveRocks[rng.Next(k.CaveRocks.Length)], caveRoot.transform, $"CaveBoulder_R_{z:F0}",
                        new Vector3( 3.0f, 1.4f, z), Quaternion.Euler(rng.Next(-14, 14), rng.Next(0, 360), rng.Next(-14, 14)),
                        new Vector3(2.2f, 2.8f, 2.2f));
                    PlaceScaledPrefab(k.CaveRocks[rng.Next(k.CaveRocks.Length)], caveRoot.transform, $"CaveBoulder_Top_{z:F0}",
                        new Vector3( 0.0f, 4.1f, z), Quaternion.Euler(rng.Next(-10, 10), rng.Next(0, 360), rng.Next(-10, 10)),
                        new Vector3(3.8f, 1.8f, 2.5f));
                }
                // Extra mound boulders blending the back of the cave smoothly into the hillside
                PlaceScaledPrefab(k.CaveRocks[0], caveRoot.transform, "CaveHillMound_Back",
                    new Vector3(0f, 2.4f, -10.5f), Quaternion.Euler(0f, 35f, 0f), new Vector3(4.8f, 3.6f, 3.0f));
            }

            // Also add ajar wooden door & brief eerie interior to Outhouse_A inside World_Main.unity
            EnhanceOuthouseInActiveScene(worldScene, k);

            EditorSceneManager.MarkSceneDirty(worldScene);
            EditorSceneManager.SaveScene(worldScene);
            Debug.Log($"[Phase3InteriorArchitectureBuilder] Placed 'Basement_Escape_Cave_Mouth' in '{WorldScenePath}' at ({cx}, {cy:F1}, {cz}) on the opposite side of Forest_Access_Road and added Outhouse door & interior.");
        }

        /// <summary>
        /// Finds Outhouse_A inside Bungalow_Exterior in the active scene and adds a slightly ajar wooden door
        /// plus a brief eerie interior (wooden floor, bench/stool, old lantern, and ceramic jug).
        /// Repeatable: replaces any existing Outhouse_Door_And_Interior cleanly.
        /// </summary>
        private static void EnhanceOuthouseInActiveScene(Scene scene, ArchKit k)
        {
            GameObject bungalow = FindRootByName(scene, "Bungalow_Exterior");
            if (bungalow == null) return;

            Transform outhouse = null;
            foreach (Transform t in bungalow.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("Outhouse_A"))
                {
                    outhouse = t;
                    break;
                }
            }
            if (outhouse == null) return;

            Transform oldEnh = outhouse.Find("Outhouse_Door_And_Interior");
            if (oldEnh != null) UnityEngine.Object.DestroyImmediate(oldEnh.gameObject);

            GameObject enh = new GameObject("Outhouse_Door_And_Interior");
            enh.transform.SetParent(outhouse, false);

            // Slightly ajar wooden door fitted to Outhouse_A doorway (local front face ~Z=+1.15)
            if (k.V1DoorA != null)
            {
                PlaceScaledPrefab(k.V1DoorA, enh.transform, "Outhouse_WoodenDoor",
                    new Vector3(0.52f, 0.05f, 1.12f), Quaternion.Euler(0f, 24f, 0f), new Vector3(0.66f, 0.56f, 0.85f));
            }
            // Brief interior: wooden floor slab + old wooden stool + dim lantern + small table/shelf
            if (k.V2FloorTile != null)
            {
                PlaceScaledPrefab(k.V2FloorTile, enh.transform, "Outhouse_InteriorFloor",
                    new Vector3(-1.05f, 0.08f, 1.05f), Quaternion.identity, new Vector3(0.52f, 0.5f, 0.52f));
            }
            if (k.ChairB != null)
            {
                PlaceScaledPrefab(k.ChairB, enh.transform, "Outhouse_OldStool",
                    new Vector3(0.0f, 0.08f, -0.35f), Quaternion.Euler(0f, 12f, 0f), new Vector3(0.85f, 0.85f, 0.85f));
            }
            if (k.LampE != null)
            {
                PlaceScaledPrefab(k.LampE, enh.transform, "Outhouse_Lantern",
                    new Vector3(-0.55f, 0.08f, -0.55f), Quaternion.identity, Vector3.one);
            }
            if (k.VaseA != null)
            {
                PlaceScaledPrefab(k.VaseA, enh.transform, "Outhouse_Jug",
                    new Vector3(0.55f, 0.08f, -0.60f), Quaternion.identity, new Vector3(0.8f, 0.8f, 0.8f));
            }
        }

        #region 1. BASEMENT ARCHITECTURE (Y = 0.0 .. 4.0m)

        private static int BuildBasementArchitecture(Transform parent, ArchKit k, Material matWater)
        {
            int count = 0;
            Transform root = CreateGroup(parent, "01_Basement_Architecture");
            root.localPosition = new Vector3(0f, BasementY, 0f);

            Transform grpWalls   = CreateGroup(root, "Walls_And_Doorways");
            Transform grpFloors  = CreateGroup(root, "Floors");
            Transform grpCeil    = CreateGroup(root, "Ceilings");
            Transform grpStairs  = CreateGroup(root, "Stairs_And_Beams");
            Transform grpExitTun = CreateGroup(root, "Concealed_Underground_CaveExit_Tunnel");

            // Exact Basement room/tunnel floor zones (note: Flooded Cistern X=+12..+28, Z=+10..+26 is sunk to Y=-1.8m!)
            RectZone[] baseDryFloorZones =
            {
                new RectZone(-14f,  12f, -10f,  26f), // Core: Tunnel A + Landing/Boiler/Gen + Tunnel B + Cross Tunnels
                new RectZone(-28f, -14f,  -4f,  26f), // West Wing: Workshop + Dark Holding Vault
                new RectZone( 12f,  28f,  -4f,  10f), // East Wing (Dry): Cold Storage / Wine Cellar
                new RectZone(-16f, -11f,  26f,  33f), // Unlockable Shortcut Stairwell
                new RectZone(-10f,  -2f,  26f,  34f), // Rear Back Exit Approach Tunnel
                new RectZone( 17f,  21f, -11f,  -4f), // Hidden Foundation Passage (behind Cold Storage)
                new RectZone( 14f,  28f, -21f, -11f)  // Ancient Pre-Mansion Stone Chamber / Shrine
            };
            RectZone cisternZone = new RectZone(12f, 28f, 10f, 26f);

            // Exact 4m x 4m grid-aligned stairwell & hatch cutouts (0.00m gap!)
            // Note: Base/Ground core tiles start at X=-15 (-15,-11,-7,-3,+1,+5,+9) and Z=-6 (-6,-2,+2,+6,+10...)
            RectZone[] ceilingCutouts =
            {
                new RectZone( -7.0f,  -3.0f, -2.0f,  6.0f), // Exact 4x8m Main Cellar Stairs Up to Big Living Room
                new RectZone(-15.0f, -11.0f, 28.0f, 34.0f), // Exact 4x6m Unlockable Shortcut Stairs Up to Rear Gallery
                new RectZone( 18.0f,  20.0f,  3.0f,  5.0f)  // Pantry Hatch from Ground Floor
            };

            // 1. Modular Floors & Ceilings (Villa2_Floor_Mid_A tiled across all dry zones + ceiling over cistern)
            foreach (RectZone z in baseDryFloorZones)
            {
                count += TileFloorPlane(grpFloors, k.V2FloorTile, z, 0.0f, null);
                count += TileFloorPlane(grpCeil,   k.V2FloorTile, z, BasementH + 0.20f, ceilingCutouts);
            }
            count += TileFloorPlane(grpCeil, k.V2FloorTile, cisternZone, BasementH + 0.20f, null);

            // DEEP FLOODED CISTERN BASIN (Y = -1.8m floor, deep murky water up to Y = +0.25m -> ~2.05m deep!)
            const float cisternFloorY = -1.8f;
            count += TileFloorPlane(grpFloors, k.V2FloorTile, cisternZone, cisternFloorY, null);
            // Line all 4 sunken basin walls from Y=-1.8m up to Y=+0.2m so there are zero void gaps underwater
            count += PlaceModularWall(grpFloors, "CisternBasin_W", new Vector3(12f, cisternFloorY, 10f), new Vector3(12f, cisternFloorY, 26f), k.V2BaseStoneB, k.V2WallIntDoor, 2.0f, null);
            count += PlaceModularWall(grpFloors, "CisternBasin_E", new Vector3(28f, cisternFloorY, 10f), new Vector3(28f, cisternFloorY, 26f), k.V2BaseStoneB, k.V2WallIntDoor, 2.0f, null);
            count += PlaceModularWall(grpFloors, "CisternBasin_S", new Vector3(12f, cisternFloorY, 10f), new Vector3(28f, cisternFloorY, 10f), k.V2BaseStoneB, k.V2WallIntDoor, 2.0f, null);
            count += PlaceModularWall(grpFloors, "CisternBasin_N", new Vector3(12f, cisternFloorY, 26f), new Vector3(28f, cisternFloorY, 26f), k.V2BaseStoneB, k.V2WallIntDoor, 2.0f, null);

            // Deep translucent murky water volume (Y = -1.75m .. +0.22m -> ~2.0m deep!)
            GameObject water = GameObject.CreatePrimitive(PrimitiveType.Cube);
            water.name = "Cistern_DeepFloodWater";
            water.transform.SetParent(grpFloors, false);
            water.transform.localPosition = new Vector3(20f, -0.76f, 18f);
            water.transform.localScale = new Vector3(15.6f, 1.96f, 15.6f);
            water.GetComponent<MeshRenderer>().sharedMaterial = matWater;
            UnityEngine.Object.DestroyImmediate(water.GetComponent<Collider>());
            count++;

            // Real textured narrow walkway across the deep water (built from Villa2_Floor_Mid_A slabs on stone rock piers!)
            for (float wx = 12.2f; wx < 27.6f; wx += 3.8f)
            {
                float segW = Mathf.Min(3.8f, 27.8f - wx);
                PlaceScaledPrefab(k.V2FloorTile, grpFloors, $"Cistern_Walkway_{wx:F0}",
                    new Vector3(wx, 0.34f, 19.0f), Quaternion.identity, new Vector3(segW / 4.0f, 1.15f, 0.48f));
                count++;
                if (k.CaveRocks != null && k.CaveRocks.Length > 0)
                {
                    GameObject pierRock = k.CaveRocks[Mathf.Abs((int)wx) % k.CaveRocks.Length];
                    PlaceScaledPrefab(pierRock, grpFloors, $"Cistern_Pier_{wx:F0}",
                        new Vector3(wx + segW * 0.5f, -0.8f, 18.0f), Quaternion.Euler(0f, wx * 37f, 0f), new Vector3(1.1f, 2.2f, 1.1f));
                    count++;
                }
            }

            // 2. Basement Outer Foundation Walls (Villa2_Base_Mid_B — 4.0m tall rough stone/brick!)
            count += PlaceModularWall(grpWalls, "BaseExt_South",     new Vector3(-14f, 0f, -10f), new Vector3( 12f, 0f, -10f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseExt_SW_Step",   new Vector3(-14f, 0f, -10f), new Vector3(-14f, 0f,  -4f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseExt_SE_Step",   new Vector3( 12f, 0f, -10f), new Vector3( 12f, 0f,  -4f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseExt_WestSouth", new Vector3(-28f, 0f,  -4f), new Vector3(-14f, 0f,  -4f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseExt_West",      new Vector3(-28f, 0f,  -4f), new Vector3(-28f, 0f,  26f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseExt_WestNorth", new Vector3(-28f, 0f,  26f), new Vector3(-16f, 0f,  26f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);

            // Unlockable Shortcut Stairwell outer walls
            count += PlaceModularWall(grpWalls, "BaseExt_ShortW",    new Vector3(-16f, 0f,  26f), new Vector3(-16f, 0f,  33f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseExt_ShortN",    new Vector3(-16f, 0f,  33f), new Vector3(-11f, 0f,  33f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseExt_ShortE",    new Vector3(-11f, 0f,  26f), new Vector3(-11f, 0f,  33f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseExt_ShortGap",  new Vector3(-11f, 0f,  26f), new Vector3(-10f, 0f,  26f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);

            // Back Exit Approach Hall walls (with doorway at North end X=-6, Z=+34 opening into Concealed Underground Service Tunnel!)
            count += PlaceModularWall(grpWalls, "BaseExt_BackW",     new Vector3(-10f, 0f,  26f), new Vector3(-10f, 0f,  34f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseExt_BackE",     new Vector3( -2f, 0f,  26f), new Vector3( -2f, 0f,  34f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseExt_BackExitPortal", new Vector3(-10f, 0f, 34f), new Vector3(-2f, 0f, 34f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, new[] { 4.0f });

            // East Wing outer walls + Hidden Doorway behind Cold Storage (X=+19, Z=-4 -> dist 7.0)
            count += PlaceModularWall(grpWalls, "BaseExt_NorthEast", new Vector3( -2f, 0f,  26f), new Vector3( 28f, 0f,  26f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseExt_East",      new Vector3( 28f, 0f,  -4f), new Vector3( 28f, 0f,  26f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseExt_ColdHiddenDoor", new Vector3(12f, 0f, -4f), new Vector3(28f, 0f, -4f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, new[] { 7.0f });

            // Hidden Foundation Passage + Ancient Pre-Mansion Stone Chamber (Villa1 secondary dark walls for older era feel!)
            GameObject ancientSolid = k.V1WallIntSolid != null ? k.V1WallIntSolid : k.V2BaseStoneB;
            GameObject ancientDoor  = k.V1WallIntDoor  != null ? k.V1WallIntDoor  : k.V2WallIntDoor;
            count += PlaceModularWall(grpWalls, "Ancient_PassW",     new Vector3(17f, 0f, -11f), new Vector3(17f, 0f,  -4f), ancientSolid, ancientDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "Ancient_PassE",     new Vector3(21f, 0f, -11f), new Vector3(21f, 0f,  -4f), ancientSolid, ancientDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "Ancient_ShrineN",   new Vector3(14f, 0f, -11f), new Vector3(28f, 0f, -11f), ancientSolid, ancientDoor, BasementH, new[] { 5.0f });
            count += PlaceModularWall(grpWalls, "Ancient_ShrineW",   new Vector3(14f, 0f, -21f), new Vector3(14f, 0f, -11f), ancientSolid, ancientDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "Ancient_ShrineE",   new Vector3(28f, 0f, -21f), new Vector3(28f, 0f, -11f), ancientSolid, ancientDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "Ancient_ShrineS",   new Vector3(14f, 0f, -21f), new Vector3(28f, 0f, -21f), ancientSolid, ancientDoor, BasementH, null);

            // 3. Basement Interior Tunnel & Room Partition Walls
            //    - Uses ONLY Villa2_Base_Mid_B (100% solid stone/brick, ZERO windows anywhere in the Basement!)
            //    - Reduced door count so rooms feel claustrophobic, eerie, and scary (most rooms have 1 entrance only)
            count += PlaceModularWall(grpWalls, "BaseInt_TunA_W",    new Vector3(-14f, 0f,  -4f), new Vector3(-14f, 0f,  26f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, new[] { 8.0f, 23.0f });
            count += PlaceModularWall(grpWalls, "BaseInt_TunA_E",    new Vector3(-11f, 0f,  -7f), new Vector3(-11f, 0f,  23f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, new[] { 8.5f, 22.5f });
            count += PlaceModularWall(grpWalls, "BaseInt_WorkVault", new Vector3(-28f, 0f,  12f), new Vector3(-14f, 0f,  12f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseInt_SouthCross",new Vector3(-11f, 0f,  -7f), new Vector3(  9f, 0f,  -7f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            // Solid wall between Cellar Landing & Boiler/Generator (forces eerie travel through Tunnel A or Tunnel B!)
            count += PlaceModularWall(grpWalls, "BaseInt_LandNorth", new Vector3(-11f, 0f,   8f), new Vector3(  9f, 0f,   8f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            // Single internal doorway connecting Boiler <-> Generator
            count += PlaceModularWall(grpWalls, "BaseInt_BoilGen",   new Vector3(  0f, 0f,   8f), new Vector3(  0f, 0f,  23f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, new[] { 7.5f });
            // Solid wall along North Cross (no extra doors into Boiler/Generator from North Cross!)
            count += PlaceModularWall(grpWalls, "BaseInt_NorthCross",new Vector3(-11f, 0f,  23f), new Vector3(  9f, 0f,  23f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(grpWalls, "BaseInt_ToShort",   new Vector3(-16f, 0f,  26f), new Vector3(-11f, 0f,  26f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, new[] { 2.5f });
            count += PlaceModularWall(grpWalls, "BaseInt_ToBackExit",new Vector3(-10f, 0f,  26f), new Vector3( -2f, 0f,  26f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, new[] { 4.0f });
            count += PlaceModularWall(grpWalls, "BaseInt_TunB_W",    new Vector3(  9f, 0f,  -7f), new Vector3(  9f, 0f,  23f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, new[] { 8.5f, 22.5f });
            count += PlaceModularWall(grpWalls, "BaseInt_TunB_E",    new Vector3( 12f, 0f,  -4f), new Vector3( 12f, 0f,  26f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, new[] { 7.0f, 22.0f });
            // Solid wall between Cold Storage & Flooded Cistern (keeps Flooded Cistern an eerie dead-end chamber!)
            count += PlaceModularWall(grpWalls, "BaseInt_ColdCist",  new Vector3( 12f, 0f,  10f), new Vector3( 28f, 0f,  10f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);

            // 4. Precision Grid-Aligned Modular Basement Stairs (0.00m gap on all 4 edges of the floor cutouts!)
            if (k.V2BaseStairs != null)
            {
                // Villa2_Base_Stairs_A: at Yaw=+90, X spans [pos.x - 0.20*sz .. pos.x + 2.51*sz], Z spans [pos.z - 6.72*sx .. pos.z + 0.06*sx]
                // Main Cellar Stairs -> exact X=[-7.0..-3.0] (4.0m), Z=[-2.0..+6.0] (8.0m), rising South->North flush to Y=4.2!
                PlaceScaledPrefab(k.V2BaseStairs, grpStairs, "Stairs_Basement_To_Ground",
                    new Vector3(-6.70f, 0f, 5.93f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.18f, 1.05f, 1.46f));

                // Unlockable Shortcut Stairs -> exact X=[-15.0..-11.0] (4.0m), Z=[+28.0..+34.0] (6.0m), leaving 2m landing at Z=26..28!
                PlaceScaledPrefab(k.V2BaseStairs, grpStairs, "Stairs_Unlockable_Shortcut",
                    new Vector3(-14.70f, 0f, 33.94f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.88f, 1.05f, 1.46f));
                count += 2;
            }

            // Properly centered old timber ceiling beams spanning full 3.0m width of Tunnel A & Tunnel B
            // (Villa2_Deco_Beam_A spans local Z=[0..-4], so at Yaw=90 it spans local X=[0..-4] -> place at East wall of tunnel!)
            if (k.V2BeamA != null)
            {
                for (float z = -4f; z <= 22f; z += 6.5f)
                {
                    PlaceScaledPrefab(k.V2BeamA, grpStairs, $"Beam_TunA_{z:F0}", new Vector3(-11.0f, BasementH - 0.14f, z), Quaternion.Euler(0f, 90f, 0f), new Vector3(1f, 1.4f, 0.78f));
                    PlaceScaledPrefab(k.V2BeamA, grpStairs, $"Beam_TunB_{z:F0}", new Vector3( 12.0f, BasementH - 0.14f, z), Quaternion.Euler(0f, 90f, 0f), new Vector3(1f, 1.4f, 0.78f));
                    count += 2;
                }
            }

            // 5. CONCEALED UNDERGROUND BACKDOOR SERVICE EXIT TUNNEL (Resolves solid-wall dead-end architecturally!)
            //    Runs North from Basement Back Exit Portal (X=-6, Z=+34) -> 8m damp underground stone tunnel (Z=+34..+42)
            //    -> Villa2_Base_Stairs_A rising 4.2m to Ground Level (Z=+42..+49) -> Storm-Cellar Exterior Exit Alcove (Z=+49..+54)!
            count += BuildConcealedUndergroundExitTunnel(grpExitTun, k);

            return count;
        }

        /// <summary>
        /// Flat Basement-level (Y = 0.0m) concealed underground escape tunnel extending all the way North (local Z=+34..+158,
        /// reaching World Z=-62 right outside the estate grounds of Bungalow_Exterior!) and transitioning into a jagged
        /// rocky forest cave mouth so the tunnel physically connects the interior basement to the exterior side!
        /// </summary>
        private static int BuildConcealedUndergroundExitTunnel(Transform parent, ArchKit k)
        {
            int count = 0;

            // 1. Long straight Basement-level subterranean stone tunnel (X = [-8..-4], Z = [+34..+144], Y = 0.0m flat!)
            count += TileFloorPlane(parent, k.V2FloorTile, new RectZone(-8f, -4f, 34f, 158f), 0.0f, null);
            count += TileFloorPlane(parent, k.V2FloorTile, new RectZone(-8f, -4f, 34f, 146f), BasementH + 0.15f, null);

            count += PlaceModularWall(parent, "ExitTun_StoneW", new Vector3(-8f, 0f, 34f), new Vector3(-8f, 0f, 144f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);
            count += PlaceModularWall(parent, "ExitTun_StoneE", new Vector3(-4f, 0f, 34f), new Vector3(-4f, 0f, 144f), k.V2BaseStoneB, k.V2WallIntDoor, BasementH, null);

            // Full-width old timber ceiling beams bracing the long underground tunnel every 6m
            if (k.V2BeamA != null)
            {
                for (float z = 36f; z <= 142f; z += 6.0f)
                {
                    PlaceScaledPrefab(k.V2BeamA, parent, $"ExitTun_Beam_{z:F0}", new Vector3(-4.0f, BasementH - 0.14f, z), Quaternion.Euler(0f, 90f, 0f), new Vector3(1f, 1.35f, 1.0f));
                    count++;
                }
            }

            // 2. Natural Rocky Cave Tunnel & Forest Cave Mouth (Z = +144..+158 -> World Z=-76..-62 right at the estate side!)
            if (k.CaveRocks != null && k.CaveRocks.Length > 0)
            {
                System.Random rng = new System.Random(7731);
                for (float z = 144f; z <= 157.5f; z += 2.6f)
                {
                    GameObject rockW = k.CaveRocks[rng.Next(k.CaveRocks.Length)];
                    GameObject rockE = k.CaveRocks[rng.Next(k.CaveRocks.Length)];
                    GameObject rockTop = k.CaveRocks[rng.Next(k.CaveRocks.Length)];

                    PlaceScaledPrefab(rockW, parent, $"CaveWall_W_{z:F0}",
                        new Vector3(-8.4f, 1.5f, z), Quaternion.Euler(rng.Next(-12, 12), rng.Next(0, 360), rng.Next(-12, 12)),
                        new Vector3(1.8f, 2.5f, 1.9f));
                    PlaceScaledPrefab(rockE, parent, $"CaveWall_E_{z:F0}",
                        new Vector3(-3.6f, 1.5f, z), Quaternion.Euler(rng.Next(-12, 12), rng.Next(0, 360), rng.Next(-12, 12)),
                        new Vector3(1.8f, 2.5f, 1.9f));
                    PlaceScaledPrefab(rockTop, parent, $"CaveArch_{z:F0}",
                        new Vector3(-6.0f, 4.25f, z), Quaternion.Euler(rng.Next(-8, 8), rng.Next(0, 360), rng.Next(-8, 8)),
                        new Vector3(3.1f, 1.35f, 2.1f));
                    count += 3;
                }
            }

            return count;
        }

        #endregion

        #region 2. GROUND FLOOR ARCHITECTURE (Y = 4.2 .. 10.2m)

        private static int BuildGroundFloorArchitecture(Transform parent, ArchKit k)
        {
            int count = 0;
            Transform root = CreateGroup(parent, "02_GroundFloor_Architecture");
            root.localPosition = new Vector3(0f, GroundY, 0f);

            Transform grpExtWalls = CreateGroup(root, "Exterior_Perimeter_Walls");
            Transform grpIntWalls = CreateGroup(root, "Interior_Walls_And_Doorways");
            Transform grpFloors   = CreateGroup(root, "Floors");
            Transform grpCeil     = CreateGroup(root, "Ceilings");
            Transform grpStairs   = CreateGroup(root, "Stairs_And_Doors");

            // Exact Ground Floor room/corridor zones (100% matching Floor_1_GroundFloor greybox plan!)
            RectZone[] groundZones =
            {
                new RectZone(-15f,  13f,  -6f,  28f), // Core: Corridor A + Living/Dining/Store/DarkGal + Corridor B + NorthCross
                new RectZone(-24f, -12f, -14f,  -6f), // Watchtower Inner Room (Interior access ONLY)
                new RectZone(-32f, -15f,  -6f,  13f), // Far-West: Sealed Front Room + Locked Side Passage + Bedroom (Player Start)
                new RectZone(-26f, -15f,  13f,  28f), // Mid-West: Washroom + West Store Room
                new RectZone(-15f,   4f,  28f,  34f), // North Rear Gallery (Unlockable Basement Shortcut Top — NO Back Door!)
                new RectZone( 10f,  28f, -10f,  22f), // East Wing: SouthCross + Sealed Room + Pantry + Kitchen + Corridor C + UpperCross
                new RectZone( 28f,  34f,   4f,  19f)  // Far-East Caretaker Linen Store (Windowless)
            };

            // Exact 4m x 4m grid-aligned Floor cutouts matching Basement stairs & Pantry Hatch (0.00m gap!)
            RectZone[] floorCutouts =
            {
                new RectZone( -7.0f,  -3.0f, -2.0f,  6.0f), // Exact 4x8m stairwell down to Basement (flush with stairs!)
                new RectZone(-15.0f, -11.0f, 28.0f, 34.0f), // Exact 4x6m Unlockable Shortcut Stairwell from Basement
                new RectZone( 18.0f,  20.0f,  3.0f,  5.0f)  // Pantry Hatch down to Cold Storage
            };

            // Exact 4m x 8m Ceiling cutout aligned flush with Grand Main Staircase rising to Floor 2 (X=+1..+5, Z=-2..+6)
            RectZone[] ceilCutouts =
            {
                new RectZone(  1.0f,   5.0f, -2.0f,  6.0f)
            };

            // 1. Modular Floors & Ceilings (Villa2_Floor_Mid_A)
            foreach (RectZone z in groundZones)
            {
                count += TileFloorPlane(grpFloors, k.V2FloorTile, z, 0.0f, floorCutouts);
                count += TileFloorPlane(grpCeil,   k.V2FloorTile, z, GroundH + 0.15f, ceilCutouts);
            }

            // 2. Ground Floor Outer Perimeter Walls (Villa2_Wall_Mid_A windows on habitable outer rooms,
            //    Villa2_Wall_Mid_E solid on windowless/no-outside-access rooms, Villa2_Wall_Mid_D on Front Exit & Locked Side Door!)
            // Watchtower Inner Room (NO outside porch door, solid windowless or high slit)
            count += PlaceModularWall(grpExtWalls, "GF_Ext_TowerS",    new Vector3(-24f, 0f, -14f), new Vector3(-12f, 0f, -14f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_TowerW",    new Vector3(-24f, 0f, -14f), new Vector3(-24f, 0f,  -6f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_TowerE",    new Vector3(-12f, 0f, -14f), new Vector3(-12f, 0f,  -6f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);

            // Far-West Wing: Sealed Front Room (solid windowless) + Locked Side Door (Z=+2) + Bedroom (windowed exterior!)
            count += PlaceModularWall(grpExtWalls, "GF_Ext_FarWestS",  new Vector3(-32f, 0f,  -6f), new Vector3(-24f, 0f,  -6f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_FarWest_LockedSide", new Vector3(-32f, 0f, -6f), new Vector3(-32f, 0f, 3.5f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, new[] { 8.0f });
            count += PlaceModularWall(grpExtWalls, "GF_Ext_BedroomW",  new Vector3(-32f, 0f, 3.5f), new Vector3(-32f, 0f, 13f),  k.V2WallExtWin,   k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_BedStep",   new Vector3(-32f, 0f,  13f), new Vector3(-26f, 0f, 13f),  k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);

            // Board up the Permanently Locked Side Door at (-32, 0, +2) with wooden planks so players visibly know it's sealed!
            if (k.V2DoorA != null)
            {
                PlaceScaledPrefab(k.V2DoorA, grpStairs, "Locked_SideDoor_Leaf", new Vector3(-32.0f, 0f, 1.5f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.5f, 1.0f, 1.0f));
                count++;
            }
            if (k.WoodBoardA != null)
            {
                PlaceScaledPrefab(k.WoodBoardA, grpStairs, "Locked_SideDoor_Board1", new Vector3(-31.6f, 1.4f, 2.0f), Quaternion.Euler(6f, 90f, 0f), new Vector3(1.3f, 1.1f, 1.0f));
                PlaceScaledPrefab(k.WoodBoardA, grpStairs, "Locked_SideDoor_Board2", new Vector3(-31.6f, 2.5f, 2.0f), Quaternion.Euler(-5f, 90f, 0f), new Vector3(1.3f, 1.1f, 1.0f));
                count += 2;
            }

            // Mid-West Wing: Washroom + West Store Room (solid windowless store)
            count += PlaceModularWall(grpExtWalls, "GF_Ext_WashW",     new Vector3(-26f, 0f,  13f), new Vector3(-26f, 0f,  20f), k.V2WallExtWin,   k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_WStoreW",   new Vector3(-26f, 0f,  20f), new Vector3(-26f, 0f,  28f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_WStoreN",   new Vector3(-26f, 0f,  28f), new Vector3(-15f, 0f,  28f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);

            // North Rear Gallery (SOLID North wall — NO Back Door on Ground Floor!)
            count += PlaceModularWall(grpExtWalls, "GF_Ext_RearGalW",  new Vector3(-15f, 0f,  28f), new Vector3(-15f, 0f,  34f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_RearGalN",  new Vector3(-15f, 0f,  34f), new Vector3(  4f, 0f,  34f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_RearGalE",  new Vector3(  4f, 0f,  28f), new Vector3(  4f, 0f,  34f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);

            // North-East & Far-East Perimeter (Solid windowless on Linen Store & Corridors)
            count += PlaceModularWall(grpExtWalls, "GF_Ext_NorthMid",  new Vector3(  4f, 0f,  28f), new Vector3( 13f, 0f,  28f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_CorBStep",  new Vector3( 13f, 0f,  22f), new Vector3( 13f, 0f,  28f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_UpCrossN",  new Vector3( 13f, 0f,  22f), new Vector3( 28f, 0f,  22f), k.V2WallExtWin,   k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_CorCStep",  new Vector3( 28f, 0f,  19f), new Vector3( 28f, 0f,  22f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_LinenN",    new Vector3( 28f, 0f,  19f), new Vector3( 34f, 0f,  19f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_LinenE",    new Vector3( 34f, 0f,   4f), new Vector3( 34f, 0f,  19f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_LinenS",    new Vector3( 28f, 0f,   4f), new Vector3( 34f, 0f,   4f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_SE_East",   new Vector3( 28f, 0f, -10f), new Vector3( 28f, 0f,   4f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_SE_South",  new Vector3( 10f, 0f, -10f), new Vector3( 28f, 0f, -10f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);
            count += PlaceModularWall(grpExtWalls, "GF_Ext_SE_Step",   new Vector3( 10f, 0f, -10f), new Vector3( 10f, 0f,  -6f), k.V2WallExtSolid, k.V2WallExtDoor, GroundH, null);

            // MAIN FRONT SOUTH WALL (Z = -6, X = -12..+10) with EXIT 1: MAIN FRONT DOOR at X = -2.0 (dist 10.0)
            count += PlaceModularWall(grpExtWalls, "GF_Ext_MainFrontExit1",
                new Vector3(-12f, 0f, -6f), new Vector3(10f, 0f, -6f),
                k.V2WallExtWin, k.V2WallExtDoor, GroundH, new[] { 10.0f });

            // 3. Ground Floor Interior Partition Walls & Doorways (Tightened door count for eerie, claustrophobic horror!)
            count += PlaceModularWall(grpIntWalls, "GF_Int_WatchtowerN", new Vector3(-24f, 0f,  -6f), new Vector3(-12f, 0f,  -6f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, new[] { 10.5f });
            // Corridor A West: Locked Side Passage (Z=+2), Bedroom (Z=+8.5), West Store (Z=+24) — Washroom is en-suite ONLY from Bedroom!
            count += PlaceModularWall(grpIntWalls, "GF_Int_CorA_W",      new Vector3(-15f, 0f,  -6f), new Vector3(-15f, 0f,  28f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, new[] { 8.0f, 14.5f, 30.0f });
            // Corridor A East: Big Living Room (Z=+2), Windowless Inner Store Room (Z=+13.5) — Dark Gallery only from North Cross!
            count += PlaceModularWall(grpIntWalls, "GF_Int_CorA_E",      new Vector3(-12f, 0f,  -6f), new Vector3(-12f, 0f,  25f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, new[] { 8.0f, 19.5f });

            count += PlaceModularWall(grpIntWalls, "GF_Int_SidePassS",   new Vector3(-32f, 0f, 0.5f), new Vector3(-15f, 0f, 0.5f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, new[] { 8.5f });
            count += PlaceModularWall(grpIntWalls, "GF_Int_SidePassN",   new Vector3(-32f, 0f, 3.5f), new Vector3(-15f, 0f, 3.5f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, null);
            count += PlaceModularWall(grpIntWalls, "GF_Int_BedToWash",   new Vector3(-26f, 0f,  13f), new Vector3(-15f, 0f,  13f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, new[] { 5.5f });
            count += PlaceModularWall(grpIntWalls, "GF_Int_WashToStore", new Vector3(-26f, 0f,  20f), new Vector3(-15f, 0f,  20f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, null);

            // Living Room North: single clean doorway to Dining Room at X=+8.0 (dist 20.0 from -12, 100% clear of Grand Stairs!)
            count += PlaceModularWall(grpIntWalls, "GF_Int_LivingN",     new Vector3(-12f, 0f,   8f), new Vector3( 10f, 0f,   8f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, new[] { 20.0f });
            count += PlaceModularWall(grpIntWalls, "GF_Int_StoreDining", new Vector3( -2f, 0f,   8f), new Vector3( -2f, 0f,  19f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, null);
            // Solid wall separating Store/Dining from Inner Dark Gallery (makes Inner Store a true pitch-dark trap!)
            count += PlaceModularWall(grpIntWalls, "GF_Int_CoreDarkGal", new Vector3(-12f, 0f,  19f), new Vector3( 10f, 0f,  19f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, null);
            // Single eerie door from North Cross Hall into Inner Dark Gallery
            count += PlaceModularWall(grpIntWalls, "GF_Int_NorthCrossS", new Vector3(-12f, 0f,  25f), new Vector3( 10f, 0f,  25f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, new[] { 11.0f });
            // Single door from North Cross Hall into Rear Gallery (aligned East of the Basement Shortcut Stairwell!)
            count += PlaceModularWall(grpIntWalls, "GF_Int_ToRearGal",   new Vector3(-15f, 0f,  28f), new Vector3(  4f, 0f,  28f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, new[] { 13.0f });

            // Corridor B (Mirror Twin of Corridor A): Living Room (Z=+2) & Dining Room (Z=+13.5) on West; Old Kitchen (Z=+13.5) ONLY on East!
            count += PlaceModularWall(grpIntWalls, "GF_Int_CorB_W",      new Vector3( 10f, 0f,  -6f), new Vector3( 10f, 0f,  25f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, new[] { 8.0f, 19.5f });
            count += PlaceModularWall(grpIntWalls, "GF_Int_CorB_E",      new Vector3( 13f, 0f,  -7f), new Vector3( 13f, 0f,  19f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, new[] { 20.5f });

            // East Wing: Kitchen has 1 door from Corridor B + 1 door South to Pantry (Pantry is a deep dead-end with Basement Hatch!)
            count += PlaceModularWall(grpIntWalls, "GF_Int_KitchenN",    new Vector3( 13f, 0f,  19f), new Vector3( 25f, 0f,  19f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, null);
            count += PlaceModularWall(grpIntWalls, "GF_Int_KitPantry",   new Vector3( 13f, 0f,   8f), new Vector3( 25f, 0f,   8f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, new[] { 6.0f });
            count += PlaceModularWall(grpIntWalls, "GF_Int_PantrySeal",  new Vector3( 13f, 0f,   0f), new Vector3( 25f, 0f,   0f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, null);
            count += PlaceModularWall(grpIntWalls, "GF_Int_SouthCrossN", new Vector3( 13f, 0f,  -7f), new Vector3( 25f, 0f,  -7f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, null);
            // Corridor C West: ONLY 1 eerie doorway into the windowless East Sealed Room (Z=-3.5)!
            count += PlaceModularWall(grpIntWalls, "GF_Int_CorC_W",      new Vector3( 25f, 0f,  -7f), new Vector3( 25f, 0f,  19f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, new[] { 3.5f });
            // Corridor C East: 1 doorway into Far-East Linen Store (Z=+11.5)
            count += PlaceModularWall(grpIntWalls, "GF_Int_ToLinen",     new Vector3( 28f, 0f,   4f), new Vector3( 28f, 0f,  19f), k.V2WallIntSolid, k.V2WallIntDoor, GroundH, new[] { 7.5f });

            // 4. Precision Grid-Aligned Grand Staircase Up to Floor 2 (exact X=+1.0..+5.0, Z=-2.0..+6.0 -> 0.00m gap!)
            if (k.V2IntStairsB != null)
            {
                PlaceScaledPrefab(k.V2IntStairsB, grpStairs, "Grand_Staircase_Up_To_Floor2",
                    new Vector3(1.10f, 0f, -1.78f), Quaternion.identity, new Vector3(0.94f, 1.0f, 0.96f));
                count++;
            }

            // Colonial timber beams across the Big Living Room ceiling
            if (k.V2BeamA != null)
            {
                for (float x = -8f; x <= 6f; x += 4.5f)
                {
                    PlaceScaledPrefab(k.V2BeamA, grpStairs, $"LivingBeam_{x:F0}", new Vector3(x, GroundH - 0.12f, 8f), Quaternion.identity, new Vector3(1.2f, 1.5f, 3.5f));
                    count++;
                }
            }

            // 5. Board up ~85% of Ground Floor exterior windows from BOTH outside AND inside so nobody can see through!
            count += BoardUpWindowsBothSides(grpExtWalls, grpStairs, k.WoodBoardA);

            return count;
        }

        private static int BoardUpWindowsBothSides(Transform extWallsGroup, Transform boardParent, GameObject boardPrefab)
        {
            if (boardPrefab == null) return 0;
            int placed = 0;
            int winIdx = 0;
            Transform boardsGrp = CreateGroup(boardParent, "Boarded_Windows_Inside_And_Outside");

            for (int i = 0; i < extWallsGroup.childCount; i++)
            {
                Transform wall = extWallsGroup.GetChild(i);
                // Only board actual window wall segments (Villa2_Wall_Mid_A)
                GameObject src = PrefabUtility.GetCorrespondingObjectFromSource(wall.gameObject);
                if (src == null || src.name != "Villa2_Wall_Mid_A") continue;

                winIdx++;
                // Leave just 1 in 6 windows unboarded (~83% boarded tight from both inside and outside!)
                if (winIdx % 6 == 2) continue;

                float halfW = 2.0f * wall.localScale.x;
                Vector3 centerLocal = wall.localPosition + wall.localRotation * new Vector3(halfW, 0f, 0f);
                Vector3 normalOut = wall.localRotation * Vector3.forward;

                // Place 1 single crooked wooden plank per window (clean & eerie without visual clutter)
                Vector3 pos = centerLocal + normalOut * 0.48f + Vector3.up * 2.55f;
                Quaternion rot = wall.localRotation * Quaternion.Euler(0f, 0f, (winIdx % 2 == 0 ? 7f : -7f));
                PlaceScaledPrefab(boardPrefab, boardsGrp, $"WinBoard_{winIdx}",
                    pos, rot, new Vector3(1.15f * wall.localScale.x, 1.35f, 1.0f));
                placed++;
            }

            return placed;
        }

        #endregion

        #region 3. INTERIOR HORROR FURNITURE (Using Real URP Flooded_Grounds Props!)

        private static int BuildInteriorFurniture(Transform root, ArchKit k)
        {
            int c = 0;
            Transform furn = CreateGroup(root, "03_Interior_Furniture");
            Transform gf   = CreateGroup(furn, "GroundFloor_Furniture");
            gf.localPosition = new Vector3(0f, GroundY, 0f);
            Transform bs   = CreateGroup(furn, "Basement_Furniture");
            bs.localPosition = new Vector3(0f, BasementY, 0f);

            // --- GROUND FLOOR: BEDROOM (PLAYER START: X=-32..-15, Z=3.5..13) ---
            c += PlaceProp(k.BedA,        gf, "StartBed",        new Vector3(-28.5f, 0f,  9.5f), 90f);
            c += PlaceProp(k.SmallTableA, gf, "BedsideTable",    new Vector3(-28.5f, 0f,  6.2f), 90f);
            c += PlaceProp(k.LampA,       gf, "BedsideLamp",     new Vector3(-28.5f, 0.85f, 6.2f), 0f);
            c += PlaceProp(k.CabinetA,    gf, "BedroomWardrobe", new Vector3(-22.0f, 0f, 12.2f), 180f);
            c += PlaceProp(k.ChairB,      gf, "BedroomChair",    new Vector3(-18.5f, 0f,  5.2f), -35f);
            c += PlaceProp(k.RugA,        gf, "BedroomRug",      new Vector3(-23.5f, 0.02f, 8.2f), 0f);
            c += PlaceProp(k.PaintingA,   gf, "BedroomPainting", new Vector3(-24.0f, 2.6f, 3.85f), 0f);

            // --- GROUND FLOOR: BIG LIVING ROOM (X=-12..+10, Z=-6..+8) ---
            c += PlaceProp(k.RugB,        gf, "LivingMainRug",   new Vector3(-1.5f, 0.02f,  1.2f), 0f, 1.35f);
            c += PlaceProp(k.SofaA,       gf, "LivingSofa_W",    new Vector3(-8.8f, 0f,  4.8f), 90f);
            c += PlaceProp(k.SofaA,       gf, "LivingSofa_S",    new Vector3(-1.5f, 0f, -2.5f), 0f);
            c += PlaceProp(k.SmallTableB, gf, "LivingCoffeeTbl", new Vector3(-1.5f, 0f,  0.8f), 0f);
            c += PlaceProp(k.ChairA,      gf, "LivingArmchair1", new Vector3(-4.5f, 0f,  4.8f), 155f);
            c += PlaceProp(k.ClockA,      gf, "GrandfatherClock",new Vector3( 8.8f, 0f, -4.8f), -90f);
            c += PlaceProp(k.CabinetB,    gf, "LivingSideboard", new Vector3(-10.8f,0f, -3.5f), 90f);
            c += PlaceProp(k.LampB,       gf, "LivingLamp1",     new Vector3(-10.5f,0f,  6.5f), 0f);
            c += PlaceProp(k.VaseA,       gf, "LivingVase1",     new Vector3(-10.8f,1.2f,-3.5f), 0f);
            c += PlaceProp(k.PaintingB,   gf, "LivingPainting1", new Vector3(-6.0f, 2.8f, 7.65f), 180f);
            c += PlaceProp(k.PaintingC,   gf, "LivingPainting2", new Vector3( 0.5f, 2.8f, 7.65f), 180f);

            // --- GROUND FLOOR: DINING ROOM (X=-2..+10, Z=8..19) ---
            c += PlaceProp(k.RugC,        gf, "DiningRug",       new Vector3( 4.0f, 0.02f, 13.5f), 0f, 1.25f);
            c += PlaceProp(k.LargeTableA, gf, "DiningTable",     new Vector3( 4.0f, 0f, 13.5f), 0f);
            c += PlaceProp(k.ChairA,      gf, "DiningChair1",    new Vector3( 2.6f, 0f, 12.1f), 0f);
            c += PlaceProp(k.ChairA,      gf, "DiningChair2",    new Vector3( 4.0f, 0f, 12.1f), 0f);
            c += PlaceProp(k.ChairA,      gf, "DiningChair3",    new Vector3( 5.4f, 0f, 12.1f), 0f);
            c += PlaceProp(k.ChairA,      gf, "DiningChair4",    new Vector3( 2.6f, 0f, 14.9f), 180f);
            c += PlaceProp(k.ChairA,      gf, "DiningChair5",    new Vector3( 4.0f, 0f, 14.9f), 180f);
            c += PlaceProp(k.ChairA,      gf, "DiningChair6",    new Vector3( 5.4f, 0f, 14.9f), 165f); // slightly askew
            c += PlaceProp(k.CabinetA,    gf, "DiningCabinet",   new Vector3(-1.1f, 0f, 13.5f), 90f);
            c += PlaceProp(k.PaintingD,   gf, "DiningPainting",  new Vector3( 4.0f, 2.7f, 18.65f), 180f);

            // --- GROUND FLOOR: OLD KITCHEN (X=13..25, Z=8..19) & PANTRY (X=13..25, Z=0..8) ---
            c += PlaceProp(k.LargeTableA, gf, "KitchenPrepTbl",  new Vector3(19.5f, 0f, 13.8f), 90f);
            c += PlaceProp(k.CabinetB,    gf, "KitchenCupboard1",new Vector3(24.0f, 0f, 16.5f), -90f);
            c += PlaceProp(k.CabinetB,    gf, "KitchenCupboard2",new Vector3(24.0f, 0f, 12.5f), -90f);
            c += PlaceProp(k.SmallTableA, gf, "KitchenSideTbl",  new Vector3(16.5f, 0f, 18.0f), 180f);
            c += PlaceProp(k.ChairB,      gf, "KitchenChair",    new Vector3(16.5f, 0f, 16.6f), 25f);
            c += PlaceProp(k.CabinetA,    gf, "PantryRack1",     new Vector3(14.2f, 0f,  2.5f), 90f);
            c += PlaceProp(k.CabinetA,    gf, "PantryRack2",     new Vector3(23.8f, 0f,  4.0f), -90f);
            c += PlaceProp(k.SmallTableB, gf, "PantryTable",     new Vector3(16.0f, 0f,  1.2f), 0f);

            // --- GROUND FLOOR: WATCHTOWER STUDY (X=-24..-12, Z=-14..-6) & STORE ROOMS ---
            c += PlaceProp(k.RugD,        gf, "StudyRug",        new Vector3(-18.0f, 0.02f, -10.0f), 0f);
            c += PlaceProp(k.SmallTableA, gf, "StudyDesk",       new Vector3(-18.0f, 0f, -11.5f), 0f);
            c += PlaceProp(k.ChairB,      gf, "StudyChair",      new Vector3(-18.0f, 0f, -10.2f), 195f);
            c += PlaceProp(k.CabinetB,    gf, "StudyBookcase1",  new Vector3(-23.0f, 0f, -10.0f), 90f);
            c += PlaceProp(k.CabinetB,    gf, "StudyBookcase2",  new Vector3(-13.0f, 0f, -10.0f), -90f);
            c += PlaceProp(k.LampC,       gf, "StudyLamp",       new Vector3(-18.0f, 0.85f, -11.5f), 0f);

            // Inner Store Room (X=-12..-2, Z=8..19) & West Store (X=-26..-15, Z=20..28)
            c += PlaceProp(k.CabinetA,    gf, "InnerStoreCab1",  new Vector3(-4.0f, 0f, 17.8f), 180f);
            c += PlaceProp(k.CabinetB,    gf, "InnerStoreCab2",  new Vector3(-8.5f, 0f, 17.8f), 180f);
            c += PlaceProp(k.SmallTableB, gf, "InnerStoreTbl",   new Vector3(-6.0f, 0f, 11.0f), 15f);
            c += PlaceProp(k.CabinetA,    gf, "WestStoreCab1",   new Vector3(-24.8f,0f, 25.0f), 90f);

            // --- MIRROR CORRIDORS A & B (Identical eerie paintings + runner rugs for 2-turn disorientation!) ---
            c += PlaceProp(k.RugA,        gf, "CorA_Rug1",       new Vector3(-13.5f, 0.02f,  6.0f), 90f);
            c += PlaceProp(k.RugA,        gf, "CorB_Rug1",       new Vector3( 11.5f, 0.02f,  6.0f), 90f);
            c += PlaceProp(k.RugA,        gf, "CorA_Rug2",       new Vector3(-13.5f, 0.02f, 16.5f), 90f);
            c += PlaceProp(k.RugA,        gf, "CorB_Rug2",       new Vector3( 11.5f, 0.02f, 16.5f), 90f);
            c += PlaceProp(k.PaintingA,   gf, "CorA_Paint",      new Vector3(-12.35f,2.6f, 10.5f), -90f);
            c += PlaceProp(k.PaintingA,   gf, "CorB_Paint",      new Vector3( 10.35f,2.6f, 10.5f), -90f);

            // --- BASEMENT: ANCIENT PRE-MANSION STONE SHRINE (X=14..28, Z=-21..-11) ---
            c += PlaceProp(k.PulpitA,      bs, "Ancient_Shrine_Altar",  new Vector3(21.0f, 0f, -18.5f), 0f, 1.15f);
            c += PlaceProp(k.ChurchBenchDM,bs, "Ancient_Shrine_PewL",   new Vector3(17.5f, 0f, -15.0f), 8f);
            c += PlaceProp(k.ChurchBenchA, bs, "Ancient_Shrine_PewR",   new Vector3(24.5f, 0f, -15.0f), -6f);
            c += PlaceProp(k.VaseB,        bs, "Ancient_Shrine_UrnL",   new Vector3(18.5f, 0f, -19.2f), 0f, 1.3f);
            c += PlaceProp(k.VaseB,        bs, "Ancient_Shrine_UrnR",   new Vector3(23.5f, 0f, -19.2f), 45f, 1.3f);

            // --- BASEMENT: WORKSHOP (X=-28..-14, Z=-4..12) & DARK HOLDING VAULT (X=-28..-14, Z=12..26) ---
            c += PlaceProp(k.LargeTableA,  bs, "Workshop_Bench",        new Vector3(-25.5f, 0f,  4.0f), 90f);
            c += PlaceProp(k.CabinetB,     bs, "Workshop_ToolCab",      new Vector3(-21.0f, 0f, 11.0f), 180f);
            c += PlaceProp(k.ChairB,       bs, "Workshop_Stool",        new Vector3(-23.2f, 0f,  4.2f), -70f);
            c += PlaceProp(k.BedB,         bs, "HoldingVault_Cot",      new Vector3(-25.8f, 0f, 22.5f), 90f);
            c += PlaceProp(k.ChairA,       bs, "HoldingVault_Chair",    new Vector3(-20.0f, 0f, 18.0f), 140f);
            c += PlaceProp(k.CabinetA,     bs, "ColdStorage_Rack1",     new Vector3( 26.8f, 0f,  2.0f), -90f);
            c += PlaceProp(k.CabinetA,     bs, "ColdStorage_Rack2",     new Vector3( 26.8f, 0f,  6.5f), -90f);

            return c;
        }

        private static int PlaceProp(GameObject prefab, Transform parent, string name, Vector3 localPos, float yawDeg, float scale = 1.0f)
        {
            if (prefab == null) return 0;
            PlaceScaledPrefab(prefab, parent, name, localPos, Quaternion.Euler(0f, yawDeg, 0f), Vector3.one * scale);
            return 1;
        }

        #endregion

        #region Modular Tiling & Placement Helpers

        /// <summary>
        /// Tiles a modular wall from start -> end using 4m-wide Villa2/Villa1 prefabs (pivot at X=0, extending +X to +4m).
        /// Places real walkable doorway prefabs centered on each doorCenterDist, and scales the remainder solid piece so
        /// every corner is 100% enclosed with zero gaps!
        /// </summary>
        private static int PlaceModularWall(
            Transform parent,
            string tag,
            Vector3 start,
            Vector3 end,
            GameObject solidPrefab,
            GameObject doorPrefab,
            float targetHeight,
            float[] doorCenterDists)
        {
            if (solidPrefab == null) return 0;
            Vector3 diff = end - start;
            float totalLen = diff.magnitude;
            if (totalLen < 0.2f) return 0;

            Vector3 dir = diff / totalLen;
            // Prefab extends along local +X; rotate so local +X aligns with dir!
            float yaw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

            float solidScaleY = ComputeScaleY(solidPrefab, targetHeight);
            float doorScaleY  = doorPrefab != null ? ComputeScaleY(doorPrefab, targetHeight) : solidScaleY;

            List<float> doors = doorCenterDists != null ? new List<float>(doorCenterDists) : new List<float>();
            doors.Sort();

            int placed = 0;
            float cursor = 0f;
            int idx = 0;

            foreach (float center in doors)
            {
                // Door module is nominally 4.0m wide; shrink gently if wall is narrower than 4m
                float doorSpan = Mathf.Min(4.0f, totalLen);
                float d0 = Mathf.Clamp(center - doorSpan * 0.5f, cursor, totalLen - doorSpan);
                float d1 = d0 + doorSpan;

                // Fill solid run before doorway
                placed += FillSolidRun(parent, $"{tag}_S{idx++}", start, dir, rot, cursor, d0, solidPrefab, solidScaleY);

                // Place doorway module
                if (doorPrefab != null && d1 - d0 > 0.5f)
                {
                    float sx = (d1 - d0) / 4.0f;
                    PlaceScaledPrefab(doorPrefab, parent, $"{tag}_Door{idx++}",
                        start + dir * d0, rot, new Vector3(sx, doorScaleY, 1f));
                    placed++;
                }

                cursor = d1;
            }

            // Fill remaining solid run after last doorway
            placed += FillSolidRun(parent, $"{tag}_End", start, dir, rot, cursor, totalLen, solidPrefab, solidScaleY);
            return placed;
        }

        private static int FillSolidRun(
            Transform parent,
            string prefix,
            Vector3 start,
            Vector3 dir,
            Quaternion rot,
            float fromDist,
            float toDist,
            GameObject prefab,
            float scaleY)
        {
            int count = 0;
            float pos = fromDist;
            int seg = 0;
            while (toDist - pos > 0.15f)
            {
                float step = Mathf.Min(4.0f, toDist - pos);
                float sx = step / 4.0f;
                PlaceScaledPrefab(prefab, parent, $"{prefix}_{seg++}",
                    start + dir * pos, rot, new Vector3(sx, scaleY, 1f));
                pos += step;
                count++;
            }
            return count;
        }

        /// <summary>
        /// Tiles Villa2_Floor_Mid_A (4m x 4m, local X=[0..4], local Z=[-4..0], top at Y=0) across a rectangular zone,
        /// skipping any tile overlapping a stairwell/hatch cutout!
        /// </summary>
        private static int TileFloorPlane(Transform parent, GameObject floorTile, RectZone zone, float localY, RectZone[] cutouts)
        {
            if (floorTile == null) return 0;
            int count = 0;
            for (float x = zone.X0; x < zone.X1 - 0.1f; x += 4.0f)
            {
                float w = Mathf.Min(4.0f, zone.X1 - x);
                for (float z = zone.Z0; z < zone.Z1 - 0.1f; z += 4.0f)
                {
                    float d = Mathf.Min(4.0f, zone.Z1 - z);
                    float cx = x + w * 0.5f;
                    float cz = z + d * 0.5f;

                    if (IsInsideAnyCutout(cx, cz, cutouts)) continue;

                    // Villa2_Floor_Mid_A spans local X=[0..4], local Z=[-4..0] -> place at (x, localY, z + d)
                    PlaceScaledPrefab(floorTile, parent, $"Tile_{x:F0}_{z:F0}",
                        new Vector3(x, localY, z + d), Quaternion.identity, new Vector3(w / 4.0f, 1f, d / 4.0f));
                    count++;
                }
            }
            return count;
        }

        private static bool IsInsideAnyCutout(float x, float z, RectZone[] cutouts)
        {
            if (cutouts == null) return false;
            foreach (RectZone c in cutouts)
            {
                if (x >= c.X0 && x <= c.X1 && z >= c.Z0 && z <= c.Z1) return true;
            }
            return false;
        }

        private static float ComputeScaleY(GameObject prefab, float targetHeight)
        {
            string n = prefab.name;
            if (n.Contains("Villa2_Base_")) return targetHeight / 4.0f;
            if (n.Contains("Villa1_Wall_")) return targetHeight / 7.0f;
            return targetHeight / 6.0f; // Villa2_Wall_Int / Mid are 6.0m tall
        }

        private static GameObject PlaceScaledPrefab(GameObject prefab, Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) inst = UnityEngine.Object.Instantiate(prefab, parent);
            inst.name = name;
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = localRot;
            inst.transform.localScale = localScale;
            return inst;
        }

        private static void BuildPreviewInteriorLights(Transform root)
        {
            Transform grp = CreateGroup(root, "00_Architecture_PreviewLights");
            // Eerie, dim horror atmosphere: sparse pools of sickly amber/cold light leaving long creepy shadows in corridors!
            AddPointLight(grp, "Light_Base_Landing",   new Vector3(-1f, BasementY + 3.2f,  1f), 16f,  4.5f, new Color(0.85f, 0.68f, 0.42f));
            AddPointLight(grp, "Light_Base_Boiler",    new Vector3(-5f, BasementY + 3.2f, 16f), 16f,  5.0f, new Color(0.95f, 0.55f, 0.28f));
            AddPointLight(grp, "Light_Base_Cistern",   new Vector3(20f, BasementY + 3.2f, 18f), 16f,  4.0f, new Color(0.45f, 0.72f, 0.75f));
            AddPointLight(grp, "Light_Base_Shrine",    new Vector3(21f, BasementY + 3.2f,-16f), 14f,  4.5f, new Color(0.88f, 0.48f, 0.25f));
            AddPointLight(grp, "Light_Base_ExitTun",   new Vector3(-6f, BasementY + 3.2f, 40f), 16f,  4.0f, new Color(0.65f, 0.78f, 0.85f));

            AddPointLight(grp, "Light_GF_Living",      new Vector3(-2f, GroundY + 4.8f,  1f), 22f,  7.5f, new Color(0.95f, 0.82f, 0.60f));
            AddPointLight(grp, "Light_GF_Bedroom",     new Vector3(-23f,GroundY + 4.8f,  8f), 18f,  5.5f, new Color(0.88f, 0.78f, 0.62f));
            AddPointLight(grp, "Light_GF_Dining",      new Vector3( 4f, GroundY + 4.8f, 14f), 18f,  5.5f, new Color(0.90f, 0.75f, 0.55f));
            AddPointLight(grp, "Light_GF_Kitchen",     new Vector3(19f, GroundY + 4.8f, 14f), 18f,  5.0f, new Color(0.78f, 0.85f, 0.74f));
            AddPointLight(grp, "Light_GF_CorA",        new Vector3(-13.5f,GroundY + 4.8f,12f), 16f,  4.0f, new Color(0.82f, 0.72f, 0.55f));
            AddPointLight(grp, "Light_GF_CorB",        new Vector3(11.5f,GroundY + 4.8f, 12f), 16f,  4.0f, new Color(0.82f, 0.72f, 0.55f));
        }

        private static void AddPointLight(Transform parent, string name, Vector3 localPos, float range, float intensity, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.intensity = intensity;
            l.color = color;
            l.shadows = LightShadows.None;
        }

        private static ArchKit LoadKit()
        {
            const string v2 = "Assets/Flooded_Grounds/Prefabs/Buildings/Villa2/";
            const string v1 = "Assets/Flooded_Grounds/Prefabs/Buildings/Villa1/";
            const string st = "Assets/Flooded_Grounds/Prefabs/Buildings/Structures1/";
            const string pr = "Assets/Flooded_Grounds/Prefabs/Props/";
            const string rk = "Assets/World/Prefabs/";

            return new ArchKit
            {
                V2WallIntSolid = Load(v2 + "Villa2_Wall_Int_A.prefab"),
                V2WallIntDoor  = Load(v2 + "Villa2_Wall_Int_B.prefab"),
                V2WallExtWin   = Load(v2 + "Villa2_Wall_Mid_A.prefab"),
                V2WallExtDoor  = Load(v2 + "Villa2_Wall_Mid_D.prefab"),
                V2WallExtSolid = Load(v2 + "Villa2_Wall_Mid_E.prefab"),
                V2BaseStoneA   = Load(v2 + "Villa2_Base_Mid_A.prefab"),
                V2BaseStoneB   = Load(v2 + "Villa2_Base_Mid_B.prefab"),
                V2BaseStairs   = Load(v2 + "Villa2_Base_Stairs_A.prefab"),
                V2FloorTile    = Load(v2 + "Villa2_Floor_Mid_A.prefab"),
                V2IntStairsB   = Load(v2 + "Villa2_IntStairs_B.prefab"),
                V2DoorA        = Load(v2 + "Villa2_Door_A.prefab"),
                V2BeamA        = Load(v2 + "Villa2_Deco_Beam_A.prefab"),
                V2WinGlass     = Load(v2 + "Villa2_Deco_WindowGlass_A.prefab"),

                V1WallIntSolid = Load(v1 + "Villa1_Wall_Int_A.prefab"),
                V1WallIntDoor  = Load(v1 + "Villa1_Wall_Int_B.prefab"),
                V1FloorTile    = Load(v1 + "Villa1_Floor_Mid_A.prefab"),
                V1DoorA        = Load(v1 + "Villa1_Door_A.prefab"),

                WoodBoardA     = Load(st + "Struct_WoodBoard_A.prefab"),
                CaveRocks      = new[]
                {
                    Load(rk + "Rock_CobbleRock_A.prefab"),
                    Load(rk + "Rock_CobbleRock_B.prefab"),
                    Load(rk + "Rock_CobbleRock_C.prefab"),
                    Load(rk + "Rock_CobbleRock_D.prefab"),
                    Load(rk + "Rock_CobbleRock_E.prefab"),
                    Load(rk + "Rock_CobbleRock_F.prefab")
                },

                BedA          = Load(pr + "Prop_Bed_A.prefab"),
                BedB          = Load(pr + "Prop_Bed_B.prefab"),
                SofaA         = Load(pr + "Prop_Sofa_A.prefab"),
                ChairA        = Load(pr + "Prop_Chair_A.prefab"),
                ChairB        = Load(pr + "Prop_Chair_B.prefab"),
                LargeTableA   = Load(pr + "Prop_LargeTable_A.prefab"),
                SmallTableA   = Load(pr + "Prop_SmallTable_A.prefab"),
                SmallTableB   = Load(pr + "Prop_SmallTable_B.prefab"),
                CabinetA      = Load(pr + "Prop_Cabinet_A.prefab"),
                CabinetB      = Load(pr + "Prop_Cabinet_B.prefab"),
                ClockA        = Load(pr + "Prop_Clock_A.prefab"),
                LampA         = Load(pr + "Prop_Lamp_A.prefab"),
                LampB         = Load(pr + "Prop_Lamp_B.prefab"),
                LampC         = Load(pr + "Prop_Lamp_C.prefab"),
                LampD         = Load(pr + "Prop_Lamp_D.prefab"),
                LampE         = Load(pr + "Prop_Lamp_E.prefab"),
                PaintingA     = Load(pr + "Prop_Painting_A.prefab"),
                PaintingB     = Load(pr + "Prop_Painting_B.prefab"),
                PaintingC     = Load(pr + "Prop_Painting_C.prefab"),
                PaintingD     = Load(pr + "Prop_Painting_D.prefab"),
                RugA          = Load(pr + "Prop_Rug_A.prefab"),
                RugB          = Load(pr + "Prop_Rug_B.prefab"),
                RugC          = Load(pr + "Prop_Rug_C.prefab"),
                RugD          = Load(pr + "Prop_Rug_D.prefab"),
                PulpitA       = Load(pr + "Prop_Pulpit_A.prefab"),
                ChurchBenchA  = Load(pr + "Prop_ChurchBench_A.prefab"),
                ChurchBenchDM = Load(pr + "Prop_ChurchBench_A_DM.prefab"),
                VaseA         = Load(pr + "Prop_Vase_A.prefab"),
                VaseB         = Load(pr + "Prop_Vase_B.prefab")
            };
        }

        private static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        private static Transform CreateGroup(Transform parent, string name)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            return g.transform;
        }

        private static void DestroyChildIfExists(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            if (t != null) UnityEngine.Object.DestroyImmediate(t.gameObject);
        }

        private static GameObject FindRootByName(Scene scene, string name)
        {
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == name) return r;
            }
            return null;
        }

        private static Material GetOrCreateWaterMat(string path, Shader shader)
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
            m.SetFloat("_Surface", 1f); // Transparent murky water so you can faintly see down into the ~2m depth
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(0.06f, 0.14f, 0.16f, 0.84f));
            m.SetFloat("_Smoothness", 0.86f);
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Flooded_Grounds/Content/Textures/GR_Dirt1_N.tif");
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetTextureScale("_BumpMap", new Vector2(4f, 4f));
                m.SetFloat("_BumpScale", 0.35f);
                m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material GetOrCreateMat(string path, Shader shader, Color color, float smoothness)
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
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        #endregion
    }
}
