using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheBungalow.Editor
{
    /// <summary>
    /// Builds free-form, sprawling psychological-horror layouts for BOTH:
    ///   - Floor 1 (Ground Floor): Does NOT follow exterior building shape. Big Living Room right at Front Exit,
    ///     Dining Room, Old Kitchen, Pantry Storage, Store Rooms, One Bedroom, One Washroom, Watchtower Inner Room
    ///     (inside access only), windowless no-outside-access rooms, and a 2-turn identical mirror-corridor labyrinth.
    ///     * Exit 1: Main Front Door (Ground Floor South)
    ///     * Side Door (West): Permanently Locked throughout the game (NOT an exit)
    ///     * Back Door: NOT accessible from Ground Floor!
    ///   - Floor 0 (Basement): Independent underground stone/concrete labyrinth with Stairs from Ground Floor,
    ///     Boiler Room, Generator Room, Workshop, Cold Storage/Wine Cellar, Holding Vault, Flooded Well Cistern,
    ///     a 2-turn identical underground tunnel loop, and:
    ///     * Exit 2: Back Door Escape (Basement North — ONLY accessible from the Basement!)
    ///
    /// Never modifies World_Main.unity or any imported third-party assets.
    /// </summary>
    public static class Phase3GroundFloorBuilder
    {
        private const string InteriorScenePath = "Assets/Scenes/Bungalow_Interior.unity";
        private const float WallHeight = 4.5f;
        private const float WallThickness = 0.28f;
        private const float DoorWidth = 1.9f;
        private const float DoorHeight = 2.65f;

        [MenuItem("TheBungalow/Phase 3/Build Ground Floor & Basement Layouts")]
        public static void BuildMenu()
        {
            BuildGroundFloorAndBasement();
        }

        public static void BuildBatch()
        {
            BuildGroundFloorAndBasement();
        }

        public static void BuildGroundFloorAndBasement()
        {
            if (!File.Exists(InteriorScenePath))
            {
                Debug.LogError($"[Phase3GroundFloorBuilder] '{InteriorScenePath}' not found.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(InteriorScenePath, OpenSceneMode.Single);
            GameObject plansRoot = FindRootByName(scene, "Floor_Plans_SideBySide");
            if (plansRoot == null)
            {
                Debug.LogError("[Phase3GroundFloorBuilder] 'Floor_Plans_SideBySide' not found in Bungalow_Interior.unity.");
                return;
            }

            Transform floor0 = plansRoot.transform.Find("Floor_0_Basement");
            Transform floor1 = plansRoot.transform.Find("Floor_1_GroundFloor");
            if (floor0 == null || floor1 == null)
            {
                Debug.LogError("[Phase3GroundFloorBuilder] Floor_0_Basement or Floor_1_GroundFloor not found.");
                return;
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Material matExitGreen = GetOrCreateMat("Assets/World/Materials/Mat_MarkerMainEntry.mat",  urpLit, new Color(0.15f, 0.88f, 0.32f, 1f), 0.1f, true);
            Material matLockedRed = GetOrCreateMat("Assets/World/Materials/Mat_MarkerLockedDoor.mat", urpLit, new Color(0.92f, 0.16f, 0.16f, 1f), 0.1f, true);
            Material matStairGold = GetOrCreateMat("Assets/World/Materials/Mat_MarkerInfo.mat",       urpLit, new Color(0.95f, 0.78f, 0.18f, 1f), 0.1f, true);

            BuildGroundFloor(floor1, urpLit, matExitGreen, matLockedRed, matStairGold);
            BuildBasement(floor0, urpLit, matExitGreen, matStairGold);

            // Frame Preview Camera to view BOTH Basement (left) and Ground Floor (right) side by side!
            GameObject camGo = FindRootByName(scene, "Preview Camera");
            if (camGo != null)
            {
                Vector3 mid = (floor0.position + floor1.position) * 0.5f;
                camGo.transform.position = mid + new Vector3(0f, 108f, -72f);
                camGo.transform.LookAt(mid + new Vector3(0f, 0f, 10f));
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log("[Phase3GroundFloorBuilder] Built free-form Ground Floor (Exit 1 Front Door, Locked Side Door, NO Back Door) and Basement (Exit 2 Back Door) in Bungalow_Interior.unity.");
        }

        #region GROUND FLOOR (FLOOR 1)

        private static void BuildGroundFloor(Transform floor1, Shader urpLit, Material matExitGreen, Material matLockedRed, Material matStairGold)
        {
            // Expand Drafting Pad slightly so the sprawling free-form layout sits neatly inside (zero overlap with Floor 0/2)
            ResizeDraftingPad(floor1, new Vector3(1f, -0.35f, 10f), new Vector3(72f, 0.4f, 64f), new Vector3(1f, 0.5f, -24.5f));

            // Hide old exterior shell walls & old slabs (completely free-form interior shape!)
            SetChildActive(floor1, "Walls_And_Structure", false);
            SetChildActive(floor1, "Interior_Floor_Slabs", false);

            // Rebuild Entrance/Exit Markers strictly matching the 3-Exit Game Design:
            //   - EXIT 1: Main Front Door (South, Green)
            //   - SIDE DOOR: Permanently Locked throughout the game (West, Red)
            //   - NO Back Door on Ground Floor (moved to Basement!)
            Transform markers = ResetGroup(floor1, "Entrance_Exit_Markers");
            PlaceBeaconMarker(markers, "Exit1_MainFrontDoor", new Vector3(-2f, 0f, -6f), Vector3.back,
                "EXIT 1: FRONT DOOR\n(RUN AHEAD TO ESCAPE)", matExitGreen, new Color(0.25f, 1f, 0.45f));
            PlaceBeaconMarker(markers, "SideDoor_PermanentlyLocked", new Vector3(-32f, 0f, 2f), Vector3.left,
                "SIDE DOOR\n(PERMANENTLY LOCKED)", matLockedRed, new Color(1f, 0.32f, 0.32f));

            Transform layoutRoot = ResetGroup(floor1, "Ground_Floor_Interior_Layout");
            Transform grpWalls  = CreateGroup(layoutRoot, "01_Walls_And_Doorways");
            Transform grpFloors = CreateGroup(layoutRoot, "02_Room_And_Corridor_Floors");
            Transform grpStairs = CreateGroup(layoutRoot, "03_Stairs_Up_And_Basement_Down");
            Transform grpLabels = CreateGroup(layoutRoot, "04_Room_Labels");

            Material matOuterWall = GetOrCreateMat("Assets/World/Materials/Mat_Int_OuterShellWall.mat", urpLit, new Color(0.55f, 0.53f, 0.49f, 1f), 0.06f);
            Material matWall      = GetOrCreateMat("Assets/World/Materials/Mat_Int_WallPlaster.mat",    urpLit, new Color(0.76f, 0.73f, 0.67f, 1f), 0.08f);
            Material matTrim      = GetOrCreateMat("Assets/World/Materials/Mat_Int_DoorFrameWood.mat",  urpLit, new Color(0.28f, 0.19f, 0.13f, 1f), 0.18f);
            Material matCorridor  = GetOrCreateMat("Assets/World/Materials/Mat_Int_CorridorWood.mat",   urpLit, new Color(0.28f, 0.20f, 0.15f, 1f), 0.16f);
            Material matRoomWood  = GetOrCreateMat("Assets/World/Materials/Mat_Int_RoomWood.mat",       urpLit, new Color(0.55f, 0.46f, 0.36f, 1f), 0.14f);
            Material matTile      = GetOrCreateMat("Assets/World/Materials/Mat_Int_TileFloor.mat",      urpLit, new Color(0.45f, 0.49f, 0.47f, 1f), 0.22f);
            Material matStair     = GetOrCreateMat("Assets/World/Materials/Mat_Int_StairWood.mat",      urpLit, new Color(0.32f, 0.21f, 0.14f, 1f), 0.15f);
            Material matNoAccess  = GetOrCreateMat("Assets/World/Materials/Mat_Int_NoOutsideRoom.mat",  urpLit, new Color(0.38f, 0.34f, 0.42f, 1f), 0.10f);

            // =========================================================================================
            // A. FREE-FORM FLOOR ZONES (Asymmetrical sprawling layout — does NOT follow exterior!)
            // =========================================================================================
            // Identical 3.0m-wide Horror Mirror Corridors (2-Turn Disorientation Labyrinth!)
            AddZoneFloor(grpFloors, "Floor_Corridor_A_West",     -15f, -12f,  -6f,  28f, matCorridor);
            AddZoneFloor(grpFloors, "Floor_Corridor_NorthCross", -12f,  10f,  25f,  28f, matCorridor);
            AddZoneFloor(grpFloors, "Floor_Corridor_B_East",      10f,  13f, -10f,  28f, matCorridor);
            AddZoneFloor(grpFloors, "Floor_Corridor_SouthCross",  13f,  28f, -10f,  -7f, matCorridor);
            AddZoneFloor(grpFloors, "Floor_Corridor_C_FarEast",   25f,  28f,  -7f,  22f, matCorridor);
            AddZoneFloor(grpFloors, "Floor_Corridor_UpperCross",  13f,  25f,  19f,  22f, matCorridor);
            AddZoneFloor(grpFloors, "Floor_LockedSidePassage",   -32f, -15f,   0.5f, 3.5f, matCorridor);

            // Main Habitable Rooms
            AddZoneFloor(grpFloors, "Floor_BigLivingRoom",       -12f,  10f,  -6f,   8f, matRoomWood);
            AddZoneFloor(grpFloors, "Floor_DiningRoom",           -2f,  10f,   8f,  19f, matRoomWood);
            AddZoneFloor(grpFloors, "Floor_Bedroom",             -32f, -15f,   3.5f,13f, matRoomWood);
            AddZoneFloor(grpFloors, "Floor_NorthDeadEndGallery", -15f,   4f,  28f,  34f, matRoomWood);

            // Kitchen & Washroom
            AddZoneFloor(grpFloors, "Floor_OldKitchen",           13f,  25f,   8f,  19f, matTile);
            AddZoneFloor(grpFloors, "Floor_Washroom",            -26f, -15f,  13f,  20f, matTile);

            // Windowless / No-Outside-Access Horror Rooms
            AddZoneFloor(grpFloors, "Floor_WatchtowerInner",     -24f, -12f, -14f,  -6f, matNoAccess);
            AddZoneFloor(grpFloors, "Floor_FrontWestSealed",     -32f, -15f,  -6f,   0.5f, matNoAccess);
            AddZoneFloor(grpFloors, "Floor_InnerStoreRoom",      -12f,  -2f,   8f,  19f, matNoAccess);
            AddZoneFloor(grpFloors, "Floor_InnerDarkGallery",    -12f,  10f,  19f,  25f, matNoAccess);
            AddZoneFloor(grpFloors, "Floor_WestStoreRoom",       -26f, -15f,  20f,  28f, matNoAccess);
            AddZoneFloor(grpFloors, "Floor_PantryStorage",        13f,  25f,   0f,   8f, matNoAccess);
            AddZoneFloor(grpFloors, "Floor_EastSealedRoom",       13f,  25f,  -7f,   0f, matNoAccess);
            AddZoneFloor(grpFloors, "Floor_FarEastLinenStore",    28f,  34f,   4f,  19f, matNoAccess);

            // =========================================================================================
            // B. OUTER ENCLOSURE WALLS (FREE-FORM SHAPE — ONLY Front Exit + Permanently Locked Side Door!)
            // =========================================================================================
            // Watchtower protrusion (NO outside porch door!)
            BuildSolidWall(grpWalls, "Ext_Tower_South", new Vector3(-24f, 0f, -14f), new Vector3(-12f, 0f, -14f), matOuterWall);
            BuildSolidWall(grpWalls, "Ext_Tower_West",  new Vector3(-24f, 0f, -14f), new Vector3(-24f, 0f,  -6f), matOuterWall);
            BuildSolidWall(grpWalls, "Ext_Tower_East",  new Vector3(-12f, 0f, -14f), new Vector3(-12f, 0f,  -6f), matOuterWall);

            // Far-West Wing (X = -32, Z = -6..+13) with PERMANENTLY LOCKED SIDE DOOR at Z = +2.0 (dist 8.0 from -6)
            BuildSolidWall(grpWalls, "Ext_FarWest_South", new Vector3(-32f, 0f, -6f), new Vector3(-24f, 0f, -6f), matOuterWall);
            BuildWallWithDoors(grpWalls, "Ext_FarWest_LockedSideDoor",
                new Vector3(-32f, 0f, -6f), new Vector3(-32f, 0f, 13f),
                new[] { 8.0f }, matOuterWall, matTrim);
            BuildSolidWall(grpWalls, "Ext_FarWest_Step",  new Vector3(-32f, 0f, 13f), new Vector3(-26f, 0f, 13f), matOuterWall);

            // Mid-West Wing (X = -26, Z = +13..+28)
            BuildSolidWall(grpWalls, "Ext_MidWest_Wall",  new Vector3(-26f, 0f, 13f), new Vector3(-26f, 0f, 28f), matOuterWall);
            BuildSolidWall(grpWalls, "Ext_MidWest_North", new Vector3(-26f, 0f, 28f), new Vector3(-15f, 0f, 28f), matOuterWall);

            // North Asymmetric Dead-End Gallery (X = -15..+4, Z = +28..+34) — SOLID NORTH WALL (NO Back Door on Ground Floor!)
            BuildSolidWall(grpWalls, "Ext_NorthGal_West",  new Vector3(-15f, 0f, 28f), new Vector3(-15f, 0f, 34f), matOuterWall);
            BuildSolidWall(grpWalls, "Ext_NorthGal_North", new Vector3(-15f, 0f, 34f), new Vector3(  4f, 0f, 34f), matOuterWall);
            BuildSolidWall(grpWalls, "Ext_NorthGal_East",  new Vector3(  4f, 0f, 28f), new Vector3(  4f, 0f, 34f), matOuterWall);

            // North-East Step & Far-East Protrusion (NO Back Door!)
            BuildSolidWall(grpWalls, "Ext_NorthCenter", new Vector3( 4f, 0f, 28f), new Vector3(13f, 0f, 28f), matOuterWall);
            BuildSolidWall(grpWalls, "Ext_CorB_NorthEastStep", new Vector3(13f, 0f, 22f), new Vector3(13f, 0f, 28f), matOuterWall);
            BuildSolidWall(grpWalls, "Ext_UpperEast_North", new Vector3(13f, 0f, 22f), new Vector3(28f, 0f, 22f), matOuterWall);
            BuildSolidWall(grpWalls, "Ext_CorC_NorthStep", new Vector3(28f, 0f, 19f), new Vector3(28f, 0f, 22f), matOuterWall);

            // Far-East Caretaker Storage Wing (X = +28..+34, Z = +4..+19)
            BuildSolidWall(grpWalls, "Ext_FarEastWing_North", new Vector3(28f, 0f, 19f), new Vector3(34f, 0f, 19f), matOuterWall);
            BuildSolidWall(grpWalls, "Ext_FarEastWing_East",  new Vector3(34f, 0f,  4f), new Vector3(34f, 0f, 19f), matOuterWall);
            BuildSolidWall(grpWalls, "Ext_FarEastWing_South", new Vector3(28f, 0f,  4f), new Vector3(34f, 0f,  4f), matOuterWall);

            // South-East Perimeter (X = +28, Z = -10..+4; Z = -10, X = +10..+28; step at X = +10, Z = -10..-6)
            BuildSolidWall(grpWalls, "Ext_SouthEast_East",  new Vector3(28f, 0f, -10f), new Vector3(28f, 0f,  4f), matOuterWall);
            BuildSolidWall(grpWalls, "Ext_SouthEast_South", new Vector3(10f, 0f, -10f), new Vector3(28f, 0f, -10f), matOuterWall);
            BuildSolidWall(grpWalls, "Ext_SouthEast_Step",  new Vector3(10f, 0f, -10f), new Vector3(10f, 0f, -6f), matOuterWall);

            // MAIN FRONT SOUTH WALL (Z = -6, X = -12..+10) with EXIT 1: MAIN FRONT DOOR at X = -2.0 (dist 10.0 from -12)
            BuildWallWithDoors(grpWalls, "Ext_MainFront_SouthExit1",
                new Vector3(-12f, 0f, -6f), new Vector3(10f, 0f, -6f),
                new[] { 10.0f }, matOuterWall, matTrim);

            // =========================================================================================
            // C. INTERIOR LABYRINTH WALLS & FRAMED DOORWAYS
            // =========================================================================================
            // Watchtower interior-only entrance from Corridor A (Z = -6, X = -24..-12, door at X = -13.5 -> dist 10.5)
            BuildWallWithDoors(grpWalls, "Wall_Watchtower_North",
                new Vector3(-24f, 0f, -6f), new Vector3(-12f, 0f, -6f),
                new[] { 10.5f }, matWall, matTrim);

            // CORRIDOR A West Wall (X = -15, Z = -6..+28):
            //   - Locked Side Passage (Z = +2.0 -> dist 8.0)
            //   - Bedroom (Z = +8.5 -> dist 14.5)
            //   - Washroom (Z = +16.5 -> dist 22.5)
            //   - West Store Room (Z = +24.0 -> dist 30.0)
            BuildWallWithDoors(grpWalls, "Wall_CorA_West",
                new Vector3(-15f, 0f, -6f), new Vector3(-15f, 0f, 28f),
                new[] { 8.0f, 14.5f, 22.5f, 30.0f }, matWall, matTrim);

            // CORRIDOR A East Wall (X = -12, Z = -6..+25 — leaves Z=+25..+28 open for Turn 1 into North Cross-Corridor!):
            //   - Big Living Room (Z = +2.0 -> dist 8.0)
            //   - Windowless Inner Store Room (Z = +13.5 -> dist 19.5)
            //   - Inner Dark Gallery (Z = +22.0 -> dist 28.0)
            BuildWallWithDoors(grpWalls, "Wall_CorA_East",
                new Vector3(-12f, 0f, -6f), new Vector3(-12f, 0f, 25f),
                new[] { 8.0f, 19.5f, 28.0f }, matWall, matTrim);

            // West Wing Dividers
            BuildWallWithDoors(grpWalls, "Wall_SidePass_South", new Vector3(-32f, 0f, 0.5f), new Vector3(-15f, 0f, 0.5f), new[] { 8.5f }, matWall, matTrim);
            BuildSolidWall(grpWalls, "Wall_SidePass_North", new Vector3(-32f, 0f, 3.5f), new Vector3(-15f, 0f, 3.5f), matWall);
            BuildWallWithDoors(grpWalls, "Wall_Bed_To_Wash", new Vector3(-26f, 0f, 13f), new Vector3(-15f, 0f, 13f), new[] { 5.5f }, matWall, matTrim);
            BuildSolidWall(grpWalls, "Wall_Wash_To_Store", new Vector3(-26f, 0f, 20f), new Vector3(-15f, 0f, 20f), matWall);

            // Living Room, Dining Room, Inner Store Room & Inner Dark Gallery (X = -12..+10)
            BuildWallWithDoors(grpWalls, "Wall_Living_North", new Vector3(-12f, 0f, 8f), new Vector3(10f, 0f, 8f), new[] { 15.5f }, matWall, matTrim);
            BuildSolidWall(grpWalls, "Wall_InnerStore_To_Dining", new Vector3(-2f, 0f, 8f), new Vector3(-2f, 0f, 19f), matWall);
            BuildWallWithDoors(grpWalls, "Wall_Core_To_DarkGallery", new Vector3(-12f, 0f, 19f), new Vector3(10f, 0f, 19f), new[] { 5.0f, 15.5f }, matWall, matTrim);
            BuildWallWithDoors(grpWalls, "Wall_NorthCross_South", new Vector3(-12f, 0f, 25f), new Vector3(10f, 0f, 25f), new[] { 6.0f, 16.0f }, matWall, matTrim);
            BuildWallWithDoors(grpWalls, "Wall_NorthCross_To_DeadEnd", new Vector3(-15f, 0f, 28f), new Vector3(4f, 0f, 28f), new[] { 9.5f }, matWall, matTrim);

            // CORRIDOR B — IDENTICAL MIRROR TWIN OF CORRIDOR A (X = +10 and X = +13, Z = -10..+28)
            // West wall (X = +10, Z = -6..+25 — leaves Z=+25..+28 open for Turn 2 from North Cross-Corridor!):
            BuildWallWithDoors(grpWalls, "Wall_CorB_West",
                new Vector3(10f, 0f, -6f), new Vector3(10f, 0f, 25f),
                new[] { 8.0f, 19.5f, 28.0f }, matWall, matTrim);

            // East wall (X = +13, Z = -7..+19 — leaves Z=-10..-7 open for South Cross AND Z=+19..+22 open for Upper Cross!):
            //   - Pantry Storage (Z = +4.0 -> dist 11.0 from -7)
            //   - Old Kitchen (Z = +13.5 -> dist 20.5 from -7)
            BuildWallWithDoors(grpWalls, "Wall_CorB_East",
                new Vector3(13f, 0f, -7f), new Vector3(13f, 0f, 19f),
                new[] { 11.0f, 20.5f }, matWall, matTrim);

            // East Wing: Kitchen, Pantry Storage, East Sealed Room, Corridor C & Far-East Caretaker Storage
            BuildWallWithDoors(grpWalls, "Wall_Kitchen_North", new Vector3(13f, 0f, 19f), new Vector3(25f, 0f, 19f), new[] { 6.0f }, matWall, matTrim);
            BuildWallWithDoors(grpWalls, "Wall_Kitchen_To_Pantry", new Vector3(13f, 0f, 8f), new Vector3(25f, 0f, 8f), new[] { 6.0f }, matWall, matTrim);
            BuildSolidWall(grpWalls, "Wall_Pantry_To_Sealed", new Vector3(13f, 0f, 0f), new Vector3(25f, 0f, 0f), matWall);
            BuildSolidWall(grpWalls, "Wall_SouthCross_North", new Vector3(13f, 0f, -7f), new Vector3(25f, 0f, -7f), matWall);

            // CORRIDOR C — 2ND IDENTICAL MIRROR TWIN (X = +25, Z = -7..+19 — leaves Z=-10..-7 and Z=+19..+22 open!):
            //   - East Sealed Room (Z = -3.5 -> dist 3.5 from -7)
            //   - Pantry Storage (Z = +4.0 -> dist 11.0 from -7)
            //   - Old Kitchen (Z = +13.5 -> dist 20.5 from -7)
            BuildWallWithDoors(grpWalls, "Wall_CorC_West",
                new Vector3(25f, 0f, -7f), new Vector3(25f, 0f, 19f),
                new[] { 3.5f, 11.0f, 20.5f }, matWall, matTrim);

            // Corridor C East wall into Far-East Linen/Caretaker Store (X = +28, Z = +4..+19, door at Z = +11.5 -> dist 7.5)
            BuildWallWithDoors(grpWalls, "Wall_CorC_To_FarEastStore",
                new Vector3(28f, 0f, 4f), new Vector3(28f, 0f, 19f),
                new[] { 7.5f }, matWall, matTrim);

            // =========================================================================================
            // D. GRAND STAIRCASE UP TO FLOOR 2 + CELLAR STAIRS DOWN + UNLOCKABLE SHORTCUT FROM BASEMENT!
            // =========================================================================================
            BuildStaircasePlaceholder(grpStairs, "Stairs_Up_To_Floor2", new Vector3(7.0f, 0.1f, 0.5f), steps: 14, width: 2.6f, totalRun: 6.0f, totalRise: 4.4f, matStair);
            PlaceFloorHatchMarker(grpStairs, "Basement_Stairs_Down", new Vector3(3.0f, 0.16f, 5.5f), new Vector3(2.8f, 0.12f, 3.6f), matStairGold);
            PlaceFloorHatchMarker(grpStairs, "Pantry_Drop_To_Basement", new Vector3(19.0f, 0.16f, 4.0f), new Vector3(2.0f, 0.12f, 2.0f), matStairGold);
            PlaceFloorHatchMarker(grpStairs, "Unlockable_Basement_Shortcut_Top", new Vector3(-12.5f, 0.16f, 31.0f), new Vector3(3.0f, 0.12f, 3.8f), matStairGold);

            // =========================================================================================
            // E. CLEAR 3D ROOM & CORRIDOR LABELS
            // =========================================================================================
            Color roomCol = new Color(1f, 0.98f, 0.85f);
            Color hallCol = new Color(0.68f, 0.90f, 1f);
            Color noOutCol = new Color(1f, 0.72f, 0.88f);
            Color goldCol = new Color(1f, 0.84f, 0.35f);

            AddRoomLabel(grpLabels, "BIG LIVING ROOM\n(CENTRAL HUB / FRONT EXIT)", new Vector3(-3.0f, 5.1f,  1.0f), roomCol);
            AddRoomLabel(grpLabels, "STAIRS UP\n(FLOOR 2)",               new Vector3( 7.0f, 5.1f,  3.5f), goldCol);
            AddRoomLabel(grpLabels, "STAIRS DOWN\n(TO BASEMENT)",         new Vector3( 3.0f, 5.1f,  5.5f), goldCol);
            AddRoomLabel(grpLabels, "DINING ROOM",                        new Vector3( 4.0f, 5.1f, 13.5f), roomCol);
            AddRoomLabel(grpLabels, "OLD KITCHEN",                        new Vector3(19.0f, 5.1f, 13.5f), roomCol);
            AddRoomLabel(grpLabels, "BEDROOM\n(PLAYER START)",            new Vector3(-23.5f,5.1f,  8.2f), goldCol);
            AddRoomLabel(grpLabels, "WASHROOM",                           new Vector3(-20.5f,5.1f, 16.5f), roomCol);
            AddRoomLabel(grpLabels, "REAR GALLERY (NO BACK DOOR)\n[BASEMENT SHORTCUT HERE]", new Vector3(-5.5f, 5.1f, 31.0f), goldCol);

            // No-Outside-Access Rooms
            AddRoomLabel(grpLabels, "WATCHTOWER ROOM\n(INSIDE ACCESS ONLY)", new Vector3(-18.0f, 5.1f, -10.0f), noOutCol);
            AddRoomLabel(grpLabels, "SEALED FRONT ROOM\n(NO OUTSIDE ACCESS)",new Vector3(-23.5f, 5.1f,  -2.8f), noOutCol);
            AddRoomLabel(grpLabels, "STORE ROOM\n(NO OUTSIDE ACCESS)",       new Vector3( -7.0f, 5.1f,  13.5f), noOutCol);
            AddRoomLabel(grpLabels, "DARK GALLERY\n(NO OUTSIDE ACCESS)",     new Vector3( -1.0f, 5.1f,  22.0f), noOutCol);
            AddRoomLabel(grpLabels, "WEST STORE\n(NO OUTSIDE ACCESS)",       new Vector3(-20.5f, 5.1f,  24.0f), noOutCol);
            AddRoomLabel(grpLabels, "PANTRY STORAGE\n(HATCH TO BASEMENT)",   new Vector3( 19.0f, 5.1f,   4.0f), noOutCol);
            AddRoomLabel(grpLabels, "SEALED ROOM\n(NO OUTSIDE ACCESS)",      new Vector3( 19.0f, 5.1f,  -3.5f), noOutCol);
            AddRoomLabel(grpLabels, "LINEN STORE\n(NO OUTSIDE ACCESS)",      new Vector3( 31.0f, 5.1f,  11.5f), noOutCol);

            // Identical Mirror Corridors
            AddRoomLabel(grpLabels, "CORRIDOR A",                new Vector3(-13.5f, 5.1f, 11.0f), hallCol);
            AddRoomLabel(grpLabels, "NORTH CROSS HALL",          new Vector3( -1.0f, 5.1f, 26.5f), hallCol);
            AddRoomLabel(grpLabels, "CORRIDOR B\n(MIRROR TWIN)", new Vector3( 11.5f, 5.1f, 11.0f), hallCol);
            AddRoomLabel(grpLabels, "SOUTH CROSS HALL",          new Vector3( 19.0f, 5.1f, -8.5f), hallCol);
            AddRoomLabel(grpLabels, "CORRIDOR C\n(MIRROR TWIN)", new Vector3( 26.5f, 5.1f,  7.0f), hallCol);
            AddRoomLabel(grpLabels, "UPPER CROSS HALL",          new Vector3( 19.0f, 5.1f, 20.5f), hallCol);
        }

        #endregion

        #region BASEMENT (FLOOR 0)

        private static void BuildBasement(Transform floor0, Shader urpLit, Material matExitGreen, Material matStairGold)
        {
            ResizeDraftingPad(floor0, new Vector3(0f, -0.35f, 8f), new Vector3(72f, 0.4f, 70f), new Vector3(0f, 0.5f, -28.5f));

            // Hide old exterior foundation walls & slabs (completely free-form underground horror labyrinth!)
            SetChildActive(floor0, "Walls_And_Structure", false);
            SetChildActive(floor0, "Interior_Floor_Slabs", false);

            // EXIT 2: BASEMENT BACK DOOR ESCAPE (ONLY accessible here in the Basement!)
            Transform markers = ResetGroup(floor0, "Entrance_Exit_Markers");
            PlaceBeaconMarker(markers, "Exit2_BasementBackDoor", new Vector3(-6f, 0f, 34f), Vector3.forward,
                "EXIT 2: BACK DOOR\n(BASEMENT ESCAPE ONLY!)", matExitGreen, new Color(0.25f, 1f, 0.45f));

            Transform layoutRoot = ResetGroup(floor0, "Basement_Interior_Layout");
            Transform grpWalls  = CreateGroup(layoutRoot, "01_Basement_Walls_And_Doorways");
            Transform grpFloors = CreateGroup(layoutRoot, "02_Basement_Floors");
            Transform grpStairs = CreateGroup(layoutRoot, "03_Basement_Stairs_And_Hatches");
            Transform grpLabels = CreateGroup(layoutRoot, "04_Basement_Labels");

            Material matBaseOuter  = GetOrCreateMat("Assets/World/Materials/Mat_Base_OuterStone.mat", urpLit, new Color(0.32f, 0.33f, 0.35f, 1f), 0.05f);
            Material matBaseWall   = GetOrCreateMat("Assets/World/Materials/Mat_Base_ConcreteWall.mat", urpLit, new Color(0.46f, 0.47f, 0.48f, 1f), 0.08f);
            Material matAncientWall= GetOrCreateMat("Assets/World/Materials/Mat_Base_AncientStoneWall.mat", urpLit, new Color(0.26f, 0.23f, 0.21f, 1f), 0.04f);
            Material matAncientFlr = GetOrCreateMat("Assets/World/Materials/Mat_Base_AncientStoneFloor.mat", urpLit, new Color(0.22f, 0.19f, 0.17f, 1f), 0.08f);
            Material matTrim       = GetOrCreateMat("Assets/World/Materials/Mat_Int_DoorFrameWood.mat", urpLit, new Color(0.24f, 0.17f, 0.12f, 1f), 0.15f);
            Material matTunnel     = GetOrCreateMat("Assets/World/Materials/Mat_Base_TunnelFloor.mat", urpLit, new Color(0.20f, 0.22f, 0.24f, 1f), 0.18f);
            Material matRoomStone  = GetOrCreateMat("Assets/World/Materials/Mat_Base_RoomStone.mat", urpLit, new Color(0.36f, 0.37f, 0.39f, 1f), 0.12f);
            Material matCistern    = GetOrCreateMat("Assets/World/Materials/Mat_Base_WetCistern.mat", urpLit, new Color(0.16f, 0.28f, 0.33f, 1f), 0.65f);
            Material matVault      = GetOrCreateMat("Assets/World/Materials/Mat_Base_VaultFloor.mat", urpLit, new Color(0.33f, 0.27f, 0.33f, 1f), 0.10f);
            Material matStair      = GetOrCreateMat("Assets/World/Materials/Mat_Int_StairWood.mat", urpLit, new Color(0.32f, 0.21f, 0.14f, 1f), 0.15f);

            // =========================================================================================
            // A. BASEMENT FLOOR ZONES (Claustrophobic 2-Turn Underground Tunnel Loop + 3 New Upgrades!)
            // =========================================================================================
            // Identical 3.0m-wide Underground Concrete Tunnels
            AddZoneFloor(grpFloors, "Floor_Tunnel_A_West",    -14f, -11f, -10f,  26f, matTunnel);
            AddZoneFloor(grpFloors, "Floor_Tunnel_NorthCross",-11f,   9f,  23f,  26f, matTunnel);
            AddZoneFloor(grpFloors, "Floor_Tunnel_B_East",      9f,  12f, -10f,  26f, matTunnel);
            AddZoneFloor(grpFloors, "Floor_Tunnel_SouthCross",-11f,   9f, -10f,  -7f, matTunnel);
            AddZoneFloor(grpFloors, "Floor_BackExitTunnel",   -10f,  -2f,  26f,  34f, matTunnel);

            // UPGRADE 3: Unlockable Shortcut Stairwell back up to Ground Floor Rear Gallery
            AddZoneFloor(grpFloors, "Floor_ShortcutStairwell",-16f, -11f,  26f,  33f, matTunnel);

            // Underground Rooms
            AddZoneFloor(grpFloors, "Floor_CellarLanding",    -11f,   9f,  -7f,   8f, matRoomStone);
            AddZoneFloor(grpFloors, "Floor_BoilerFurnace",    -11f,   0f,   8f,  23f, matRoomStone);
            AddZoneFloor(grpFloors, "Floor_GeneratorBreaker",   0f,   9f,   8f,  23f, matRoomStone);
            AddZoneFloor(grpFloors, "Floor_WorkshopTools",    -28f, -14f,  -4f,  12f, matRoomStone);
            AddZoneFloor(grpFloors, "Floor_HoldingVault",     -28f, -14f,  12f,  26f, matVault);
            AddZoneFloor(grpFloors, "Floor_ColdStorageCellar", 12f,  28f,  -4f,  10f, matRoomStone);
            AddZoneFloor(grpFloors, "Floor_FloodedWellCistern",12f,  28f,  10f,  26f, matCistern);

            // Narrow raised stone walkway cutting across the partially flooded Well Cistern!
            GameObject walkway = GameObject.CreatePrimitive(PrimitiveType.Cube);
            walkway.name = "Cistern_Raised_Walkway";
            walkway.transform.SetParent(grpFloors, false);
            walkway.transform.localPosition = new Vector3(20f, 0.24f, 18f);
            walkway.transform.localScale = new Vector3(15.6f, 0.24f, 1.8f);
            walkway.GetComponent<MeshRenderer>().sharedMaterial = matRoomStone;

            // UPGRADE 1 & 2: Hidden Old Foundation Passage behind Cold Storage -> Ancient Pre-Mansion Stone Shrine!
            AddZoneFloor(grpFloors, "Floor_HiddenFoundationPassage", 17f, 21f, -11f, -4f, matAncientFlr);
            AddZoneFloor(grpFloors, "Floor_AncientPreMansionShrine", 14f, 28f, -21f,-11f, matAncientFlr);

            // Centered Ancient Stone Altar / Pedestal placeholder inside the pre-mansion shrine
            GameObject altar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            altar.name = "Ancient_Shrine_Altar";
            altar.transform.SetParent(grpFloors, false);
            altar.transform.localPosition = new Vector3(21f, 0.65f, -16f);
            altar.transform.localScale = new Vector3(2.8f, 1.1f, 1.8f);
            altar.GetComponent<MeshRenderer>().sharedMaterial = matAncientWall;

            // =========================================================================================
            // B. BASEMENT OUTER FOUNDATION WALLS (With EXIT 2 Back Door, Shortcut Stairwell & Ancient Shrine)
            // =========================================================================================
            BuildSolidWall(grpWalls, "BaseExt_South", new Vector3(-14f, 0f, -10f), new Vector3(12f, 0f, -10f), matBaseOuter);
            BuildSolidWall(grpWalls, "BaseExt_SW_Step", new Vector3(-14f, 0f, -10f), new Vector3(-14f, 0f, -4f), matBaseOuter);
            BuildSolidWall(grpWalls, "BaseExt_SE_Step", new Vector3( 12f, 0f, -10f), new Vector3( 12f, 0f, -4f), matBaseOuter);

            // West Wing outer walls (X = -28..-14, Z = -4..+26)
            BuildSolidWall(grpWalls, "BaseExt_WestWing_South", new Vector3(-28f, 0f, -4f), new Vector3(-14f, 0f, -4f), matBaseOuter);
            BuildSolidWall(grpWalls, "BaseExt_WestWing_West",  new Vector3(-28f, 0f, -4f), new Vector3(-28f, 0f, 26f), matBaseOuter);
            BuildSolidWall(grpWalls, "BaseExt_WestWing_North", new Vector3(-28f, 0f, 26f), new Vector3(-16f, 0f, 26f), matBaseOuter);

            // UPGRADE 3: Unlockable Shortcut Stairwell enclosure (X = -16..-11, Z = +26..+33)
            BuildSolidWall(grpWalls, "BaseExt_Shortcut_West",  new Vector3(-16f, 0f, 26f), new Vector3(-16f, 0f, 33f), matBaseOuter);
            BuildSolidWall(grpWalls, "BaseExt_Shortcut_North", new Vector3(-16f, 0f, 33f), new Vector3(-11f, 0f, 33f), matBaseOuter);
            BuildSolidWall(grpWalls, "BaseExt_Shortcut_East",  new Vector3(-11f, 0f, 26f), new Vector3(-11f, 0f, 33f), matBaseOuter);
            BuildSolidWall(grpWalls, "BaseExt_Gap_ShortToBack",new Vector3(-11f, 0f, 26f), new Vector3(-10f, 0f, 26f), matBaseOuter);

            // REAR BASEMENT BACK DOOR ESCAPE PASSAGE (X = -10..-2, Z = +26..+34) with EXIT 2 at X = -6.0!
            BuildSolidWall(grpWalls, "BaseExt_BackExit_West", new Vector3(-10f, 0f, 26f), new Vector3(-10f, 0f, 34f), matBaseOuter);
            BuildSolidWall(grpWalls, "BaseExt_BackExit_East", new Vector3( -2f, 0f, 26f), new Vector3( -2f, 0f, 34f), matBaseOuter);
            BuildWallWithDoors(grpWalls, "BaseExt_BackExit2_North",
                new Vector3(-10f, 0f, 34f), new Vector3(-2f, 0f, 34f),
                new[] { 4.0f }, matBaseOuter, matTrim);

            // East Wing outer walls
            BuildSolidWall(grpWalls, "BaseExt_NorthEast",     new Vector3(-2f, 0f, 26f), new Vector3(28f, 0f, 26f), matBaseOuter);
            BuildSolidWall(grpWalls, "BaseExt_EastWing_East", new Vector3(28f, 0f, -4f), new Vector3(28f, 0f, 26f), matBaseOuter);

            // UPGRADE 1: Cold Storage South wall (Z = -4, X = +12..+28) with HIDDEN DOORWAY at X = +19.0 (dist 7.0 from +12)!
            BuildWallWithDoors(grpWalls, "BaseExt_ColdStorage_HiddenDoor",
                new Vector3(12f, 0f, -4f), new Vector3(28f, 0f, -4f),
                new[] { 7.0f }, matBaseOuter, matTrim);

            // UPGRADE 1 & 2: Hidden Foundation Passage (X = +17..+21, Z = -11..-4) & Ancient Pre-Mansion Shrine (X = +14..+28, Z = -21..-11)
            BuildSolidWall(grpWalls, "Ancient_Pass_West",   new Vector3(17f, 0f, -11f), new Vector3(17f, 0f,  -4f), matAncientWall);
            BuildSolidWall(grpWalls, "Ancient_Pass_East",   new Vector3(21f, 0f, -11f), new Vector3(21f, 0f,  -4f), matAncientWall);
            BuildWallWithDoors(grpWalls, "Ancient_Shrine_NorthEntry",
                new Vector3(14f, 0f, -11f), new Vector3(28f, 0f, -11f),
                new[] { 5.0f }, matAncientWall, matTrim); // Doorway at X = +19.0
            BuildSolidWall(grpWalls, "Ancient_Shrine_West", new Vector3(14f, 0f, -21f), new Vector3(14f, 0f, -11f), matAncientWall);
            BuildSolidWall(grpWalls, "Ancient_Shrine_East", new Vector3(28f, 0f, -21f), new Vector3(28f, 0f, -11f), matAncientWall);
            BuildSolidWall(grpWalls, "Ancient_Shrine_South",new Vector3(14f, 0f, -21f), new Vector3(28f, 0f, -21f), matAncientWall);

            // =========================================================================================
            // C. BASEMENT INTERIOR TUNNEL WALLS & DOORWAYS
            // =========================================================================================
            BuildWallWithDoors(grpWalls, "BaseWall_TunA_West",
                new Vector3(-14f, 0f, -4f), new Vector3(-14f, 0f, 26f),
                new[] { 8.0f, 23.0f }, matBaseWall, matTrim);

            BuildWallWithDoors(grpWalls, "BaseWall_TunA_East",
                new Vector3(-11f, 0f, -7f), new Vector3(-11f, 0f, 23f),
                new[] { 8.0f, 22.5f }, matBaseWall, matTrim);

            BuildSolidWall(grpWalls, "BaseWall_Workshop_To_Vault", new Vector3(-28f, 0f, 12f), new Vector3(-14f, 0f, 12f), matBaseWall);

            // Core Dividers (X = -11..+9)
            BuildSolidWall(grpWalls, "BaseWall_SouthCross_North", new Vector3(-11f, 0f, -7f), new Vector3(9f, 0f, -7f), matBaseWall);
            BuildWallWithDoors(grpWalls, "BaseWall_Landing_North", new Vector3(-11f, 0f, 8f), new Vector3(9f, 0f, 8f), new[] { 5.5f, 15.5f }, matBaseWall, matTrim);
            BuildWallWithDoors(grpWalls, "BaseWall_Boiler_To_Gen", new Vector3(0f, 0f, 8f), new Vector3(0f, 0f, 23f), new[] { 7.5f }, matBaseWall, matTrim);
            BuildWallWithDoors(grpWalls, "BaseWall_NorthCross_South", new Vector3(-11f, 0f, 23f), new Vector3(9f, 0f, 23f), new[] { 5.5f, 15.5f }, matBaseWall, matTrim);

            // Doorway from North-West Tunnel A into Unlockable Shortcut Stairwell (Z = +26, X = -16..-11, door at X = -12.8 -> dist 3.2)
            BuildWallWithDoors(grpWalls, "BaseWall_TunA_To_Shortcut",
                new Vector3(-16f, 0f, 26f), new Vector3(-11f, 0f, 26f),
                new[] { 3.2f }, matBaseWall, matTrim);

            // Doorway from North Cross Tunnel into EXIT 2 Back Door Escape Passage (Z = +26, X = -10..-2, door at X = -6 -> dist 4.0)
            BuildWallWithDoors(grpWalls, "BaseWall_NorthCross_To_BackExit",
                new Vector3(-10f, 0f, 26f), new Vector3(-2f, 0f, 26f),
                new[] { 4.0f }, matBaseWall, matTrim);

            // TUNNEL B — IDENTICAL MIRROR TWIN OF TUNNEL A (X = +9 and X = +12)
            BuildWallWithDoors(grpWalls, "BaseWall_TunB_West",
                new Vector3(9f, 0f, -7f), new Vector3(9f, 0f, 23f),
                new[] { 8.0f, 22.5f }, matBaseWall, matTrim);

            BuildWallWithDoors(grpWalls, "BaseWall_TunB_East",
                new Vector3(12f, 0f, -4f), new Vector3(12f, 0f, 26f),
                new[] { 7.0f, 22.0f }, matBaseWall, matTrim);

            BuildWallWithDoors(grpWalls, "BaseWall_Cold_To_Cistern",
                new Vector3(12f, 0f, 10f), new Vector3(28f, 0f, 10f),
                new[] { 8.0f }, matBaseWall, matTrim);

            // =========================================================================================
            // D. STAIRS UP TO GROUND FLOOR + UNLOCKABLE SHORTCUT STAIRS + PANTRY DROP LANDING
            // =========================================================================================
            BuildStaircasePlaceholder(grpStairs, "Stairs_Up_To_GroundFloor", new Vector3(3.0f, 0.1f, 0.5f), steps: 14, width: 2.6f, totalRun: 6.0f, totalRise: 4.4f, matStair);
            BuildStaircasePlaceholder(grpStairs, "Unlockable_Shortcut_Stairs_Up", new Vector3(-13.5f, 0.1f, 27.0f), steps: 12, width: 2.2f, totalRun: 5.2f, totalRise: 4.4f, matStair);
            PlaceFloorHatchMarker(grpStairs, "Landing_From_PantryHatch", new Vector3(19.0f, 0.16f, 4.0f), new Vector3(2.0f, 0.12f, 2.0f), matStairGold);

            // =========================================================================================
            // E. BASEMENT 3D LABELS
            // =========================================================================================
            Color roomCol    = new Color(0.95f, 0.95f, 0.92f);
            Color tunCol     = new Color(0.65f, 0.88f, 1f);
            Color goldCol    = new Color(1f, 0.84f, 0.35f);
            Color exitCol    = new Color(0.35f, 1f, 0.55f);
            Color ancientCol = new Color(1f, 0.65f, 0.45f);

            AddRoomLabel(grpLabels, "CELLAR LANDING\n(PATROL ZONE)", new Vector3( -3.0f, 5.1f,  0.5f), roomCol);
            AddRoomLabel(grpLabels, "STAIRS UP\n(TO GROUND FLOOR)", new Vector3(  3.0f, 5.1f,  3.5f), goldCol);
            AddRoomLabel(grpLabels, "BOILER &\nFURNACE ROOM",       new Vector3( -5.5f, 5.1f, 15.5f), roomCol);
            AddRoomLabel(grpLabels, "GENERATOR &\nBREAKER ROOM",    new Vector3(  4.5f, 5.1f, 15.5f), goldCol);
            AddRoomLabel(grpLabels, "WORKSHOP /\nTOOL ROOM",        new Vector3(-21.0f, 5.1f,  4.0f), roomCol);
            AddRoomLabel(grpLabels, "DARK HOLDING\nVAULT",          new Vector3(-21.0f, 5.1f, 19.0f), new Color(1f, 0.72f, 0.88f));
            AddRoomLabel(grpLabels, "COLD STORAGE /\nWINE CELLAR",  new Vector3( 20.0f, 5.1f,  3.0f), roomCol);
            AddRoomLabel(grpLabels, "FLOODED CISTERN\n(RAISED WALKWAY)", new Vector3(20.0f, 5.1f, 18.0f), tunCol);
            AddRoomLabel(grpLabels, "BACK EXIT TUNNEL\n(EXIT 2)",   new Vector3( -6.0f, 5.1f, 30.0f), exitCol);

            // 3 New Basement Upgrade Labels
            AddRoomLabel(grpLabels, "UNLOCKABLE SHORTCUT\n(UP TO GROUND FLOOR)", new Vector3(-13.5f, 5.1f, 30.0f), goldCol);
            AddRoomLabel(grpLabels, "HIDDEN PASSAGE",               new Vector3( 19.0f, 5.1f, -7.5f), ancientCol);
            AddRoomLabel(grpLabels, "ANCIENT STONE CHAMBER\n(PRE-MANSION SHRINE)", new Vector3(21.0f, 5.1f, -16.0f), ancientCol);

            AddRoomLabel(grpLabels, "TUNNEL A",                     new Vector3(-12.5f, 5.1f,  8.0f), tunCol);
            AddRoomLabel(grpLabels, "NORTH CROSS TUNNEL",           new Vector3( -1.0f, 5.1f, 24.5f), tunCol);
            AddRoomLabel(grpLabels, "TUNNEL B\n(MIRROR TWIN)",      new Vector3( 10.5f, 5.1f,  8.0f), tunCol);
            AddRoomLabel(grpLabels, "SOUTH CROSS TUNNEL",           new Vector3( -1.0f, 5.1f, -8.5f), tunCol);
        }

        #endregion

        #region Shared Geometry & Marker Helpers

        private static void ResizeDraftingPad(Transform floor, Vector3 padCenter, Vector3 padScale, Vector3 labelPos)
        {
            Transform pad = floor.Find("Drafting_Pad");
            if (pad != null)
            {
                pad.localPosition = padCenter;
                pad.localScale = padScale;
            }
            Transform lbl = floor.Find("Floor_Label");
            if (lbl != null)
            {
                lbl.localPosition = labelPos;
            }
        }

        private static void SetChildActive(Transform parent, string name, bool active)
        {
            Transform t = parent.Find(name);
            if (t != null) t.gameObject.SetActive(active);
        }

        private static Transform ResetGroup(Transform parent, string name)
        {
            Transform old = parent.Find(name);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            return CreateGroup(parent, name);
        }

        private static void PlaceBeaconMarker(Transform parent, string name, Vector3 pos, Vector3 outDir, string label, Material mat, Color textColor)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;

            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "Beacon_Post";
            post.transform.SetParent(root.transform, false);
            post.transform.localPosition = new Vector3(0f, 4.4f, 0f);
            post.transform.localScale = new Vector3(0.75f, 4.4f, 0.75f);
            post.GetComponent<MeshRenderer>().sharedMaterial = mat;

            GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shaft.name = "Arrow_Shaft";
            shaft.transform.SetParent(root.transform, false);
            shaft.transform.localPosition = outDir * 1.7f + Vector3.up * 0.45f;
            shaft.transform.localRotation = Quaternion.LookRotation(outDir, Vector3.up);
            shaft.transform.localScale = new Vector3(0.95f, 0.35f, 3.4f);
            shaft.GetComponent<MeshRenderer>().sharedMaterial = mat;

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            head.name = "Arrow_Tip";
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = outDir * 3.6f + Vector3.up * 0.45f;
            head.transform.localRotation = Quaternion.LookRotation(outDir, Vector3.up) * Quaternion.Euler(0f, 45f, 0f);
            head.transform.localScale = new Vector3(1.55f, 0.38f, 1.55f);
            head.GetComponent<MeshRenderer>().sharedMaterial = mat;

            AddRoomLabel(root.transform, label, outDir * 2.4f + Vector3.up * 9.5f, textColor, 46, 0.28f);
        }

        private static void PlaceFloorHatchMarker(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void BuildSolidWall(Transform parent, string name, Vector3 a, Vector3 b, Material mat)
        {
            Vector3 diff = b - a;
            float len = diff.magnitude;
            if (len < 0.05f) return;

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.SetParent(parent, false);
            wall.transform.localPosition = (a + b) * 0.5f + Vector3.up * (WallHeight * 0.5f);
            wall.transform.localRotation = Quaternion.LookRotation(diff.normalized, Vector3.up);
            wall.transform.localScale = new Vector3(WallThickness, WallHeight, len);
            wall.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void BuildWallWithDoors(
            Transform parent,
            string name,
            Vector3 start,
            Vector3 end,
            float[] doorCenterDists,
            Material wallMat,
            Material trimMat)
        {
            Vector3 dir = end - start;
            float totalLen = dir.magnitude;
            if (totalLen < 0.1f) return;
            Vector3 unitDir = dir / totalLen;
            Quaternion rot = Quaternion.LookRotation(unitDir, Vector3.up);

            List<float> sorted = new List<float>(doorCenterDists);
            sorted.Sort();

            float cursor = 0f;
            int segIdx = 0;

            foreach (float center in sorted)
            {
                float d0 = Mathf.Clamp(center - DoorWidth * 0.5f, 0.15f, totalLen - 0.15f);
                float d1 = Mathf.Clamp(center + DoorWidth * 0.5f, 0.15f, totalLen - 0.15f);

                if (d0 - cursor > 0.08f)
                {
                    BuildSegment(parent, $"{name}_Seg{segIdx++}", start + unitDir * cursor, start + unitDir * d0, 0f, WallHeight, WallThickness, rot, wallMat);
                }

                float headerH = WallHeight - DoorHeight;
                if (headerH > 0.05f)
                {
                    BuildSegment(parent, $"{name}_Lintel{segIdx}", start + unitDir * d0, start + unitDir * d1, DoorHeight, headerH, WallThickness, rot, wallMat);
                }

                BuildJamb(parent, $"{name}_JambL{segIdx}", start + unitDir * (d0 + 0.05f), rot, trimMat);
                BuildJamb(parent, $"{name}_JambR{segIdx}", start + unitDir * (d1 - 0.05f), rot, trimMat);
                BuildSegment(parent, $"{name}_TopTrim{segIdx}", start + unitDir * d0, start + unitDir * d1, DoorHeight - 0.08f, 0.10f, WallThickness + 0.06f, rot, trimMat);

                cursor = d1;
            }

            if (totalLen - cursor > 0.08f)
            {
                BuildSegment(parent, $"{name}_Seg{segIdx}", start + unitDir * cursor, end, 0f, WallHeight, WallThickness, rot, wallMat);
            }
        }

        private static void BuildSegment(Transform parent, string name, Vector3 a, Vector3 b, float baseY, float height, float thickness, Quaternion rot, Material mat)
        {
            float len = Vector3.Distance(a, b);
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (a + b) * 0.5f + Vector3.up * (baseY + height * 0.5f);
            go.transform.localRotation = rot;
            go.transform.localScale = new Vector3(thickness, height, len);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void BuildJamb(Transform parent, string name, Vector3 basePos, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = basePos + Vector3.up * (DoorHeight * 0.5f);
            go.transform.localRotation = rot;
            go.transform.localScale = new Vector3(WallThickness + 0.06f, DoorHeight, 0.10f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void AddZoneFloor(Transform parent, string name, float x0, float x1, float z0, float z1, Material mat)
        {
            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = name;
            slab.transform.SetParent(parent, false);
            slab.transform.localPosition = new Vector3((x0 + x1) * 0.5f, 0.08f, (z0 + z1) * 0.5f);
            slab.transform.localScale = new Vector3(x1 - x0, 0.12f, z1 - z0);
            slab.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void BuildStaircasePlaceholder(Transform parent, string name, Vector3 startCenter, int steps, float width, float totalRun, float totalRise, Material mat)
        {
            GameObject stairRoot = new GameObject(name);
            stairRoot.transform.SetParent(parent, false);
            stairRoot.transform.localPosition = startCenter;

            float stepDepth = totalRun / steps;
            float stepHeight = totalRise / steps;

            for (int i = 0; i < steps; i++)
            {
                GameObject step = GameObject.CreatePrimitive(PrimitiveType.Cube);
                step.name = $"Step_{i + 1:00}";
                step.transform.SetParent(stairRoot.transform, false);
                float h = (i + 1) * stepHeight;
                step.transform.localPosition = new Vector3(0f, h * 0.5f, (i + 0.5f) * stepDepth);
                step.transform.localScale = new Vector3(width, h, stepDepth + 0.02f);
                step.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        private static void AddRoomLabel(Transform parent, string text, Vector3 localPos, Color color, int fontSize = 44, float charSize = 0.23f)
        {
            GameObject go = new GameObject("Label_" + text.Replace("\n", "_"));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(84f, 0f, 0f);

            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = fontSize;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            return g.transform;
        }

        private static GameObject FindRootByName(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == name) return root;
            }
            return null;
        }

        private static Material GetOrCreateMat(string path, Shader shader, Color color, float smoothness, bool emissive = false)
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
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * 0.65f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        #endregion
    }
}
