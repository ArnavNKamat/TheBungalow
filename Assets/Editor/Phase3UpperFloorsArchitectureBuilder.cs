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
    /// Converts the approved Upper Floors (Floor 2, Floor 3 Attic + Dense 2x Maze, Floor 4 Dense Maze + Exterior-Linked Belfry)
    /// into real, playable, fully-enclosed modular 3D architecture inside
    /// Assets/Scenes/Bungalow_Interior.unity -> Bungalow_Interior_Root using Villa2 (primary) and Villa1 (secondary).
    ///
    /// Architectural Link Rules:
    /// - Floor 2, Floor 3 (Attic + Dense 2x Labyrinth), and Floor 4's Impossible Maze are stacked and linked seamlessly
    ///   inside Bungalow_Interior_Root directly above 02_GroundFloor_Architecture:
    ///     * Ground Floor (Y =  4.2 .. 10.2m) -> Grand Main Staircase + Open Central Void -> Floor 2
    ///     * Floor 2      (Y = 10.4 .. 16.4m) -> Attic Staircase & Drop-Down #2 (to Ground Kitchen) -> Floor 3
    ///     * Floor 3      (Y = 16.6 .. 20.8m) -> 3 Maze Staircases & Drop-Down #1 (to Floor 2 Locked Wing) -> Floor 4 Maze
    ///     * Floor 4 Maze (Y = 21.0 .. 25.2m) -> Dense winding 4th-floor labyrinth (3 staircases down to Floor 3)
    /// - Watchtower Belfry (Floor 4) is COMPLETELY ISOLATED from the Floor 4 Maze, with its Belfry Gallery Door
    ///   explicitly marked (PORTAL_BelfryGalleryDoor_To_Exterior) to link to the exterior of the bungalow!
    ///
    /// Preserves World_Main.unity, SampleScene.unity, Bungalow_Exterior, Phase1_Outdoor_World, Floor_Plans_SideBySide,
    /// 01_Basement_Architecture, 03_Interior_Furniture, and all original third-party assets.
    /// </summary>
    public static class Phase3UpperFloorsArchitectureBuilder
    {
        private const string InteriorScenePath = "Assets/Scenes/Bungalow_Interior.unity";

        // Vertical stacking directly above 02_GroundFloor_Architecture (GroundY = 4.2, GroundH = 6.0 -> ceiling 10.35)
        private const float Floor2Y = 10.4f;
        private const float Floor2H = 6.0f;  // Matches Villa2_Wall_Int_A/B & Villa2_IntStairs_B
        private const float Floor3Y = 16.6f;
        private const float Floor3H = 4.2f;  // Tighter, oppressive attic & labyrinth height
        private const float Floor4Y = 21.0f;
        private const float Floor4H = 4.2f;  // Tighter, eerie 4th-floor impossible maze height
        private const float BelfryH = 5.4f;  // Taller dramatic watchtower belfry chamber

        private struct RectZone
        {
            public float X0, X1, Z0, Z1;
            public RectZone(float x0, float x1, float z0, float z1)
            {
                X0 = x0; X1 = x1; Z0 = z0; Z1 = z1;
            }
        }

        private class UpperArchKit
        {
            // Villa2 Primary Kit
            public GameObject V2WallIntSolid;   // Villa2_Wall_Int_A (4 x 6.0)
            public GameObject V2WallIntDoor;    // Villa2_Wall_Int_B (4 x 6.0)
            public GameObject V2WallExtWin;     // Villa2_Wall_Mid_A (4 x 6.0)
            public GameObject V2WallExtDoor;    // Villa2_Wall_Mid_D (4 x 6.0)
            public GameObject V2WallExtSolid;   // Villa2_Wall_Mid_E (4 x 6.0)
            public GameObject V2BaseStoneB;     // Villa2_Base_Mid_B (4 x 4.0)
            public GameObject V2FloorTile;      // Villa2_Floor_Mid_A (4 x 4, Z=-4..0)
            public GameObject V2IntStairsB;     // Villa2_IntStairs_B (4.23 x 6.03 x 8.33)
            public GameObject V2DoorA;          // Villa2_Door_A
            public GameObject V2BeamA;          // Villa2_Deco_Beam_A
            public GameObject V2Handrail;       // Villa2_Deco_Handrail1_Mid_A
            public GameObject V2HandrailDM;     // Villa2_Deco_Handrail1_Mid_A_DM
            public GameObject V2RoofMid;        // Villa2_Roof_Mid_A

            // Villa1 Secondary Kit (Locked Wing & Impossible Labyrinth aesthetic contrast)
            public GameObject V1WallIntSolid;   // Villa1_Wall_Int_A (4 x 7.0)
            public GameObject V1WallIntDoor;    // Villa1_Wall_Int_B (4 x 7.0)
            public GameObject V1FloorTile;      // Villa1_Floor_Mid_A (4 x 4, Z=0..4)
            public GameObject V1DoorA;          // Villa1_Door_A

            // Boarded window plank
            public GameObject WoodBoardA;       // Struct_WoodBoard_A
        }

        [MenuItem("TheBungalow/Phase 3/Build Real Modular Architecture (Floors 2, 3, 4 + Belfry)")]
        public static void BuildMenu()
        {
            BuildUpperFloorsArchitecture();
        }

        public static void BuildBatch()
        {
            BuildUpperFloorsArchitecture();
        }

        public static void BuildUpperFloorsArchitecture()
        {
            if (!File.Exists(InteriorScenePath))
            {
                Debug.LogError($"[Phase3UpperFloorsArchitectureBuilder] '{InteriorScenePath}' not found.");
                return;
            }

            UpperArchKit k = LoadKit();
            if (k.V2WallIntSolid == null || k.V2WallIntDoor == null || k.V2FloorTile == null || k.V1WallIntSolid == null)
            {
                Debug.LogError("[Phase3UpperFloorsArchitectureBuilder] Required Villa1/Villa2 prefabs missing in Flooded_Grounds.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(InteriorScenePath, OpenSceneMode.Single);
            GameObject root = FindRootByName(scene, "Bungalow_Interior_Root");
            if (root == null)
            {
                Debug.LogError("[Phase3UpperFloorsArchitectureBuilder] 'Bungalow_Interior_Root' not found in Bungalow_Interior.unity. Build Basement + Ground Floor first.");
                return;
            }

            // Cleanly rebuild ONLY the upper-floor architecture groups (never moves Bungalow_Interior_Root!)
            DestroyChildIfExists(root.transform, "04_Floor2_UpperFloor_Architecture");
            DestroyChildIfExists(root.transform, "05_Floor3_Attic_And_Maze_Architecture");
            DestroyChildIfExists(root.transform, "06_Floor4_Maze_And_Belfry_Architecture");
            DestroyChildIfExists(root.transform, "07_UpperFloors_PreviewLights");

            // Non-destructively open the Ground Floor ceiling tiles directly beneath Floor 2's Open Central Void
            // and Drop-Down #2 chute so Floor 2 truly overlooks the Living Room and drops into the Old Kitchen!
            int gfOpened = OpenGroundFloorCeilingCutouts(root.transform);

            int f2Pieces = BuildFloor2Architecture(root.transform, k);
            int f3Pieces = BuildFloor3Architecture(root.transform, k);
            int f4Pieces = BuildFloor4AndBelfryArchitecture(root.transform, k);
            BuildUpperPreviewLights(root.transform);

            // Frame Preview Camera nicely on the full stacked 5-level mansion interior
            GameObject camGo = FindRootByName(scene, "Preview Camera");
            if (camGo != null)
            {
                camGo.transform.position = root.transform.position + new Vector3(-25f, 65f, -95f);
                camGo.transform.LookAt(root.transform.position + new Vector3(10f, 16f, 10f));
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"[Phase3UpperFloorsArchitectureBuilder] Built real modular Villa2/Villa1 upper floors inside Bungalow_Interior_Root: " +
                      $"GroundCeilingOpened={gfOpened} tiles, Floor2={f2Pieces} pieces, Floor3(Attic+2xMaze)={f3Pieces} pieces, Floor4(Maze+ExteriorLinkedBelfry)={f4Pieces} pieces.");
        }

        #region GROUND FLOOR CEILING VOID & DROP-DOWN #2 OPENING

        private static int OpenGroundFloorCeilingCutouts(Transform interiorRoot)
        {
            Transform gf = interiorRoot.Find("02_GroundFloor_Architecture");
            if (gf == null) return 0;
            Transform ceil = gf.Find("02_Ceiling");
            if (ceil == null) return 0;

            RectZone openVoid  = new RectZone(-10.0f,  8.0f, -5.0f,  7.0f); // Overlooks Big Living Room!
            RectZone dropDown2 = new RectZone( 18.0f, 22.0f, 12.0f, 16.0f); // Floor 2 Guest Bed 2 -> Old Kitchen!

            int disabled = 0;
            for (int i = 0; i < ceil.childCount; i++)
            {
                Transform tile = ceil.GetChild(i);
                // Villa2_Floor_Mid_A placed at (x, y, z+d) has center roughly (x + 2*sx, z - 2*sz)
                float cx = tile.localPosition.x + 2.0f * tile.localScale.x;
                float cz = tile.localPosition.z - 2.0f * tile.localScale.z;

                bool inVoid = cx > openVoid.X0 && cx < openVoid.X1 && cz > openVoid.Z0 && cz < openVoid.Z1;
                bool inDrop = cx > dropDown2.X0 && cx < dropDown2.X1 && cz > dropDown2.Z0 && cz < dropDown2.Z1;

                if (inVoid || inDrop)
                {
                    tile.gameObject.SetActive(false);
                    disabled++;
                }
                else
                {
                    tile.gameObject.SetActive(true);
                }
            }
            return disabled;
        }

        #endregion

        #region FLOOR 2: UPPER FLOOR (OPEN CENTRAL VOID + EXIT 3 BALCONY + LOCKED EAST WING)

        private static int BuildFloor2Architecture(Transform root, UpperArchKit k)
        {
            Transform grp = CreateGroup(root, "04_Floor2_UpperFloor_Architecture");
            grp.localPosition = new Vector3(0f, Floor2Y, 0f);

            Transform grpFloors   = CreateGroup(grp, "01_Floors");
            Transform grpCeil     = CreateGroup(grp, "02_Ceilings");
            Transform grpExtWalls = CreateGroup(grp, "03_Exterior_Walls");
            Transform grpIntWalls = CreateGroup(grp, "04_Interior_Walls");
            Transform grpLocked   = CreateGroup(grp, "05_Locked_East_Wing_Villa1");
            Transform grpDetails  = CreateGroup(grp, "06_Stairs_Railings_Crawlspaces_Drops");

            int count = 0;

            // Main Floor 2 Villa2 zones (wrapping around the Open Central Void X=[-10..+8], Z=[-5..+7]!)
            RectZone[] mainZones =
            {
                // 4-sided Overlook Gallery around the Open Central Void
                new RectZone(-13f,  11f,  -8f,  -5f), // South Gallery
                new RectZone(-13f,  11f,   7f,  10f), // North Gallery (Grand Stairs arrive here!)
                new RectZone(-13f, -10f,  -5f,   7f), // West Gallery
                new RectZone(  8f,  11f,  -5f,   7f), // East Gallery
                // Upper Mirror Corridors
                new RectZone(-16f, -13f, -10f,  27f), // Corridor A West
                new RectZone(-16f,  28f,  24f,  27f), // North Upper Cross Hall
                new RectZone( 11f,  14f, -10f,  24f), // Corridor B East (Mirror Twin)
                // West Wing
                new RectZone(-36f, -16f, -10f,   4f), // Guest Bedroom 1
                new RectZone(-36f, -16f,   4f,  16f), // Master Bedroom
                new RectZone(-36f, -24f,  16f,  24f), // Upper Bathroom
                new RectZone(-24f, -16f,  16f,  24f), // Master Dressing
                new RectZone(-24f, -12f,  27f,  35f), // Attic Stair Hall
                // North Core
                new RectZone(-13f,  11f,  10f,  24f), // Study / Library
                // East Wing
                new RectZone( 14f,  28f, -10f,   8f), // Family Sitting Room
                new RectZone( 14f,  28f,   8f,  24f)  // Guest Bedroom 2
            };

            // Locked East Wing (Villa1 floor tiles for older/stranger expansion feel!)
            RectZone[] lockedZones =
            {
                new RectZone( 28f,  31f, -12f,  32f), // Locked Corridor
                new RectZone( 31f,  40f, -12f,   6f), // Locked Archive
                new RectZone( 31f,  40f,   6f,  20f), // Sealed Child's Room (Drop-Down #1 Landing!)
                new RectZone( 31f,  40f,  20f,  32f)  // Hidden Attic Ladder Room
            };

            // Floor 2 floor cutouts: Drop-Down #2 in Guest Bedroom 2 (drops straight into Ground Old Kitchen!)
            RectZone[] f2FloorCutouts =
            {
                new RectZone(18.0f, 22.0f, 12.0f, 16.0f)
            };

            // Floor 2 ceiling cutouts: Attic Stairwell (X=[-20..-16], Z=[27..35]) + Drop-Down #1 landing (X=[33.5..37.5], Z=[11..15]) + Hidden Ladder
            RectZone[] f2CeilCutouts =
            {
                new RectZone(-20.0f, -16.0f, 27.0f, 35.0f), // Attic Stairs up to Floor 3
                new RectZone( 33.5f,  37.5f, 11.0f, 15.0f), // Drop-Down #1 chute from Floor 3 Maze!
                new RectZone( 34.5f,  36.5f, 25.0f, 27.0f)  // Hidden Attic Ladder hatch
            };

            foreach (RectZone z in mainZones)
            {
                count += TileFloorPlane(grpFloors, k.V2FloorTile, z, 0.0f, f2FloorCutouts);
                count += TileFloorPlane(grpCeil,   k.V2FloorTile, z, Floor2H + 0.15f, f2CeilCutouts);
            }
            // Also enclose the ceiling directly over the Open Central Void so Floor 3 rests solidly above it!
            count += TileFloorPlane(grpCeil, k.V2FloorTile, new RectZone(-10f, 8f, -5f, 7f), Floor2H + 0.15f, null);

            foreach (RectZone z in lockedZones)
            {
                count += TileFloorPlane(grpFloors, k.V2FloorTile, z, 0.0f, null);
                count += TileFloorPlane(grpCeil,   k.V2FloorTile, z, Floor2H + 0.15f, f2CeilCutouts);
            }

            // EXIT 3: Exterior Front Balcony Deck (X=[-8..+4], Z=[-15..-8])
            count += TileFloorPlane(grpFloors, k.V2FloorTile, new RectZone(-8f, 4f, -15f, -8f), -0.05f, null);
            count += PlaceHandrailRun(grpDetails, "Exit3_BalcRail_W", new Vector3(-8f, 0f, -15f), new Vector3(-8f, 0f, -8f), k.V2Handrail, k.V2HandrailDM, false);
            count += PlaceHandrailRun(grpDetails, "Exit3_BalcRail_E", new Vector3( 4f, 0f, -15f), new Vector3( 4f, 0f, -8f), k.V2Handrail, k.V2HandrailDM, false);
            count += PlaceHandrailRun(grpDetails, "Exit3_BalcRail_S", new Vector3(-8f, 0f, -15f), new Vector3( 4f, 0f,-15f), k.V2Handrail, k.V2HandrailDM, true); // Damaged jump rail!

            // 4-sided Overlook Gallery Balustrades around the Open Central Void (leave Grand Stairs arrival at X=[1..5], Z=7 open!)
            count += PlaceHandrailRun(grpDetails, "VoidRail_S",  new Vector3(-10f, 0f, -5f), new Vector3(  8f, 0f, -5f), k.V2Handrail, k.V2HandrailDM, false);
            count += PlaceHandrailRun(grpDetails, "VoidRail_W",  new Vector3(-10f, 0f, -5f), new Vector3(-10f, 0f,  7f), k.V2Handrail, k.V2HandrailDM, false);
            count += PlaceHandrailRun(grpDetails, "VoidRail_E",  new Vector3(  8f, 0f, -5f), new Vector3(  8f, 0f,  7f), k.V2Handrail, k.V2HandrailDM, false);
            count += PlaceHandrailRun(grpDetails, "VoidRail_N1", new Vector3(-10f, 0f,  7f), new Vector3(  1f, 0f,  7f), k.V2Handrail, k.V2HandrailDM, false);
            count += PlaceHandrailRun(grpDetails, "VoidRail_N2", new Vector3(  5f, 0f,  7f), new Vector3(  8f, 0f,  7f), k.V2Handrail, k.V2HandrailDM, false);

            // Exterior Perimeter Walls (Villa2_Wall_Mid_A windows on habitable rooms, Solid on windowless/locked wing, Door on Exit 3!)
            count += PlaceModularWall(grpExtWalls, "F2_Ext_SW",        new Vector3(-36f, 0f, -10f), new Vector3(-13f, 0f, -10f), k.V2WallExtWin,   k.V2WallExtDoor, Floor2H, null);
            count += PlaceModularWall(grpExtWalls, "F2_Ext_SWStep",    new Vector3(-13f, 0f, -10f), new Vector3(-13f, 0f,  -8f), k.V2WallExtSolid, k.V2WallExtDoor, Floor2H, null);
            count += PlaceModularWall(grpExtWalls, "F2_Ext_Exit3Wall", new Vector3(-13f, 0f,  -8f), new Vector3( 11f, 0f,  -8f), k.V2WallExtWin,   k.V2WallExtDoor, Floor2H, new[] { 11.0f }); // X=-2 Exit 3 Door!
            count += PlaceModularWall(grpExtWalls, "F2_Ext_SEStep",    new Vector3( 11f, 0f, -10f), new Vector3( 11f, 0f,  -8f), k.V2WallExtSolid, k.V2WallExtDoor, Floor2H, null);
            count += PlaceModularWall(grpExtWalls, "F2_Ext_SE",        new Vector3( 11f, 0f, -10f), new Vector3( 28f, 0f, -10f), k.V2WallExtWin,   k.V2WallExtDoor, Floor2H, null);

            count += PlaceModularWall(grpExtWalls, "F2_Ext_West",      new Vector3(-36f, 0f, -10f), new Vector3(-36f, 0f,  24f), k.V2WallExtWin,   k.V2WallExtDoor, Floor2H, null);
            count += PlaceModularWall(grpExtWalls, "F2_Ext_NW",        new Vector3(-36f, 0f,  24f), new Vector3(-24f, 0f,  24f), k.V2WallExtSolid, k.V2WallExtDoor, Floor2H, null);
            count += PlaceModularWall(grpExtWalls, "F2_Ext_AtticW",    new Vector3(-24f, 0f,  24f), new Vector3(-24f, 0f,  35f), k.V2WallExtSolid, k.V2WallExtDoor, Floor2H, null);
            count += PlaceModularWall(grpExtWalls, "F2_Ext_AtticN",    new Vector3(-24f, 0f,  35f), new Vector3(-12f, 0f,  35f), k.V2WallExtSolid, k.V2WallExtDoor, Floor2H, null);
            count += PlaceModularWall(grpExtWalls, "F2_Ext_AtticE",    new Vector3(-12f, 0f,  27f), new Vector3(-12f, 0f,  35f), k.V2WallExtSolid, k.V2WallExtDoor, Floor2H, null);
            count += PlaceModularWall(grpExtWalls, "F2_Ext_NorthMain", new Vector3(-12f, 0f,  27f), new Vector3( 28f, 0f,  27f), k.V2WallExtSolid, k.V2WallExtDoor, Floor2H, null);

            // Locked East Wing Outer Perimeter (Windowless Villa1/Villa2 solid shell — creepy impossible expansion!)
            count += PlaceModularWall(grpLocked, "F2_Lock_S",     new Vector3(28f, 0f, -12f), new Vector3(40f, 0f, -12f), k.V2WallExtSolid, k.V1WallIntDoor, Floor2H, null);
            count += PlaceModularWall(grpLocked, "F2_Lock_E",     new Vector3(40f, 0f, -12f), new Vector3(40f, 0f,  32f), k.V2WallExtSolid, k.V1WallIntDoor, Floor2H, null);
            count += PlaceModularWall(grpLocked, "F2_Lock_N",     new Vector3(28f, 0f,  32f), new Vector3(40f, 0f,  32f), k.V2WallExtSolid, k.V1WallIntDoor, Floor2H, null);
            count += PlaceModularWall(grpLocked, "F2_Lock_StepN", new Vector3(28f, 0f,  27f), new Vector3(28f, 0f,  32f), k.V2WallExtSolid, k.V1WallIntDoor, Floor2H, null);
            count += PlaceModularWall(grpLocked, "F2_Lock_StepS", new Vector3(28f, 0f, -12f), new Vector3(28f, 0f, -10f), k.V2WallExtSolid, k.V1WallIntDoor, Floor2H, null);

            // Interior Corridors & Room Walls
            count += PlaceModularWall(grpIntWalls, "F2_Int_CorA_W", new Vector3(-16f, 0f, -10f), new Vector3(-16f, 0f, 24f), k.V2WallIntSolid, k.V2WallIntDoor, Floor2H, new[] { 7.0f, 20.0f, 30.0f });
            count += PlaceModularWall(grpIntWalls, "F2_Int_CorA_E", new Vector3(-13f, 0f,  -8f), new Vector3(-13f, 0f, 24f), k.V2WallIntSolid, k.V2WallIntDoor, Floor2H, new[] { 9.0f, 25.0f });

            // West Wing Dividers (with Granny Crawlspace #1 between Guest Bedroom 1 & Master Bedroom at X=-31, Z=4!)
            count += PlaceWallWithCrawlspace(grpIntWalls, "F2_Int_Guest1_Master", new Vector3(-36f, 0f, 4f), new Vector3(-16f, 0f, 4f), 5.0f, k.V2WallIntSolid, k.V2BeamA, Floor2H);
            count += PlaceModularWall(grpIntWalls, "F2_Int_Master_North", new Vector3(-36f, 0f, 16f), new Vector3(-16f, 0f, 16f), k.V2WallIntSolid, k.V2WallIntDoor, Floor2H, new[] { 6.0f, 16.0f });
            count += PlaceModularWall(grpIntWalls, "F2_Int_Bath_Dress",   new Vector3(-24f, 0f, 16f), new Vector3(-24f, 0f, 24f), k.V2WallIntSolid, k.V2WallIntDoor, Floor2H, new[] { 4.0f });

            // North Gallery -> Study/Library & Attic Stairwell
            count += PlaceModularWall(grpIntWalls, "F2_Int_Gallery_Study", new Vector3(-13f, 0f, 10f), new Vector3( 11f, 0f, 10f), k.V2WallIntSolid, k.V2WallIntDoor, Floor2H, new[] { 12.0f });
            count += PlaceModularWall(grpIntWalls, "F2_Int_Study_North",   new Vector3(-13f, 0f, 24f), new Vector3( 11f, 0f, 24f), k.V2WallIntSolid, k.V2WallIntDoor, Floor2H, new[] { 12.0f });
            count += PlaceModularWall(grpIntWalls, "F2_Int_To_AtticHall",  new Vector3(-24f, 0f, 27f), new Vector3(-12f, 0f, 27f), k.V2WallIntSolid, k.V2WallIntDoor, Floor2H, new[] { 6.0f });

            // Corridor B (Mirror Twin) & East Wing (with Granny Crawlspace #2 between Sitting Room & Guest Bed 2 at X=24, Z=8!)
            count += PlaceModularWall(grpIntWalls, "F2_Int_CorB_W", new Vector3(11f, 0f,  -8f), new Vector3(11f, 0f, 24f), k.V2WallIntSolid, k.V2WallIntDoor, Floor2H, new[] { 9.0f, 25.0f });
            count += PlaceModularWall(grpIntWalls, "F2_Int_CorB_E", new Vector3(14f, 0f, -10f), new Vector3(14f, 0f, 24f), k.V2WallIntSolid, k.V2WallIntDoor, Floor2H, new[] { 9.0f, 26.0f });
            count += PlaceWallWithCrawlspace(grpIntWalls, "F2_Int_Sitting_Guest2", new Vector3(14f, 0f, 8f), new Vector3(28f, 0f, 8f), 10.0f, k.V2WallIntSolid, k.V2BeamA, Floor2H);
            count += PlaceModularWall(grpIntWalls, "F2_Int_Guest2_North", new Vector3(14f, 0f, 24f), new Vector3(28f, 0f, 24f), k.V2WallIntSolid, k.V2WallIntDoor, Floor2H, null);

            // Locked East Wing Barrier & Villa1 Interior Rooms
            count += PlaceModularWall(grpLocked, "F2_Lock_BarrierWall", new Vector3(28f, 0f, -10f), new Vector3(28f, 0f, 27f), k.V1WallIntSolid, k.V1WallIntDoor, Floor2H, new[] { 20.0f });
            if (k.V1DoorA != null)
            {
                PlaceScaledPrefab(k.V1DoorA, grpLocked, "DOOR_LockedEastWing_Progression",
                    new Vector3(28.0f, 0f, 10.0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.1f, 1.0f, 1.0f));
                count++;
            }
            count += PlaceModularWall(grpLocked, "F2_Lock_CorE", new Vector3(31f, 0f, -12f), new Vector3(31f, 0f, 32f), k.V1WallIntSolid, k.V1WallIntDoor, Floor2H, new[] { 9.0f, 25.0f, 38.0f });
            count += PlaceModularWall(grpLocked, "F2_Lock_Div1", new Vector3(31f, 0f,   6f), new Vector3(40f, 0f,  6f), k.V1WallIntSolid, k.V1WallIntDoor, Floor2H, null);
            count += PlaceModularWall(grpLocked, "F2_Lock_Div2", new Vector3(31f, 0f,  20f), new Vector3(40f, 0f, 20f), k.V1WallIntSolid, k.V1WallIntDoor, Floor2H, null);

            // Attic Staircase (Villa2_IntStairs_B) rising cleanly from Floor 2 Attic Stair Hall (X=-20..-16, Z=27..35) -> Floor 3!
            if (k.V2IntStairsB != null)
            {
                PlaceScaledPrefab(k.V2IntStairsB, grpDetails, "Attic_Staircase_F2_To_F3",
                    new Vector3(-19.9f, 0f, 27.1f), Quaternion.identity, new Vector3(0.94f, 1.02f, 0.94f));
                count++;
            }

            // Wooden Drop-Down #2 Shaft Frame in Guest Bedroom 2 (X=20, Z=14)
            count += BuildChuteRim(grpDetails, "DropDown2_ShaftRim", new Vector3(20f, 0.08f, 14f), 4.0f, 4.0f, k.V2BeamA);

            // Board up ~80% of Floor 2 exterior windows (1 crooked plank per window, matching Ground Floor)
            count += BoardUpWindowsSinglePlank(grpExtWalls, grpDetails, k.WoodBoardA);

            return count;
        }

        #endregion

        #region FLOOR 3: SMALL ATTIC + DENSE 2x WINDING IMPOSSIBLE LABYRINTH

        private static int BuildFloor3Architecture(Transform root, UpperArchKit k)
        {
            Transform grp = CreateGroup(root, "05_Floor3_Attic_And_Maze_Architecture");
            grp.localPosition = new Vector3(0f, Floor3Y, 0f);

            Transform grpFloors  = CreateGroup(grp, "01_Floors");
            Transform grpCeil    = CreateGroup(grp, "02_Ceilings");
            Transform grpAttic   = CreateGroup(grp, "03_Small_Attic_Core");
            Transform grpMaze    = CreateGroup(grp, "04_Dense_2x_Impossible_Labyrinth");
            Transform grpDetails = CreateGroup(grp, "05_Stairs_Crawlspaces_Drops_Rafters");

            int count = 0;

            // Small Cramped Attic Core (extended North to Z=35 at X=[-24..-12] so Floor 2's Attic Staircase arrives directly inside!)
            RectZone[] atticZones =
            {
                new RectZone(-24f, -12f, 22f, 35f), // Attic Stairwell Landing (aligned 0.00m with Floor 2 Attic Stairs!)
                new RectZone(-20f, -12f, 12f, 22f), // Upper Attic Entry Hall
                new RectZone(-12f,   6f,  6f, 22f), // Main Attic Storage
                new RectZone(-12f,  16f,  2f,  6f), // Narrow Roof Passage
                new RectZone(  6f,  16f,  6f, 18f), // Sealed Room (Tiny Window)
                new RectZone(-16f, -12f, -4f, 12f), // Roof Crawlspace
                new RectZone(-20f,  -4f, -8f,  2f)  // South Roof Pocket (Hidden Ladder)
            };

            // Floor 3 floor cutouts: Attic Staircase arrival from Floor 2 + Drop-Down #1 into Floor 2 Locked Wing!
            RectZone[] f3FloorCutouts =
            {
                new RectZone(-20.0f, -16.0f, 27.0f, 35.0f), // Attic Stairwell opening down to Floor 2
                new RectZone( 33.5f,  37.5f, 11.0f, 15.0f)  // Drop-Down #1 directly into Floor 2 Sealed Child's Room!
            };

            // Floor 3 ceiling cutouts: 3 Maze Staircases rising up into Floor 4 Impossible Maze (NE, SW, NW)!
            RectZone[] f3CeilCutouts =
            {
                new RectZone( 62.0f,  67.0f, 41.0f, 51.0f), // Maze Stairs A (NE)
                new RectZone(-43.0f, -38.0f,-35.0f,-25.0f), // Maze Stairs B (SW)
                new RectZone(-43.0f, -38.0f, 41.0f, 51.0f)  // Maze Stairs C (NW)
            };

            foreach (RectZone z in atticZones)
            {
                count += TileFloorPlane(grpFloors, k.V2FloorTile, z, 0.0f, f3FloorCutouts);
                count += TileFloorPlane(grpCeil,   k.V2FloorTile, z, Floor3H + 0.15f, null);
            }

            // Small Attic Perimeter & Interior Walls (Villa2 interior plaster scaled to tight 4.2m attic height)
            count += PlaceModularWall(grpAttic, "A3_StairW",   new Vector3(-24f, 0f, 22f), new Vector3(-24f, 0f, 35f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_StairN",   new Vector3(-24f, 0f, 35f), new Vector3(-12f, 0f, 35f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_StairE",   new Vector3(-12f, 0f, 22f), new Vector3(-12f, 0f, 35f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_StairS",   new Vector3(-24f, 0f, 22f), new Vector3(-20f, 0f, 22f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_ArrToHal", new Vector3(-20f, 0f, 22f), new Vector3(-12f, 0f, 22f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, new[] { 4.0f });

            count += PlaceModularWall(grpAttic, "A3_Ext_ArrW", new Vector3(-20f, 0f, 12f), new Vector3(-20f, 0f, 22f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_Ext_MainN",new Vector3(-12f, 0f, 22f), new Vector3(  6f, 0f, 22f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_Ext_StepN",new Vector3(  6f, 0f, 18f), new Vector3(  6f, 0f, 22f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_Ext_SealN",new Vector3(  6f, 0f, 18f), new Vector3( 16f, 0f, 18f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_Ext_ArrS", new Vector3(-20f, 0f, 12f), new Vector3(-16f, 0f, 12f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_Ext_CrlW", new Vector3(-16f, 0f,  2f), new Vector3(-16f, 0f, 12f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_Ext_SthW", new Vector3(-20f, 0f, -8f), new Vector3(-20f, 0f,  2f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_Ext_SthS", new Vector3(-20f, 0f, -8f), new Vector3( -4f, 0f, -8f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_Ext_SthE", new Vector3( -4f, 0f, -8f), new Vector3( -4f, 0f,  2f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_Ext_PasS", new Vector3( -4f, 0f,  2f), new Vector3( 16f, 0f,  2f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);

            // ONE small ominous door at X=+16, Z=+4 opening from the Small Attic into the GIANT 2x IMPOSSIBLE LABYRINTH!
            count += PlaceModularWall(grpAttic, "A3_Door_To_ImpossibleMaze", new Vector3(16f, 0f, 2f), new Vector3(16f, 0f, 18f), k.V1WallIntSolid, k.V1WallIntDoor, Floor3H, new[] { 2.0f });

            // Attic Interior Walls + Granny Crawlspace into Sealed Room at X=6, Z=14
            count += PlaceModularWall(grpAttic, "A3_Int_ArrMain",  new Vector3(-12f, 0f, 12f), new Vector3(-12f, 0f, 22f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, new[] { 5.0f });
            count += PlaceModularWall(grpAttic, "A3_Int_MainPass", new Vector3(-12f, 0f,  6f), new Vector3(  6f, 0f,  6f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, new[] { 9.0f });
            count += PlaceModularWall(grpAttic, "A3_Int_PassSeal", new Vector3(  6f, 0f,  6f), new Vector3( 16f, 0f,  6f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, new[] { 5.0f });
            count += PlaceWallWithCrawlspace(grpAttic, "A3_Int_MainSeal_Crawl", new Vector3(6f, 0f, 6f), new Vector3(6f, 0f, 18f), 8.0f, k.V2WallIntSolid, k.V2BeamA, Floor3H);
            count += PlaceModularWall(grpAttic, "A3_Int_ArrCrawl", new Vector3(-16f, 0f, 12f), new Vector3(-12f, 0f, 12f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, new[] { 2.0f });
            count += PlaceModularWall(grpAttic, "A3_Int_CrawlE",   new Vector3(-12f, 0f,  2f), new Vector3(-12f, 0f, 12f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, null);
            count += PlaceModularWall(grpAttic, "A3_Int_CrawlSth", new Vector3(-16f, 0f,  2f), new Vector3(-12f, 0f,  2f), k.V2WallIntSolid, k.V2WallIntDoor, Floor3H, new[] { 2.0f });

            // DENSE 2x IMPOSSIBLE LABYRINTH (24 x 18 @ 5.0m = 120m x 90m) built with REAL Villa1/Villa2 modular walls & floors!
            count += BuildModularDenseMaze(
                grpMaze, grpFloors, grpCeil,
                originX: -48f, originZ: -36f,
                cols: 24, rows: 18, cellSize: 5.0f,
                wallHeight: Floor3H,
                seed: 1337, braidChance: 0.12f,
                excludedRects: new[]
                {
                    new Rect(-21f, -9f, 37f, 32f),  // Protects Small Attic Core
                    new Rect(-25f, 22f, 13f, 14f)   // Protects Attic Stairwell Landing
                },
                entryCell: new Vector2Int(13, 8),
                openWestAtEntry: true,
                innerWallPrefab: k.V1WallIntSolid,
                outerWallPrefab: k.V2BaseStoneB,
                floorTile: k.V2FloorTile,
                floorCutouts: f3FloorCutouts,
                ceilCutouts: f3CeilCutouts);

            // Drop-Down #1 Shaft Rim inside Floor 3 Maze (X=35.5, Z=13.0 -> drops straight into Floor 2 Locked Wing!)
            count += BuildChuteRim(grpDetails, "DropDown1_ShaftRim", new Vector3(35.5f, 0.08f, 13.0f), 4.0f, 4.0f, k.V2BeamA);

            // 3 REAL Villa2_IntStairs_B Staircases rising from Floor 3 Maze -> Floor 4 Impossible Maze (NE, SW, NW)!
            if (k.V2IntStairsB != null)
            {
                float stairScaleY = (Floor4Y - Floor3Y) / 6.0f; // 4.4 / 6.0 = 0.733
                PlaceScaledPrefab(k.V2IntStairsB, grpDetails, "MazeStairs_F3ToF4_A_NE",
                    new Vector3(62.4f, 0f, 42.2f), Quaternion.identity, new Vector3(0.85f, stairScaleY, 0.90f));
                PlaceScaledPrefab(k.V2IntStairsB, grpDetails, "MazeStairs_F3ToF4_B_SW",
                    new Vector3(-42.6f, 0f, -33.8f), Quaternion.identity, new Vector3(0.85f, stairScaleY, 0.90f));
                PlaceScaledPrefab(k.V2IntStairsB, grpDetails, "MazeStairs_F3ToF4_C_NW",
                    new Vector3(-42.6f, 0f, 42.2f), Quaternion.identity, new Vector3(0.85f, stairScaleY, 0.90f));
                count += 3;
            }

            // Attic Timber Ceiling Rafters
            if (k.V2BeamA != null)
            {
                for (float z = 8f; z <= 20f; z += 4f)
                {
                    PlaceScaledPrefab(k.V2BeamA, grpDetails, $"AtticRafter_{z:F0}",
                        new Vector3(-3f, Floor3H - 0.14f, z), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.1f, 1.3f, 4.5f));
                    count++;
                }
            }

            return count;
        }

        #endregion

        #region FLOOR 4: DENSE IMPOSSIBLE 4TH-FLOOR MAZE + SEPARATE EXTERIOR-LINKED WATCHTOWER BELFRY

        private static int BuildFloor4AndBelfryArchitecture(Transform root, UpperArchKit k)
        {
            Transform grp = CreateGroup(root, "06_Floor4_Maze_And_Belfry_Architecture");
            grp.localPosition = new Vector3(0f, Floor4Y, 0f);

            Transform grpFloors = CreateGroup(grp, "01_Floor4_Maze_Floors");
            Transform grpCeil   = CreateGroup(grp, "02_Floor4_Maze_Ceilings");
            Transform grpMaze   = CreateGroup(grp, "03_Dense_Floor4_Impossible_Maze");
            Transform grpBelfry = CreateGroup(grp, "04_Watchtower_Belfry_ExteriorLinked");

            int count = 0;

            // Floor 4 cutouts matching all 3 staircases rising from Floor 3 Maze (NE, SW, NW)
            RectZone[] f4FloorCutouts =
            {
                new RectZone( 62.0f,  67.0f, 41.0f, 51.0f), // Arrival A (NE)
                new RectZone(-43.0f, -38.0f,-35.0f,-25.0f), // Arrival B (SW)
                new RectZone(-43.0f, -38.0f, 41.0f, 51.0f)  // Arrival C (NW)
            };

            // 1. DENSE IMPOSSIBLE 4TH-FLOOR MAZE (23 x 17 @ 5.0m = 115m x 85m, seed 4049)
            //    Completely excludes & isolates the Watchtower Belfry footprint [-26..-10] x [-18..+2]!
            count += BuildModularDenseMaze(
                grpMaze, grpFloors, grpCeil,
                originX: -46f, originZ: -34f,
                cols: 23, rows: 17, cellSize: 5.0f,
                wallHeight: Floor4H,
                seed: 4049, braidChance: 0.14f,
                excludedRects: new[] { new Rect(-26f, -18f, 16f, 20f) },
                entryCell: new Vector2Int(22, 16),
                openWestAtEntry: false,
                innerWallPrefab: k.V2WallIntSolid,
                outerWallPrefab: k.V1WallIntSolid,
                floorTile: k.V2FloorTile,
                floorCutouts: f4FloorCutouts,
                ceilCutouts: null);

            // 2. SEPARATE WATCHTOWER BELFRY — LINKED TO EXTERIOR OF BUILDING (NOT PART OF MAZE!)
            //    Footprint X=[-24..-12], Z=[-14..-2] + Exterior South Belfry Gallery Balcony Z=[-18..-14]
            count += TileFloorPlane(grpBelfry, k.V2FloorTile, new RectZone(-24f, -12f, -14f, -2f), 0.0f, null);
            count += TileFloorPlane(grpBelfry, k.V2FloorTile, new RectZone(-24f, -12f, -14f, -2f), BelfryH + 0.15f, null);

            // Exterior Belfry Gallery Deck (South of Belfry Gallery Door: X=[-24..-12], Z=[-17.5..-14])
            count += TileFloorPlane(grpBelfry, k.V2FloorTile, new RectZone(-24f, -12f, -17.5f, -14f), -0.04f, null);
            count += PlaceHandrailRun(grpBelfry, "BelfryExtGallery_RailS", new Vector3(-24f, 0f, -17.5f), new Vector3(-12f, 0f, -17.5f), k.V2Handrail, k.V2HandrailDM, false);
            count += PlaceHandrailRun(grpBelfry, "BelfryExtGallery_RailW", new Vector3(-24f, 0f, -17.5f), new Vector3(-24f, 0f, -14.0f), k.V2Handrail, k.V2HandrailDM, false);
            count += PlaceHandrailRun(grpBelfry, "BelfryExtGallery_RailE", new Vector3(-12f, 0f, -17.5f), new Vector3(-12f, 0f, -14.0f), k.V2Handrail, k.V2HandrailDM, false);

            // Belfry Chamber Walls: Tall Villa2 windowed walls on W/N/E, and BELFRY GALLERY DOOR on South (Z=-14, X=-18)!
            count += PlaceModularWall(grpBelfry, "Belfry_Wall_West",  new Vector3(-24f, 0f, -14f), new Vector3(-24f, 0f,  -2f), k.V2WallExtWin, k.V2WallExtDoor, BelfryH, null);
            count += PlaceModularWall(grpBelfry, "Belfry_Wall_North", new Vector3(-24f, 0f,  -2f), new Vector3(-12f, 0f,  -2f), k.V2WallExtWin, k.V2WallExtDoor, BelfryH, null);
            count += PlaceModularWall(grpBelfry, "Belfry_Wall_East",  new Vector3(-12f, 0f, -14f), new Vector3(-12f, 0f,  -2f), k.V2WallExtWin, k.V2WallExtDoor, BelfryH, null);
            count += PlaceModularWall(grpBelfry, "Belfry_Wall_South_GalleryDoor",
                new Vector3(-24f, 0f, -14f), new Vector3(-12f, 0f, -14f), k.V2WallExtWin, k.V2WallExtDoor, BelfryH, new[] { 6.0f }); // Center X=-18!

            if (k.V2DoorA != null)
            {
                PlaceScaledPrefab(k.V2DoorA, grpBelfry, "DOOR_Belfry_Gallery_To_Exterior",
                    new Vector3(-18.5f, 0f, -14.0f), Quaternion.identity, new Vector3(1.4f, 1.0f, 1.0f));
                count++;
            }

            // Explicit portal anchor at the Belfry Gallery Door (links to Bungalow_Exterior Watchtower Belfry!)
            GameObject portal = new GameObject("PORTAL_BelfryGalleryDoor_To_Exterior");
            portal.transform.SetParent(grpBelfry, false);
            portal.transform.localPosition = new Vector3(-18.0f, 1.2f, -14.8f);

            // Pitched Belfry Roof Cap (Villa2_Roof_Mid_A)
            if (k.V2RoofMid != null)
            {
                for (float x = -24f; x < -12.1f; x += 4f)
                {
                    PlaceScaledPrefab(k.V2RoofMid, grpBelfry, $"BelfryRoof_S_{x:F0}",
                        new Vector3(x, BelfryH + 0.1f, -14f), Quaternion.identity, new Vector3(1f, 1f, 1.15f));
                    PlaceScaledPrefab(k.V2RoofMid, grpBelfry, $"BelfryRoof_N_{x:F0}",
                        new Vector3(x + 4f, BelfryH + 0.1f, -2f), Quaternion.Euler(0f, 180f, 0f), new Vector3(1f, 1f, 1.15f));
                    count += 2;
                }
            }

            return count;
        }

        #endregion

        #region MODULAR DENSE BRAIDED MAZE BUILDER (REAL VILLA1/VILLA2 PREFABS)

        private static int BuildModularDenseMaze(
            Transform grpWalls,
            Transform grpFloors,
            Transform grpCeil,
            float originX,
            float originZ,
            int cols,
            int rows,
            float cellSize,
            float wallHeight,
            int seed,
            float braidChance,
            Rect[] excludedRects,
            Vector2Int entryCell,
            bool openWestAtEntry,
            GameObject innerWallPrefab,
            GameObject outerWallPrefab,
            GameObject floorTile,
            RectZone[] floorCutouts,
            RectZone[] ceilCutouts)
        {
            bool[,] active  = new bool[cols, rows];
            bool[,] visited = new bool[cols, rows];
            bool[,] wallH   = new bool[cols, rows + 1];
            bool[,] wallV   = new bool[cols + 1, rows];

            for (int x = 0; x < cols; x++)
            {
                for (int y = 0; y < rows; y++)
                {
                    float cx = originX + (x + 0.5f) * cellSize;
                    float cz = originZ + (y + 0.5f) * cellSize;
                    bool excluded = false;
                    if (excludedRects != null)
                    {
                        foreach (Rect r in excludedRects)
                            if (r.Contains(new Vector2(cx, cz))) { excluded = true; break; }
                    }
                    active[x, y] = !excluded;
                }
            }

            for (int x = 0; x < cols; x++)
            {
                for (int y = 0; y < rows; y++)
                {
                    if (!active[x, y]) continue;
                    wallH[x, y]     = true;
                    wallH[x, y + 1] = true;
                    wallV[x, y]     = true;
                    wallV[x + 1, y] = true;
                }
            }

            System.Random rng = new System.Random(seed);
            int sx = Mathf.Clamp(entryCell.x, 0, cols - 1);
            int sy = Mathf.Clamp(entryCell.y, 0, rows - 1);
            if (!active[sx, sy])
            {
                for (int x = 0; x < cols && !active[sx, sy]; x++)
                    for (int y = 0; y < rows && !active[sx, sy]; y++)
                        if (active[x, y]) { sx = x; sy = y; }
            }

            Stack<Vector2Int> stack = new Stack<Vector2Int>();
            visited[sx, sy] = true;
            stack.Push(new Vector2Int(sx, sy));

            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };

            while (stack.Count > 0)
            {
                Vector2Int cur = stack.Peek();
                List<int> dirs = new List<int>(4);
                for (int d = 0; d < 4; d++)
                {
                    int nx = cur.x + dx[d];
                    int ny = cur.y + dy[d];
                    if (nx >= 0 && nx < cols && ny >= 0 && ny < rows && active[nx, ny] && !visited[nx, ny])
                        dirs.Add(d);
                }

                if (dirs.Count == 0) { stack.Pop(); continue; }

                int pick = dirs[rng.Next(dirs.Count)];
                int tx = cur.x + dx[pick];
                int ty = cur.y + dy[pick];

                if (pick == 0) wallV[cur.x + 1, cur.y] = false;
                else if (pick == 1) wallV[cur.x, cur.y] = false;
                else if (pick == 2) wallH[cur.x, cur.y + 1] = false;
                else wallH[cur.x, cur.y] = false;

                visited[tx, ty] = true;
                stack.Push(new Vector2Int(tx, ty));
            }

            // Braid internal walls for eerie chase loops
            for (int x = 0; x < cols; x++)
            {
                for (int y = 0; y < rows; y++)
                {
                    if (!active[x, y]) continue;
                    if (x + 1 < cols && active[x + 1, y] && wallV[x + 1, y] && rng.NextDouble() < braidChance)
                        wallV[x + 1, y] = false;
                    if (y + 1 < rows && active[x, y + 1] && wallH[x, y + 1] && rng.NextDouble() < braidChance)
                        wallH[x, y + 1] = false;
                }
            }

            if (openWestAtEntry && sx >= 0 && sx < cols && sy >= 0 && sy < rows)
                wallV[sx, sy] = false;

            int count = 0;

            // Emit optimized floor & ceiling strips using Villa2_Floor_Mid_A (stretched cleanly per active row run, splitting at cutouts!)
            for (int y = 0; y < rows; y++)
            {
                int runStart = -1;
                for (int x = 0; x <= cols; x++)
                {
                    bool on = x < cols && active[x, y];
                    if (on && runStart < 0) runStart = x;
                    else if (!on && runStart >= 0)
                    {
                        RectZone rz = new RectZone(
                            originX + runStart * cellSize, originX + x * cellSize,
                            originZ + y * cellSize, originZ + (y + 1) * cellSize);
                        count += TileMazeRowOptimized(grpFloors, floorTile, rz, 0.0f, floorCutouts);
                        count += TileMazeRowOptimized(grpCeil,   floorTile, rz, wallHeight + 0.15f, ceilCutouts);
                        runStart = -1;
                    }
                }
            }

            // Emit merged horizontal modular walls (along X)
            for (int y = 0; y <= rows; y++)
            {
                int runStart = -1;
                for (int x = 0; x <= cols; x++)
                {
                    bool w = x < cols && wallH[x, y];
                    if (w && runStart < 0) runStart = x;
                    else if (!w && runStart >= 0)
                    {
                        float wz = originZ + y * cellSize;
                        bool isOuter = (y == 0 || y == rows);
                        count += PlaceMazeWallRun(grpWalls, $"MW_H_{y}_{runStart}",
                            new Vector3(originX + runStart * cellSize, 0f, wz),
                            new Vector3(originX + x * cellSize, 0f, wz),
                            isOuter ? outerWallPrefab : innerWallPrefab, wallHeight);
                        runStart = -1;
                    }
                }
            }

            // Emit merged vertical modular walls (along Z)
            for (int x = 0; x <= cols; x++)
            {
                int runStart = -1;
                for (int y = 0; y <= rows; y++)
                {
                    bool w = y < rows && wallV[x, y];
                    if (w && runStart < 0) runStart = y;
                    else if (!w && runStart >= 0)
                    {
                        float wx = originX + x * cellSize;
                        bool isOuter = (x == 0 || x == cols);
                        count += PlaceMazeWallRun(grpWalls, $"MW_V_{x}_{runStart}",
                            new Vector3(wx, 0f, originZ + runStart * cellSize),
                            new Vector3(wx, 0f, originZ + y * cellSize),
                            isOuter ? outerWallPrefab : innerWallPrefab, wallHeight);
                        runStart = -1;
                    }
                }
            }

            return count;
        }

        private static int PlaceMazeWallRun(Transform parent, string tag, Vector3 start, Vector3 end, GameObject prefab, float targetH)
        {
            Vector3 delta = end - start;
            float totalLen = delta.magnitude;
            if (totalLen < 0.2f || prefab == null) return 0;

            Vector3 dir = delta / totalLen;
            Quaternion rot = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up);
            float scaleY = ComputeScaleY(prefab, targetH);

            // Use up to 10m segments so UVs stay crisp while keeping scene object count super lightweight!
            int count = 0;
            float pos = 0f;
            int seg = 0;
            while (totalLen - pos > 0.15f)
            {
                float step = Mathf.Min(10.0f, totalLen - pos);
                PlaceScaledPrefab(prefab, parent, $"{tag}_{seg++}",
                    start + dir * pos, rot, new Vector3(step / 4.0f, scaleY, 1f));
                pos += step;
                count++;
            }
            return count;
        }

        private static int TileMazeRowOptimized(Transform parent, GameObject floorTile, RectZone zone, float localY, RectZone[] cutouts)
        {
            if (floorTile == null) return 0;
            int count = 0;
            float d = zone.Z1 - zone.Z0;
            // Step in 5m cells (matching maze grid) so cutouts punch cleanly and object count stays low!
            for (float x = zone.X0; x < zone.X1 - 0.1f; x += 5.0f)
            {
                float w = Mathf.Min(5.0f, zone.X1 - x);
                float cx = x + w * 0.5f;
                float cz = zone.Z0 + d * 0.5f;
                if (IsInsideAnyCutout(cx, cz, cutouts)) continue;

                PlaceScaledPrefab(floorTile, parent, $"MTile_{x:F0}_{zone.Z0:F0}",
                    new Vector3(x, localY, zone.Z0 + d), Quaternion.identity, new Vector3(w / 4.0f, 1f, d / 4.0f));
                count++;
            }
            return count;
        }

        #endregion

        #region MODULAR WALL, CRAWLSPACE, RAILING & CHUTE HELPERS

        private static int PlaceModularWall(
            Transform parent, string tag, Vector3 start, Vector3 end,
            GameObject solidPrefab, GameObject doorPrefab, float targetH, float[] doorCenters)
        {
            Vector3 delta = end - start;
            float totalLen = delta.magnitude;
            if (totalLen < 0.2f || solidPrefab == null) return 0;

            Vector3 dir = delta / totalLen;
            Quaternion rot = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up);
            float solidScaleY = ComputeScaleY(solidPrefab, targetH);
            float doorScaleY  = doorPrefab != null ? ComputeScaleY(doorPrefab, targetH) : solidScaleY;

            if (doorCenters == null || doorCenters.Length == 0)
                return FillSolidRun(parent, tag, start, dir, rot, 0f, totalLen, solidPrefab, solidScaleY);

            Array.Sort(doorCenters);
            int placed = 0;
            float cursor = 0f;

            for (int i = 0; i < doorCenters.Length; i++)
            {
                float d0 = Mathf.Max(cursor, doorCenters[i] - 2.0f);
                float d1 = Mathf.Min(totalLen, d0 + 4.0f);

                if (d0 - cursor > 0.15f)
                    placed += FillSolidRun(parent, $"{tag}_S{i}", start, dir, rot, cursor, d0, solidPrefab, solidScaleY);

                float segLen = d1 - d0;
                if (segLen > 0.5f && doorPrefab != null)
                {
                    PlaceScaledPrefab(doorPrefab, parent, $"{tag}_D{i}",
                        start + dir * d0, rot, new Vector3(segLen / 4.0f, doorScaleY, 1f));
                    placed++;
                }
                cursor = d1;
            }

            placed += FillSolidRun(parent, $"{tag}_End", start, dir, rot, cursor, totalLen, solidPrefab, solidScaleY);
            return placed;
        }

        /// <summary>
        /// Builds a modular wall with a genuine low Granny-style crouch crawlspace opening (1.3m wide x 1.25m high)
        /// framed with timber beams — NO full door, crouch-only passage!
        /// </summary>
        private static int PlaceWallWithCrawlspace(
            Transform parent, string tag, Vector3 start, Vector3 end, float crawlCenterDist,
            GameObject solidPrefab, GameObject beamPrefab, float targetH)
        {
            Vector3 delta = end - start;
            float totalLen = delta.magnitude;
            if (totalLen < 2.0f || solidPrefab == null) return 0;

            Vector3 dir = delta / totalLen;
            Quaternion rot = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up);
            float solidScaleY = ComputeScaleY(solidPrefab, targetH);

            float c0 = Mathf.Clamp(crawlCenterDist - 0.65f, 0.5f, totalLen - 1.8f);
            float c1 = c0 + 1.30f;
            float crawlH = 1.25f;

            int count = 0;
            count += FillSolidRun(parent, $"{tag}_L", start, dir, rot, 0f, c0, solidPrefab, solidScaleY);
            count += FillSolidRun(parent, $"{tag}_R", start, dir, rot, c1, totalLen, solidPrefab, solidScaleY);

            // Upper wall lintel above the low crawlspace opening (from Y = 1.25m up to targetH)
            float upperH = targetH - crawlH;
            if (upperH > 0.2f)
            {
                PlaceScaledPrefab(solidPrefab, parent, $"{tag}_CrawlHeader",
                    start + dir * c0 + Vector3.up * crawlH, rot,
                    new Vector3((c1 - c0) / 4.0f, ComputeScaleY(solidPrefab, upperH), 1f));
                count++;
            }

            // Timber lintel beam framing the crawlspace opening
            if (beamPrefab != null)
            {
                PlaceScaledPrefab(beamPrefab, parent, $"{tag}_CrawlTrimTop",
                    start + dir * ((c0 + c1) * 0.5f) + Vector3.up * crawlH, rot * Quaternion.Euler(0f, 90f, 0f),
                    new Vector3(1.1f, 1.1f, 0.36f));
                count++;
            }

            return count;
        }

        private static int FillSolidRun(
            Transform parent, string prefix, Vector3 start, Vector3 dir, Quaternion rot,
            float fromDist, float toDist, GameObject prefab, float scaleY)
        {
            int count = 0;
            float pos = fromDist;
            int seg = 0;
            while (toDist - pos > 0.15f)
            {
                float step = Mathf.Min(4.0f, toDist - pos);
                PlaceScaledPrefab(prefab, parent, $"{prefix}_{seg++}",
                    start + dir * pos, rot, new Vector3(step / 4.0f, scaleY, 1f));
                pos += step;
                count++;
            }
            return count;
        }

        private static int PlaceHandrailRun(
            Transform parent, string tag, Vector3 start, Vector3 end,
            GameObject railPrefab, GameObject damagedPrefab, bool includeDamagedCenter)
        {
            if (railPrefab == null) return 0;
            Vector3 delta = end - start;
            float totalLen = delta.magnitude;
            if (totalLen < 0.3f) return 0;

            Vector3 dir = delta / totalLen;
            Quaternion rot = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up);
            int count = 0;
            float pos = 0f;
            int seg = 0;
            int totalSegs = Mathf.Max(1, Mathf.CeilToInt(totalLen / 4.0f));
            while (totalLen - pos > 0.15f)
            {
                float step = Mathf.Min(4.0f, totalLen - pos);
                bool useDmg = includeDamagedCenter && damagedPrefab != null && seg == totalSegs / 2;
                PlaceScaledPrefab(useDmg ? damagedPrefab : railPrefab, parent, $"{tag}_{seg++}",
                    start + dir * pos, rot, new Vector3(step / 4.0f, 1f, 1f));
                pos += step;
                count++;
            }
            return count;
        }

        private static int BuildChuteRim(Transform parent, string name, Vector3 center, float w, float d, GameObject beamPrefab)
        {
            if (beamPrefab == null) return 0;
            Transform g = CreateGroup(parent, name);
            g.localPosition = center;
            PlaceScaledPrefab(beamPrefab, g, "Rim_N", new Vector3(0f, 0f,  d * 0.5f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.6f, 0.8f, w / 4f));
            PlaceScaledPrefab(beamPrefab, g, "Rim_S", new Vector3(0f, 0f, -d * 0.5f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.6f, 0.8f, w / 4f));
            PlaceScaledPrefab(beamPrefab, g, "Rim_W", new Vector3(-w * 0.5f, 0f, 0f), Quaternion.identity,           new Vector3(0.6f, 0.8f, d / 4f));
            PlaceScaledPrefab(beamPrefab, g, "Rim_E", new Vector3( w * 0.5f, 0f, 0f), Quaternion.identity,           new Vector3(0.6f, 0.8f, d / 4f));
            return 4;
        }

        private static int BoardUpWindowsSinglePlank(Transform extWallsGroup, Transform boardParent, GameObject boardPrefab)
        {
            if (boardPrefab == null) return 0;
            int placed = 0;
            int winIdx = 0;
            Transform boardsGrp = CreateGroup(boardParent, "Boarded_Windows");

            for (int i = 0; i < extWallsGroup.childCount; i++)
            {
                Transform wall = extWallsGroup.GetChild(i);
                GameObject src = PrefabUtility.GetCorrespondingObjectFromSource(wall.gameObject);
                if (src == null || src.name != "Villa2_Wall_Mid_A") continue;

                winIdx++;
                if (winIdx % 5 == 2) continue; // Leave 20% unboarded for eerie moonlight

                float halfW = 2.0f * wall.localScale.x;
                Vector3 centerLocal = wall.localPosition + wall.localRotation * new Vector3(halfW, 0f, 0f);
                Vector3 normalOut = wall.localRotation * Vector3.forward;

                Vector3 pos = centerLocal + normalOut * 0.48f + Vector3.up * 2.55f;
                Quaternion rot = wall.localRotation * Quaternion.Euler(0f, 0f, (winIdx % 2 == 0 ? 7f : -7f));
                PlaceScaledPrefab(boardPrefab, boardsGrp, $"F2_WinBoard_{winIdx}",
                    pos, rot, new Vector3(1.15f * wall.localScale.x, 1.35f, 1.0f));
                placed++;
            }
            return placed;
        }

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
                    if (IsInsideAnyCutout(x + w * 0.5f, z + d * 0.5f, cutouts)) continue;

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
                if (x >= c.X0 && x <= c.X1 && z >= c.Z0 && z <= c.Z1) return true;
            return false;
        }

        private static float ComputeScaleY(GameObject prefab, float targetHeight)
        {
            string n = prefab.name;
            if (n.Contains("Villa2_Base_")) return targetHeight / 4.0f;
            if (n.Contains("Villa1_Wall_")) return targetHeight / 7.0f;
            return targetHeight / 6.0f;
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

        private static void BuildUpperPreviewLights(Transform root)
        {
            Transform grp = CreateGroup(root, "07_UpperFloors_PreviewLights");

            // Floor 2 eerie pools
            AddPointLight(grp, "Light_F2_VoidGallery", new Vector3(-1f, Floor2Y + 4.8f,  1f), 26f, 6.5f, new Color(0.88f, 0.78f, 0.62f));
            AddPointLight(grp, "Light_F2_MasterBed",   new Vector3(-26f,Floor2Y + 4.5f, 10f), 20f, 5.0f, new Color(0.85f, 0.72f, 0.56f));
            AddPointLight(grp, "Light_F2_Study",       new Vector3(-1f, Floor2Y + 4.5f, 17f), 20f, 5.0f, new Color(0.90f, 0.74f, 0.48f));
            AddPointLight(grp, "Light_F2_LockedWing",  new Vector3( 35f,Floor2Y + 4.5f, 13f), 18f, 4.0f, new Color(0.65f, 0.52f, 0.78f));

            // Floor 3 Attic & Dense Maze eerie dim lights
            AddPointLight(grp, "Light_F3_AtticMain",   new Vector3( -3f,Floor3Y + 3.2f, 14f), 20f, 5.0f, new Color(0.92f, 0.72f, 0.42f));
            AddPointLight(grp, "Light_F3_MazeNE",      new Vector3( 62f,Floor3Y + 3.2f, 44f), 24f, 4.5f, new Color(0.68f, 0.55f, 0.82f));
            AddPointLight(grp, "Light_F3_MazeSW",      new Vector3(-40f,Floor3Y + 3.2f,-30f), 24f, 4.5f, new Color(0.68f, 0.55f, 0.82f));

            // Floor 4 Maze & Exterior-Linked Belfry
            AddPointLight(grp, "Light_F4_MazeCenter",  new Vector3( 25f,Floor4Y + 3.2f, 12f), 26f, 4.5f, new Color(0.72f, 0.48f, 0.80f));
            AddPointLight(grp, "Light_F4_Belfry",      new Vector3(-18f,Floor4Y + 4.2f, -8f), 18f, 6.0f, new Color(0.70f, 0.85f, 0.95f));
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

        private static UpperArchKit LoadKit()
        {
            const string v2 = "Assets/Flooded_Grounds/Prefabs/Buildings/Villa2/";
            const string v1 = "Assets/Flooded_Grounds/Prefabs/Buildings/Villa1/";
            const string st = "Assets/Flooded_Grounds/Prefabs/Buildings/Structures1/";

            return new UpperArchKit
            {
                V2WallIntSolid = Load(v2 + "Villa2_Wall_Int_A.prefab"),
                V2WallIntDoor  = Load(v2 + "Villa2_Wall_Int_B.prefab"),
                V2WallExtWin   = Load(v2 + "Villa2_Wall_Mid_A.prefab"),
                V2WallExtDoor  = Load(v2 + "Villa2_Wall_Mid_D.prefab"),
                V2WallExtSolid = Load(v2 + "Villa2_Wall_Mid_E.prefab"),
                V2BaseStoneB   = Load(v2 + "Villa2_Base_Mid_B.prefab"),
                V2FloorTile    = Load(v2 + "Villa2_Floor_Mid_A.prefab"),
                V2IntStairsB   = Load(v2 + "Villa2_IntStairs_B.prefab"),
                V2DoorA        = Load(v2 + "Villa2_Door_A.prefab"),
                V2BeamA        = Load(v2 + "Villa2_Deco_Beam_A.prefab"),
                V2Handrail     = Load(v2 + "Villa2_Deco_Handrail1_Mid_A.prefab"),
                V2HandrailDM   = Load(v2 + "Villa2_Deco_Handrail1_Mid_A_DM.prefab"),
                V2RoofMid      = Load(v2 + "Villa2_Roof_Mid_A.prefab"),

                V1WallIntSolid = Load(v1 + "Villa1_Wall_Int_A.prefab"),
                V1WallIntDoor  = Load(v1 + "Villa1_Wall_Int_B.prefab"),
                V1FloorTile    = Load(v1 + "Villa1_Floor_Mid_A.prefab"),
                V1DoorA        = Load(v1 + "Villa1_Door_A.prefab"),

                WoodBoardA     = Load(st + "Struct_WoodBoard_A.prefab")
            };
        }

        private static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        private static GameObject FindRootByName(Scene scene, string name)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == name) return go;
            return null;
        }

        private static void DestroyChildIfExists(Transform parent, string name)
        {
            Transform c = parent.Find(name);
            if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        #endregion
    }
}
