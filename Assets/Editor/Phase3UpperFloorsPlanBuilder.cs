using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheBungalow.Editor
{
    /// <summary>
    /// Builds the greybox Floor Plans for the floors above Ground Floor inside
    /// Assets/Scenes/Bungalow_Interior.unity -> Floor_Plans_SideBySide:
    ///
    /// - Floor_2_SecondFloor (Upper Floor — The Mystery & Vertical Danger Floor, larger than Ground Floor!):
    ///     * Wraps around a LARGE OPEN CENTRAL VOID overlooking the Ground Floor Big Living Room below.
    ///     * Master Bedroom + Upper Bathroom, 2 Guest Bedrooms, Study / Library, Old Family Sitting Room,
    ///       2-turn disorientation mirror corridors, a Locked East Wing, Attic Stairwell Access,
    ///       and EXIT 3: BALCONY JUMP ESCAPE overlooking the exterior.
    ///
    /// - Floor_3_ThirdFloor_Attic (Small Creepy Attic -> Impossible Non-Euclidean Architecture!):
    ///     * Main Attic Storage, Narrow Passage Behind the Roof, Sealed Room With Tiny Window,
    ///       Crawlspace Connecting Two Roof Sections, Hidden Ladder/Trapdoor descending into a secret room
    ///       invisible on Floor 2, AND a tiny doorway opening into THE IMPOSSIBLE ROOM (larger than the entire attic!).
    ///
    /// Does NOT touch World_Main.unity, Floor_0_Basement, Floor_1_GroundFloor, or Bungalow_Interior_Root.
    /// </summary>
    public static class Phase3UpperFloorsPlanBuilder
    {
        private const string InteriorScenePath = "Assets/Scenes/Bungalow_Interior.unity";
        private const float WallHeight    = 4.5f;
        private const float WallThickness = 0.28f;
        private const float DoorWidth     = 1.9f;
        private const float DoorHeight    = 2.65f;

        [MenuItem("TheBungalow/Phase 3/Build Upper Floor (Floor 2) & Attic (Floor 3) Plans")]
        public static void BuildMenu()
        {
            BuildUpperFloorPlans();
        }

        public static void BuildBatch()
        {
            BuildUpperFloorPlans();
        }

        public static void BuildUpperFloorPlans()
        {
            if (!File.Exists(InteriorScenePath))
            {
                Debug.LogError($"[Phase3UpperFloorsPlanBuilder] '{InteriorScenePath}' not found.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(InteriorScenePath, OpenSceneMode.Single);
            GameObject plansRoot = FindRootByName(scene, "Floor_Plans_SideBySide");
            if (plansRoot == null)
            {
                Debug.LogError("[Phase3UpperFloorsPlanBuilder] 'Floor_Plans_SideBySide' not found in Bungalow_Interior.unity.");
                return;
            }

            Transform floor0 = plansRoot.transform.Find("Floor_0_Basement");
            Transform floor1 = plansRoot.transform.Find("Floor_1_GroundFloor");
            Transform floor2 = plansRoot.transform.Find("Floor_2_SecondFloor");
            Transform floor3 = plansRoot.transform.Find("Floor_3_ThirdFloor_Attic");
            Transform floor4 = plansRoot.transform.Find("Floor_4_Tower_Belfry");
            if (floor2 == null || floor3 == null)
            {
                Debug.LogError("[Phase3UpperFloorsPlanBuilder] Floor_2_SecondFloor or Floor_3_ThirdFloor_Attic not found.");
                return;
            }

            // Give generous horizontal spacing so Floor 2, 2x-scale Floor 3 Maze, and Floor 4 Impossible Maze NEVER overlap!
            floor2.localPosition = new Vector3(262f, 0f, 0f);
            floor3.localPosition = new Vector3(390f, 0f, 0f);
            if (floor4 != null) floor4.localPosition = new Vector3(550f, 0f, 0f);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Material matExitGreen = GetOrCreateMat("Assets/World/Materials/Mat_MarkerMainEntry.mat",  urpLit, new Color(0.15f, 0.88f, 0.32f, 1f), 0.1f, true);
            Material matLockedRed = GetOrCreateMat("Assets/World/Materials/Mat_MarkerLockedDoor.mat", urpLit, new Color(0.92f, 0.16f, 0.16f, 1f), 0.1f, true);
            Material matGold      = GetOrCreateMat("Assets/World/Materials/Mat_MarkerInfo.mat",       urpLit, new Color(0.95f, 0.78f, 0.18f, 1f), 0.1f, true);
            Material matCrawlCyan = GetOrCreateMat("Assets/World/Materials/Mat_MarkerCrawlspace.mat", urpLit, new Color(0.12f, 0.92f, 0.92f, 1f), 0.1f, true);
            Material matDropMag   = GetOrCreateMat("Assets/World/Materials/Mat_MarkerDropDown.mat",   urpLit, new Color(0.95f, 0.22f, 0.85f, 1f), 0.1f, true);

            BuildFloor2Plan(floor2, urpLit, matExitGreen, matLockedRed, matGold, matCrawlCyan, matDropMag);
            BuildFloor3AtticPlan(floor3, urpLit, matLockedRed, matGold, matCrawlCyan, matDropMag);
            if (floor4 != null)
            {
                BuildFloor4ImpossibleMazePlan(floor4, urpLit, matGold, matCrawlCyan);
            }

            // Add Granny-style wall crawlspace openings & Drop-Down #2 landing marker onto Floor 0 & Floor 1 plans too!
            AddCrawlspacesAndDropsToLowerFloors(floor0, floor1, matCrawlCyan, matDropMag);

            // Frame Preview Camera over Floor 3 (2x Maze) & Floor 4 (Separate Belfry + Impossible 4th-Floor Maze)
            GameObject camGo = FindRootByName(scene, "Preview Camera");
            if (camGo != null)
            {
                Vector3 mid = floor4 != null ? (floor3.position + floor4.position) * 0.5f : floor3.position;
                camGo.transform.position = mid + new Vector3(10f, 195f, -135f);
                camGo.transform.LookAt(mid + new Vector3(10f, 0f, 10f));
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log("[Phase3UpperFloorsPlanBuilder] Built Floor 2, 2x-Scale Floor 3 Winding Impossible Maze (with 2 staircases up), and Floor 4 (Separate Watchtower Belfry + Impossible 4th-Floor Maze) in Bungalow_Interior.unity.");
        }

        #region FLOOR 2: UPPER FLOOR (LARGER FOOTPRINT + CENTRAL VOID + EXIT 3 BALCONY JUMP)

        private static void BuildFloor2Plan(Transform floor2, Shader urpLit, Material matExitGreen, Material matLockedRed, Material matGold, Material matCrawlCyan, Material matDropMag)
        {
            ResizeDraftingPad(floor2, new Vector3(2f, -0.35f, 10f), new Vector3(84f, 0.4f, 66f), new Vector3(2f, 0.5f, -26.5f));
            SetChildActive(floor2, "Walls_And_Structure", false);
            SetChildActive(floor2, "Interior_Floor_Slabs", false);

            // EXIT 3: BALCONY JUMP ESCAPE overlooking the exterior (South Front Balcony) + Locked Wing Marker
            Transform markers = ResetGroup(floor2, "Entrance_Exit_Markers");
            PlaceBeaconMarker(markers, "Exit3_BalconyJumpEscape", new Vector3(-2f, 0f, -15f), Vector3.back,
                "EXIT 3: BALCONY JUMP\n(ESCAPE FROM UPPER FLOOR!)", matExitGreen, new Color(0.25f, 1f, 0.45f));
            PlaceBeaconMarker(markers, "LockedWing_Gate", new Vector3(28f, 0f, 10f), Vector3.right,
                "LOCKED WING\n(PROGRESSION DOOR)", matLockedRed, new Color(1f, 0.35f, 0.35f));

            Transform layoutRoot = ResetGroup(floor2, "Upper_Floor_2_Plan");
            Transform grpWalls  = CreateGroup(layoutRoot, "01_Walls_And_Doorways");
            Transform grpFloors = CreateGroup(layoutRoot, "02_Floors_And_CentralVoid");
            Transform grpStairs = CreateGroup(layoutRoot, "03_Stairs_And_Railings");
            Transform grpLabels = CreateGroup(layoutRoot, "04_Room_Labels");

            Material matOuterWall = GetOrCreateMat("Assets/World/Materials/Mat_Int_OuterShellWall.mat", urpLit, new Color(0.55f, 0.53f, 0.49f, 1f), 0.06f);
            Material matWall      = GetOrCreateMat("Assets/World/Materials/Mat_Int_WallPlaster.mat",    urpLit, new Color(0.76f, 0.73f, 0.67f, 1f), 0.08f);
            Material matTrim      = GetOrCreateMat("Assets/World/Materials/Mat_Int_DoorFrameWood.mat",  urpLit, new Color(0.28f, 0.19f, 0.13f, 1f), 0.18f);
            Material matCorridor  = GetOrCreateMat("Assets/World/Materials/Mat_Int_CorridorWood.mat",   urpLit, new Color(0.28f, 0.20f, 0.15f, 1f), 0.16f);
            Material matRoomWood  = GetOrCreateMat("Assets/World/Materials/Mat_Int_RoomWood.mat",       urpLit, new Color(0.55f, 0.46f, 0.36f, 1f), 0.14f);
            Material matTile      = GetOrCreateMat("Assets/World/Materials/Mat_Int_TileFloor.mat",      urpLit, new Color(0.45f, 0.49f, 0.47f, 1f), 0.22f);
            Material matLocked    = GetOrCreateMat("Assets/World/Materials/Mat_Int_NoOutsideRoom.mat",  urpLit, new Color(0.38f, 0.30f, 0.42f, 1f), 0.10f);
            Material matBalcony   = GetOrCreateMat("Assets/World/Materials/Mat_FloorPlanPorch.mat",     urpLit, new Color(0.56f, 0.58f, 0.62f, 1f), 0.10f);
            Material matVoid      = GetOrCreateMat("Assets/World/Materials/Mat_UpperFloor_Void.mat",    urpLit, new Color(0.08f, 0.09f, 0.11f, 1f), 0.02f);
            Material matStair     = GetOrCreateMat("Assets/World/Materials/Mat_Int_StairWood.mat",      urpLit, new Color(0.32f, 0.21f, 0.14f, 1f), 0.15f);

            // =========================================================================================
            // A. LARGE INTERNAL VOID OVERLOOKING GROUND FLOOR BIG LIVING ROOM (X=[-10..+8], Z=[-5..+7])
            //    Wrapped on ALL 4 sides by a 3.0m-wide Upper Overlook Gallery with railings!
            // =========================================================================================
            AddZoneFloor(grpFloors, "OPEN_VOID_TO_LIVING_ROOM",  -10f,   8f,  -5f,   7f, matVoid, 0.02f);

            // 4-sided Wraparound Overlook Gallery (X=[-13..+11], Z=[-8..+10] around the central void!)
            AddZoneFloor(grpFloors, "Gallery_South",             -13f,  11f,  -8f,  -5f, matCorridor);
            AddZoneFloor(grpFloors, "Gallery_North",             -13f,  11f,   7f,  10f, matCorridor);
            AddZoneFloor(grpFloors, "Gallery_West",              -13f, -10f,  -5f,   7f, matCorridor);
            AddZoneFloor(grpFloors, "Gallery_East",                8f,  11f,  -5f,   7f, matCorridor);

            // Waist-high wooden overlook balustrades framing all 4 sides of the internal void (vertical danger!)
            BuildRailing(grpStairs, "VoidRail_S", new Vector3(-10f, 0f, -5f), new Vector3(  8f, 0f, -5f), matTrim);
            BuildRailing(grpStairs, "VoidRail_N", new Vector3(-10f, 0f,  7f), new Vector3(  8f, 0f,  7f), matTrim);
            BuildRailing(grpStairs, "VoidRail_W", new Vector3(-10f, 0f, -5f), new Vector3(-10f, 0f,  7f), matTrim);
            BuildRailing(grpStairs, "VoidRail_E", new Vector3(  8f, 0f, -5f), new Vector3(  8f, 0f,  7f), matTrim);

            // =========================================================================================
            // B. OUTER BALCONY (EXIT 3) + MIRROR CORRIDORS + HABITABLE ROOMS + LOCKED EAST WING
            // =========================================================================================
            // Exterior Front Balcony (EXIT 3: Balcony Jump!)
            AddZoneFloor(grpFloors, "Balcony_FrontJumpExit3",    -8f,   4f, -15f,  -8f, matBalcony);
            BuildRailing(grpStairs, "BalcRail_W", new Vector3(-8f, 0f, -15f), new Vector3(-8f, 0f, -8f), matTrim);
            BuildRailing(grpStairs, "BalcRail_E", new Vector3( 4f, 0f, -15f), new Vector3( 4f, 0f, -8f), matTrim);
            BuildRailing(grpStairs, "BalcRail_S", new Vector3(-8f, 0f, -15f), new Vector3( 4f, 0f, -15f), matTrim);

            // Identical 3.0m-wide Upper Mirror Corridors (grows larger than Ground Floor!)
            AddZoneFloor(grpFloors, "UpperCorridor_A_West",     -16f, -13f, -10f,  27f, matCorridor);
            AddZoneFloor(grpFloors, "UpperCorridor_NorthCross", -16f,  28f,  24f,  27f, matCorridor);
            AddZoneFloor(grpFloors, "UpperCorridor_B_East",      11f,  14f, -10f,  24f, matCorridor);

            // West Wing: Master Bedroom + Upper Bathroom + Guest Bedroom 1 + Attic Stairs Landing
            AddZoneFloor(grpFloors, "Floor_GuestBedroom1",      -36f, -16f, -10f,   4f, matRoomWood);
            AddZoneFloor(grpFloors, "Floor_MasterBedroom",      -36f, -16f,   4f,  16f, matRoomWood);
            AddZoneFloor(grpFloors, "Floor_UpperBathroom",      -36f, -24f,  16f,  24f, matTile);
            AddZoneFloor(grpFloors, "Floor_MasterDressing",     -24f, -16f,  16f,  24f, matRoomWood);
            AddZoneFloor(grpFloors, "Floor_AtticStairHall",     -24f, -12f,  27f,  35f, matCorridor);

            // North Core: Study / Library (X=[-13..+11], Z=[+10..+24])
            AddZoneFloor(grpFloors, "Floor_StudyLibrary",       -13f,  11f,  10f,  24f, matRoomWood);

            // East Wing: Old Family Sitting Room + Guest Bedroom 2
            AddZoneFloor(grpFloors, "Floor_FamilySittingRoom",   14f,  28f, -10f,   8f, matRoomWood);
            AddZoneFloor(grpFloors, "Floor_GuestBedroom2",       14f,  28f,   8f,  24f, matRoomWood);

            // LOCKED FAR-EAST WING (X=[+28..+40], Z=[-12..+32] — impossible expansion beyond exterior walls!)
            AddZoneFloor(grpFloors, "Floor_LockedCorridor",      28f,  31f, -12f,  32f, matLocked);
            AddZoneFloor(grpFloors, "Floor_LockedArchive",       31f,  40f, -12f,   6f, matLocked);
            AddZoneFloor(grpFloors, "Floor_LockedChildsRoom",    31f,  40f,   6f,  20f, matLocked);
            AddZoneFloor(grpFloors, "Floor_LockedAtticLadder",   31f,  40f,  20f,  32f, matLocked);

            // =========================================================================================
            // C. OUTER ENCLOSURE & INTERIOR PARTITION WALLS
            // =========================================================================================
            // South outer perimeter (with Balcony Door to EXIT 3 at X=-2, Z=-8!)
            BuildSolidWall(grpWalls, "F2_Ext_SW",        new Vector3(-36f, 0f, -10f), new Vector3(-13f, 0f, -10f), matOuterWall);
            BuildSolidWall(grpWalls, "F2_Ext_SWStep",    new Vector3(-13f, 0f, -10f), new Vector3(-13f, 0f,  -8f), matOuterWall);
            BuildWallWithDoors(grpWalls, "F2_Ext_FrontBalcDoor",
                new Vector3(-13f, 0f, -8f), new Vector3(11f, 0f, -8f), new[] { 11.0f }, matOuterWall, matTrim); // X=-2 -> Exit 3!
            BuildSolidWall(grpWalls, "F2_Ext_SEStep",    new Vector3( 11f, 0f, -10f), new Vector3( 11f, 0f,  -8f), matOuterWall);
            BuildSolidWall(grpWalls, "F2_Ext_SE",        new Vector3( 11f, 0f, -10f), new Vector3( 28f, 0f, -10f), matOuterWall);

            // West outer perimeter
            BuildSolidWall(grpWalls, "F2_Ext_West",      new Vector3(-36f, 0f, -10f), new Vector3(-36f, 0f,  24f), matOuterWall);
            BuildSolidWall(grpWalls, "F2_Ext_NW",        new Vector3(-36f, 0f,  24f), new Vector3(-24f, 0f,  24f), matOuterWall);
            BuildSolidWall(grpWalls, "F2_Ext_AtticW",    new Vector3(-24f, 0f,  24f), new Vector3(-24f, 0f,  35f), matOuterWall);
            BuildSolidWall(grpWalls, "F2_Ext_AtticN",    new Vector3(-24f, 0f,  35f), new Vector3(-12f, 0f,  35f), matOuterWall);
            BuildSolidWall(grpWalls, "F2_Ext_AtticE",    new Vector3(-12f, 0f,  27f), new Vector3(-12f, 0f,  35f), matOuterWall);
            BuildSolidWall(grpWalls, "F2_Ext_NorthMain", new Vector3(-12f, 0f,  27f), new Vector3( 28f, 0f,  27f), matOuterWall);

            // Locked Wing outer perimeter (X=28..40, Z=-12..32)
            BuildSolidWall(grpWalls, "F2_Ext_LockS",     new Vector3( 28f, 0f, -12f), new Vector3( 40f, 0f, -12f), matOuterWall);
            BuildSolidWall(grpWalls, "F2_Ext_LockE",     new Vector3( 40f, 0f, -12f), new Vector3( 40f, 0f,  32f), matOuterWall);
            BuildSolidWall(grpWalls, "F2_Ext_LockN",     new Vector3( 28f, 0f,  32f), new Vector3( 40f, 0f,  32f), matOuterWall);
            BuildSolidWall(grpWalls, "F2_Ext_LockStepN", new Vector3( 28f, 0f,  27f), new Vector3( 28f, 0f,  32f), matOuterWall);
            BuildSolidWall(grpWalls, "F2_Ext_LockStepS", new Vector3( 28f, 0f, -12f), new Vector3( 28f, 0f, -10f), matOuterWall);

            // Interior Corridors & Room Walls
            // Corridor A West wall (X=-16, Z=-10..24): Guest Bed 1 (Z=-3), Master Bed (Z=+10), Dressing/Bath (Z=+20)
            BuildWallWithDoors(grpWalls, "F2_Int_CorA_W", new Vector3(-16f, 0f, -10f), new Vector3(-16f, 0f, 24f), new[] { 7.0f, 20.0f, 30.0f }, matWall, matTrim);
            // Corridor A East wall (X=-13, Z=-8..24): Opening to West Void Gallery (Z=+1) + Door to Study/Library (Z=+17)
            BuildWallWithDoors(grpWalls, "F2_Int_CorA_E", new Vector3(-13f, 0f,  -8f), new Vector3(-13f, 0f, 24f), new[] { 9.0f, 25.0f }, matWall, matTrim);

            // West Wing room dividers
            BuildSolidWall(grpWalls, "F2_Int_Guest1_Master", new Vector3(-36f, 0f,  4f), new Vector3(-16f, 0f,  4f), matWall);
            BuildWallWithDoors(grpWalls, "F2_Int_Master_North", new Vector3(-36f, 0f, 16f), new Vector3(-16f, 0f, 16f), new[] { 6.0f, 16.0f }, matWall, matTrim);
            BuildWallWithDoors(grpWalls, "F2_Int_Bath_Dress",   new Vector3(-24f, 0f, 16f), new Vector3(-24f, 0f, 24f), new[] { 4.0f }, matWall, matTrim);

            // North Gallery -> Study/Library & Attic Stairwell
            BuildWallWithDoors(grpWalls, "F2_Int_Gallery_To_Study", new Vector3(-13f, 0f, 10f), new Vector3(11f, 0f, 10f), new[] { 12.0f }, matWall, matTrim);
            BuildWallWithDoors(grpWalls, "F2_Int_Study_North",      new Vector3(-13f, 0f, 24f), new Vector3(11f, 0f, 24f), new[] { 12.0f }, matWall, matTrim);
            BuildWallWithDoors(grpWalls, "F2_Int_To_AtticHall",     new Vector3(-24f, 0f, 27f), new Vector3(-12f, 0f, 27f), new[] { 6.0f }, matWall, matTrim);

            // Corridor B (Mirror Twin of Corridor A: X=11..14)
            BuildWallWithDoors(grpWalls, "F2_Int_CorB_W", new Vector3(11f, 0f, -8f), new Vector3(11f, 0f, 24f), new[] { 9.0f, 25.0f }, matWall, matTrim);
            BuildWallWithDoors(grpWalls, "F2_Int_CorB_E", new Vector3(14f, 0f,-10f), new Vector3(14f, 0f, 24f), new[] { 9.0f, 26.0f }, matWall, matTrim);
            BuildSolidWall(grpWalls, "F2_Int_Sitting_Guest2", new Vector3(14f, 0f, 8f), new Vector3(28f, 0f, 8f), matWall);
            BuildSolidWall(grpWalls, "F2_Int_Guest2_North",   new Vector3(14f, 0f, 24f), new Vector3(28f, 0f, 24f), matWall);

            // Locked Wing Barrier Wall (X=28, Z=-10..27) with ONE single LOCKED PROGRESSION DOOR at Z=+10 (dist 20)!
            BuildWallWithDoors(grpWalls, "F2_Int_LockedWingDivider", new Vector3(28f, 0f, -10f), new Vector3(28f, 0f, 27f), new[] { 20.0f }, matWall, matTrim);
            // Locked Wing internal corridor & 3 creepy rooms (X=31, Z=-12..32)
            BuildWallWithDoors(grpWalls, "F2_Int_LockCor_E", new Vector3(31f, 0f, -12f), new Vector3(31f, 0f, 32f), new[] { 9.0f, 25.0f, 38.0f }, matWall, matTrim);
            BuildSolidWall(grpWalls, "F2_Int_LockDiv1", new Vector3(31f, 0f,  6f), new Vector3(40f, 0f,  6f), matWall);
            BuildSolidWall(grpWalls, "F2_Int_LockDiv2", new Vector3(31f, 0f, 20f), new Vector3(40f, 0f, 20f), matWall);

            // =========================================================================================
            // D. STAIRS, GRANNY CRAWLSPACES & DROP-DOWN CHUTES (Floor 2)
            // =========================================================================================
            PlaceFloorHatchMarker(grpStairs, "Arrival_From_GroundStairs", new Vector3(3.0f, 0.16f, 8.2f), new Vector3(3.6f, 0.12f, 2.2f), matGold);
            BuildStaircasePlaceholder(grpStairs, "Stairs_Up_To_Attic", new Vector3(-18.0f, 0.1f, 28.0f), 12, 2.4f, 5.8f, 4.4f, matStair);
            PlaceFloorHatchMarker(grpStairs, "LockedWing_HiddenAtticLadder", new Vector3(35.5f, 0.16f, 26.0f), new Vector3(2.0f, 0.12f, 2.0f), matGold);

            // 2 Granny-style wall crawlspaces on Floor 2 (connecting rooms with NO door between them!)
            PlaceCrawlspaceMarker(grpStairs, "Crawl_Guest1_To_Master",  new Vector3(-31f, 0f,  4f), Vector3.forward, "CRAWLSPACE\n(NO DOOR)", matCrawlCyan);
            PlaceCrawlspaceMarker(grpStairs, "Crawl_Sitting_To_Guest2", new Vector3( 24f, 0f,  8f), Vector3.forward, "CRAWLSPACE\n(NO DOOR)", matCrawlCyan);

            // DROP-DOWN #2 (Floor 2 Guest Bedroom 2 -> drops straight down into Ground Floor Old Kitchen!)
            PlaceDropDownMarker(grpStairs, "DropDown2_To_GroundKitchen", new Vector3(20f, 0.18f, 14f), "DROP-DOWN #2\n(TO GROUND KITCHEN!)", matDropMag);
            // Landing spot for DROP-DOWN #1 (falling from Floor 3 Impossible Maze into Floor 2 Locked Wing!)
            PlaceDropDownMarker(grpStairs, "Landing_From_AtticDropDown1", new Vector3(35.5f, 0.18f, 13f), "DROP #1 LANDING\n(FROM ATTIC MAZE)", matDropMag);

            // =========================================================================================
            // E. FLOOR 2 3D LABELS
            // =========================================================================================
            Color roomCol = new Color(1f, 0.98f, 0.85f);
            Color hallCol = new Color(0.68f, 0.90f, 1f);
            Color goldCol = new Color(1f, 0.84f, 0.35f);
            Color lockCol = new Color(1f, 0.58f, 0.72f);

            AddRoomLabel(grpLabels, "OPEN VOID\n(LOOK DOWN AT LIVING ROOM!)", new Vector3(-1.0f, 5.1f,  1.0f), goldCol, 48, 0.25f);
            AddRoomLabel(grpLabels, "UPPER OVERLOOK GALLERY",                new Vector3(-1.0f, 5.1f, -6.5f), hallCol);
            AddRoomLabel(grpLabels, "STUDY / LIBRARY",                       new Vector3(-1.0f, 5.1f, 17.0f), roomCol);
            AddRoomLabel(grpLabels, "MASTER BEDROOM",                        new Vector3(-26.0f,5.1f, 10.0f), roomCol);
            AddRoomLabel(grpLabels, "UPPER BATHROOM",                        new Vector3(-30.0f,5.1f, 20.0f), roomCol);
            AddRoomLabel(grpLabels, "DRESSING ROOM",                         new Vector3(-20.0f,5.1f, 20.0f), roomCol);
            AddRoomLabel(grpLabels, "GUEST BEDROOM 1",                       new Vector3(-26.0f,5.1f, -3.0f), roomCol);
            AddRoomLabel(grpLabels, "FAMILY SITTING ROOM",                   new Vector3( 21.0f,5.1f, -1.0f), roomCol);
            AddRoomLabel(grpLabels, "GUEST BEDROOM 2",                       new Vector3( 21.0f,5.1f, 16.0f), roomCol);
            AddRoomLabel(grpLabels, "STAIRS UP\n(TO ATTIC)",                 new Vector3(-18.0f,5.1f, 31.0f), goldCol);
            AddRoomLabel(grpLabels, "UPPER CORRIDOR A",                      new Vector3(-14.5f,5.1f, 10.0f), hallCol);
            AddRoomLabel(grpLabels, "UPPER CORRIDOR B\n(MIRROR TWIN)",       new Vector3( 12.5f,5.1f, 10.0f), hallCol);
            AddRoomLabel(grpLabels, "NORTH UPPER HALL",                      new Vector3(  4.0f,5.1f, 25.5f), hallCol);
            AddRoomLabel(grpLabels, "LOCKED WING\nARCHIVE",                  new Vector3( 35.5f,5.1f, -3.0f), lockCol);
            AddRoomLabel(grpLabels, "SEALED CHILD'S\nROOM",                  new Vector3( 35.5f,5.1f, 13.0f), lockCol);
            AddRoomLabel(grpLabels, "HIDDEN ATTIC\nLADDER",                  new Vector3( 35.5f,5.1f, 26.0f), lockCol);
        }

        #endregion

        #region FLOOR 3: SMALL ATTIC -> DENSE 2x WINDING IMPOSSIBLE LABYRINTH (ZERO BIG EMPTY SPACES!)

        private static void BuildFloor3AtticPlan(Transform floor3, Shader urpLit, Material matLockedRed, Material matGold, Material matCrawlCyan, Material matDropMag)
        {
            // DOUBLE-SIZED drafting pad (~144m x 106m) packed wall-to-wall with a real twisting maze!
            ResizeDraftingPad(floor3, new Vector3(12f, -0.35f, 8f), new Vector3(144f, 0.4f, 106f), new Vector3(12f, 0.5f, -47.5f));
            SetChildActive(floor3, "Walls_And_Structure", false);
            SetChildActive(floor3, "Interior_Floor_Slabs", false);

            Transform markers = ResetGroup(floor3, "Entrance_Exit_Markers");
            PlaceBeaconMarker(markers, "Door_To_ImpossibleMaze", new Vector3(16f, 0f, 4f), Vector3.right,
                "SMALL ATTIC DOOR\n(ENTERS DENSE 2x IMPOSSIBLE MAZE!)", matGold, new Color(1f, 0.85f, 0.30f));

            Transform layoutRoot = ResetGroup(floor3, "Attic_Floor_3_Plan");
            Transform grpWalls  = CreateGroup(layoutRoot, "01_Attic_And_Maze_Walls");
            Transform grpFloors = CreateGroup(layoutRoot, "02_Attic_And_Maze_Floors");
            Transform grpStairs = CreateGroup(layoutRoot, "03_Attic_Stairs_Crawlspaces_Drops");
            Transform grpLabels = CreateGroup(layoutRoot, "04_Attic_Labels");

            Material matOuterWall  = GetOrCreateMat("Assets/World/Materials/Mat_Int_OuterShellWall.mat",  urpLit, new Color(0.50f, 0.47f, 0.44f, 1f), 0.06f);
            Material matWall       = GetOrCreateMat("Assets/World/Materials/Mat_Int_WallPlaster.mat",     urpLit, new Color(0.66f, 0.62f, 0.56f, 1f), 0.08f);
            Material matTrim       = GetOrCreateMat("Assets/World/Materials/Mat_Int_DoorFrameWood.mat",   urpLit, new Color(0.28f, 0.19f, 0.13f, 1f), 0.18f);
            Material matAtticWood  = GetOrCreateMat("Assets/World/Materials/Mat_Int_RoomWood.mat",        urpLit, new Color(0.46f, 0.38f, 0.29f, 1f), 0.12f);
            Material matCrawl      = GetOrCreateMat("Assets/World/Materials/Mat_Int_CorridorWood.mat",    urpLit, new Color(0.26f, 0.20f, 0.16f, 1f), 0.12f);
            Material matImpossible = GetOrCreateMat("Assets/World/Materials/Mat_Attic_ImpossibleRoom.mat",urpLit, new Color(0.26f, 0.19f, 0.36f, 1f), 0.15f);
            Material matSealed     = GetOrCreateMat("Assets/World/Materials/Mat_Int_NoOutsideRoom.mat",   urpLit, new Color(0.38f, 0.32f, 0.36f, 1f), 0.10f);
            Material matStair      = GetOrCreateMat("Assets/World/Materials/Mat_Int_StairWood.mat",       urpLit, new Color(0.32f, 0.21f, 0.14f, 1f), 0.15f);

            // =========================================================================================
            // A. SMALL CRAMPED ATTIC CORE (X=[-20..+16], Z=[-8..+22]) — Kept intact inside the giant maze!
            // =========================================================================================
            AddZoneFloor(grpFloors, "Floor_AtticStairArrival",   -20f, -12f,  12f,  22f, matCrawl);
            AddZoneFloor(grpFloors, "Floor_MainAtticStorage",    -12f,   6f,   6f,  22f, matAtticWood);
            AddZoneFloor(grpFloors, "Floor_NarrowRoofPassage",   -12f,  16f,   2f,   6f, matCrawl);
            AddZoneFloor(grpFloors, "Floor_SealedTinyWinRoom",     6f,  16f,   6f,  18f, matSealed);
            AddZoneFloor(grpFloors, "Floor_RoofCrawlspace",      -16f, -12f,  -4f,  12f, matCrawl);
            AddZoneFloor(grpFloors, "Floor_SouthRoofPocket",     -20f,  -4f,  -8f,   2f, matAtticWood);

            // Small Attic Perimeter & Interior Walls (with ONE small door at X=+16, Z=+4 opening into the giant maze!)
            BuildSolidWall(grpWalls, "A3_Ext_ArrivalW",  new Vector3(-20f, 0f,  12f), new Vector3(-20f, 0f,  22f), matOuterWall);
            BuildSolidWall(grpWalls, "A3_Ext_ArrivalN",  new Vector3(-20f, 0f,  22f), new Vector3(  6f, 0f,  22f), matOuterWall);
            BuildSolidWall(grpWalls, "A3_Ext_StepN",     new Vector3(  6f, 0f,  18f), new Vector3(  6f, 0f,  22f), matOuterWall);
            BuildSolidWall(grpWalls, "A3_Ext_SealedN",   new Vector3(  6f, 0f,  18f), new Vector3( 16f, 0f,  18f), matOuterWall);
            BuildSolidWall(grpWalls, "A3_Ext_ArrivalS",  new Vector3(-20f, 0f,  12f), new Vector3(-16f, 0f,  12f), matOuterWall);
            BuildSolidWall(grpWalls, "A3_Ext_CrawlW",    new Vector3(-16f, 0f,   2f), new Vector3(-16f, 0f,  12f), matOuterWall);
            BuildSolidWall(grpWalls, "A3_Ext_SouthW",    new Vector3(-20f, 0f,  -8f), new Vector3(-20f, 0f,   2f), matOuterWall);
            BuildSolidWall(grpWalls, "A3_Ext_SouthS",    new Vector3(-20f, 0f,  -8f), new Vector3( -4f, 0f,  -8f), matOuterWall);
            BuildSolidWall(grpWalls, "A3_Ext_SouthE",    new Vector3( -4f, 0f,  -8f), new Vector3( -4f, 0f,   2f), matOuterWall);
            BuildSolidWall(grpWalls, "A3_Ext_PassS",     new Vector3( -4f, 0f,   2f), new Vector3( 16f, 0f,   2f), matOuterWall);
            BuildWallWithDoors(grpWalls, "A3_Ext_EastDoorToMaze", new Vector3(16f, 0f, 2f), new Vector3(16f, 0f, 18f), new[] { 2.0f }, matOuterWall, matTrim);

            BuildWallWithDoors(grpWalls, "A3_Int_Arr_To_Main",   new Vector3(-12f, 0f, 12f), new Vector3(-12f, 0f, 22f), new[] { 5.0f }, matWall, matTrim);
            BuildWallWithDoors(grpWalls, "A3_Int_Main_To_Pass",  new Vector3(-12f, 0f,  6f), new Vector3(  6f, 0f,  6f), new[] { 9.0f }, matWall, matTrim);
            BuildWallWithDoors(grpWalls, "A3_Int_Pass_To_Seal",  new Vector3(  6f, 0f,  6f), new Vector3( 16f, 0f,  6f), new[] { 5.0f }, matWall, matTrim);
            BuildSolidWall(grpWalls, "A3_Int_Main_To_Seal",      new Vector3(  6f, 0f,  6f), new Vector3(  6f, 0f, 18f), matWall);
            BuildWallWithDoors(grpWalls, "A3_Int_Arr_To_Crawl",  new Vector3(-16f, 0f, 12f), new Vector3(-12f, 0f, 12f), new[] { 2.0f }, matWall, matTrim);
            BuildSolidWall(grpWalls, "A3_Int_CrawlE",            new Vector3(-12f, 0f,  2f), new Vector3(-12f, 0f, 12f), matWall);
            BuildWallWithDoors(grpWalls, "A3_Int_Crawl_To_South",new Vector3(-16f, 0f,  2f), new Vector3(-12f, 0f,  2f), new[] { 2.0f }, matWall, matTrim);

            // =========================================================================================
            // B. DENSE 2x RECURSIVE-BACKTRACKER HORROR LABYRINTH (24 x 18 = 432 cells @ 5.0m = 120m x 90m!)
            //    Packs 100% of the space around the small Attic with winding corridors, dead-ends & loops — ZERO big empty spaces!
            // =========================================================================================
            BuildDenseGridMaze(
                grpWalls, grpFloors,
                originX: -48f, originZ: -36f,
                cols: 24, rows: 18, cellSize: 5.0f,
                seed: 1337, braidChance: 0.12f,
                excludedRects: new[] { new Rect(-21f, -9f, 37f, 32f) }, // Keeps Small Attic Core [-20..+16]x[-8..+22] untouched!
                entryCell: new Vector2Int(13, 8), // World X=[17..22], Z=[4..9] right outside the Small Attic Door (16,4)!
                openWestAtEntry: true,
                matFloor: matImpossible, matWall: matWall, matOuterWall: matOuterWall);

            // =========================================================================================
            // C. ATTIC HATCHES, GRANNY CRAWLSPACE, DROP-DOWN #1 & 3 MAZE STAIRCASES UP TO FLOOR 4!
            // =========================================================================================
            PlaceFloorHatchMarker(grpStairs, "Arrival_From_Floor2_AtticStairs", new Vector3(-16f, 0.16f, 17f), new Vector3(2.8f, 0.12f, 4.2f), matGold);
            PlaceFloorHatchMarker(grpStairs, "Hidden_Ladder_To_SecretRoom",     new Vector3(-12f, 0.16f, -3f), new Vector3(2.2f, 0.12f, 2.2f), matGold);
            PlaceCrawlspaceMarker(grpStairs, "Crawl_Attic_To_SealedRoom",       new Vector3(  6f, 0f,    14f), Vector3.right, "CRAWLSPACE\n(NO DOOR)", matCrawlCyan);

            // DROP-DOWN #1 buried deep inside the East side of the dense maze -> drops into Floor 2's Locked Wing!
            PlaceDropDownMarker(grpStairs, "DropDown1_To_Floor2LockedWing",     new Vector3( 34.5f, 0.18f, 1.5f), "DROP-DOWN #1\n(TO FLOOR 2 LOCKED WING!)", matDropMag);

            // 3 STAIRCASES RISING UP FROM FLOOR 3 MAZE INTO THE IMPOSSIBLE 4TH-FLOOR MAZE!
            BuildStaircasePlaceholder(grpStairs, "MazeStairs_UpA_NE",           new Vector3( 64.5f, 0.1f, 44.0f), 10, 2.4f, 4.2f, 4.4f, matStair);
            BuildStaircasePlaceholder(grpStairs, "MazeStairs_UpB_SW",           new Vector3(-40.5f, 0.1f,-32.0f), 10, 2.4f, 4.2f, 4.4f, matStair);
            BuildStaircasePlaceholder(grpStairs, "MazeStairs_UpC_NW",           new Vector3(-40.5f, 0.1f, 44.0f), 10, 2.4f, 4.2f, 4.4f, matStair);

            Color roomCol = new Color(1f, 0.98f, 0.85f);
            Color hallCol = new Color(0.68f, 0.90f, 1f);
            Color goldCol = new Color(1f, 0.84f, 0.35f);
            Color impCol  = new Color(0.85f, 0.65f, 1f);

            AddRoomLabel(grpLabels, "ATTIC STAIRS\nLANDING",            new Vector3(-16f, 5.1f, 17f), goldCol);
            AddRoomLabel(grpLabels, "MAIN ATTIC\nSTORAGE",              new Vector3( -3f, 5.1f, 14f), roomCol);
            AddRoomLabel(grpLabels, "SEALED ROOM\n(TINY WINDOW)",       new Vector3( 11f, 5.1f, 12f), new Color(1f, 0.65f, 0.75f));
            AddRoomLabel(grpLabels, "HIDDEN LADDER DOWN",               new Vector3(-12f, 5.1f, -3f), goldCol);
            AddRoomLabel(grpLabels, "STAIRS UP A\n(TO 4TH FLOOR MAZE)", new Vector3( 64.5f, 5.2f, 46.5f), goldCol);
            AddRoomLabel(grpLabels, "STAIRS UP B\n(TO 4TH FLOOR MAZE)", new Vector3(-40.5f, 5.2f,-29.5f), goldCol);
            AddRoomLabel(grpLabels, "STAIRS UP C\n(TO 4TH FLOOR MAZE)", new Vector3(-40.5f, 5.2f, 46.5f), goldCol);
            AddRoomLabel(grpLabels, "DENSE 2x IMPOSSIBLE LABYRINTH",    new Vector3( 44f, 5.4f, 26f), impCol, 52, 0.30f);
        }

        #endregion

        #region FLOOR 4: SEPARATE WATCHTOWER BELFRY + DENSE IMPOSSIBLE 4TH-FLOOR MAZE!

        private static void BuildFloor4ImpossibleMazePlan(Transform floor4, Shader urpLit, Material matGold, Material matCrawlCyan)
        {
            ResizeDraftingPad(floor4, new Vector3(12f, -0.35f, 8f), new Vector3(140f, 0.4f, 102f), new Vector3(12f, 0.5f, -45.5f));
            SetChildActive(floor4, "Walls_And_Structure", true);
            SetChildActive(floor4, "Interior_Floor_Slabs", true);

            // Hide any stray Rear_Needle_Tower roof cap piece inside Floor 4 so ONLY the clean Watchtower Belfry remains separate!
            Transform oldWalls = floor4.Find("Walls_And_Structure");
            if (oldWalls != null)
            {
                Transform rearGrp = oldWalls.Find("06_Rear_Mansard_Wing_NeedleTower_And_Well");
                if (rearGrp != null) rearGrp.gameObject.SetActive(false);
            }

            Transform layoutRoot = ResetGroup(floor4, "Impossible_Floor_4_Maze_Plan");
            Transform grpWalls  = CreateGroup(layoutRoot, "01_Floor4_Maze_Walls");
            Transform grpFloors = CreateGroup(layoutRoot, "02_Floor4_Maze_Floors");
            Transform grpStairs = CreateGroup(layoutRoot, "03_Floor4_Stairs_And_Crawlspaces");
            Transform grpLabels = CreateGroup(layoutRoot, "04_Floor4_Labels");

            Material matOuterWall = GetOrCreateMat("Assets/World/Materials/Mat_Int_OuterShellWall.mat",  urpLit, new Color(0.45f, 0.42f, 0.48f, 1f), 0.06f);
            Material matWall      = GetOrCreateMat("Assets/World/Materials/Mat_Int_WallPlaster.mat",     urpLit, new Color(0.60f, 0.56f, 0.62f, 1f), 0.08f);
            Material matMaze4     = GetOrCreateMat("Assets/World/Materials/Mat_Floor4_ImpossibleMaze.mat",urpLit, new Color(0.30f, 0.16f, 0.34f, 1f), 0.14f);

            // =========================================================================================
            // DENSE IMPOSSIBLE 4TH-FLOOR LABYRINTH (23 x 17 = 391 cells @ 5.0m = 115m x 85m — ZERO big empty spaces!)
            // Completely excludes & isolates the real Watchtower Belfry [-26..-10] x [-18..+2] so it is NOT part of the maze!
            // =========================================================================================
            BuildDenseGridMaze(
                grpWalls, grpFloors,
                originX: -46f, originZ: -34f,
                cols: 23, rows: 17, cellSize: 5.0f,
                seed: 4049, braidChance: 0.14f,
                excludedRects: new[] { new Rect(-26f, -18f, 16f, 20f) }, // Isolates Watchtower Belfry cleanly!
                entryCell: new Vector2Int(22, 16), // Starts at NE Stair Arrival A
                openWestAtEntry: false,
                matFloor: matMaze4, matWall: matWall, matOuterWall: matOuterWall);

            // Matching Stair Arrival Markers for all 3 Floor 3 -> Floor 4 Maze Staircases!
            PlaceFloorHatchMarker(grpStairs, "Arrival_MazeStairsA_NE", new Vector3( 64.5f, 0.18f, 46.5f), new Vector3(2.8f, 0.14f, 3.8f), matGold);
            PlaceFloorHatchMarker(grpStairs, "Arrival_MazeStairsB_SW", new Vector3(-40.5f, 0.18f,-29.5f), new Vector3(2.8f, 0.14f, 3.8f), matGold);
            PlaceFloorHatchMarker(grpStairs, "Arrival_MazeStairsC_NW", new Vector3(-40.5f, 0.18f, 46.5f), new Vector3(2.8f, 0.14f, 3.8f), matGold);
            PlaceCrawlspaceMarker(grpStairs, "Crawl_Floor4_Shortcut",  new Vector3( 29.0f, 0f,    16.0f), Vector3.forward, "CRAWLSPACE\n(MAZE SHORTCUT)", matCrawlCyan);

            Color impCol  = new Color(0.92f, 0.58f, 1f);
            Color goldCol = new Color(1f, 0.84f, 0.35f);
            AddRoomLabel(grpLabels, "WATCHTOWER BELFRY\n(SEPARATE — NOT PART OF MAZE!)", new Vector3(-18f, 8.5f, -6f), new Color(0.45f, 0.95f, 1f), 46, 0.25f);
            AddRoomLabel(grpLabels, "STAIRS DOWN A\n(TO FLOOR 3)", new Vector3( 64.5f, 5.2f, 46.5f), goldCol);
            AddRoomLabel(grpLabels, "STAIRS DOWN B\n(TO FLOOR 3)", new Vector3(-40.5f, 5.2f,-29.5f), goldCol);
            AddRoomLabel(grpLabels, "STAIRS DOWN C\n(TO FLOOR 3)", new Vector3(-40.5f, 5.2f, 46.5f), goldCol);
            AddRoomLabel(grpLabels, "DENSE IMPOSSIBLE 4TH-FLOOR MAZE", new Vector3(30f, 5.4f, 14f), impCol, 52, 0.30f);
        }

        /// <summary>
        /// Generates a dense, deterministic, guaranteed-solvable braided labyrinth filling 100% of a grid
        /// (excluding any protected core rects like the Small Attic or Separate Watchtower Belfry) with ZERO big empty voids!
        /// </summary>
        private static void BuildDenseGridMaze(
            Transform grpWalls,
            Transform grpFloors,
            float originX,
            float originZ,
            int cols,
            int rows,
            float cellSize,
            int seed,
            float braidChance,
            Rect[] excludedRects,
            Vector2Int entryCell,
            bool openWestAtEntry,
            Material matFloor,
            Material matWall,
            Material matOuterWall)
        {
            bool[,] active  = new bool[cols, rows];
            bool[,] visited = new bool[cols, rows];
            // Walls: wallH[x, y] is wall on South edge of cell (x, y); wallV[x, y] is wall on West edge of cell (x, y)
            bool[,] wallH = new bool[cols, rows + 1];
            bool[,] wallV = new bool[cols + 1, rows];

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

            // Initialize all walls around active cells to solid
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

            // Recursive-backtracker DFS carving dense winding corridors across 100% of active cells!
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

                if (dirs.Count == 0)
                {
                    stack.Pop();
                    continue;
                }

                int pick = dirs[rng.Next(dirs.Count)];
                int tx = cur.x + dx[pick];
                int ty = cur.y + dy[pick];

                if (pick == 0) wallV[cur.x + 1, cur.y] = false;      // East
                else if (pick == 1) wallV[cur.x, cur.y] = false;     // West
                else if (pick == 2) wallH[cur.x, cur.y + 1] = false; // North
                else wallH[cur.x, cur.y] = false;                    // South

                visited[tx, ty] = true;
                stack.Push(new Vector2Int(tx, ty));
            }

            // Braid ~12-14% of internal walls to create eerie horror chase loops (not just 1-way dead ends)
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

            // Open the entry wall connecting to the Small Attic Door if requested
            if (openWestAtEntry && sx >= 0 && sx < cols && sy >= 0 && sy < rows)
            {
                wallV[sx, sy] = false;
            }

            // Emit merged horizontal floor strips per row (super clean & lightweight!)
            for (int y = 0; y < rows; y++)
            {
                int runStart = -1;
                for (int x = 0; x <= cols; x++)
                {
                    bool on = x < cols && active[x, y];
                    if (on && runStart < 0) runStart = x;
                    else if (!on && runStart >= 0)
                    {
                        AddZoneFloor(grpFloors, $"MazeFlr_R{y}_{runStart}",
                            originX + runStart * cellSize, originX + x * cellSize,
                            originZ + y * cellSize, originZ + (y + 1) * cellSize, matFloor);
                        runStart = -1;
                    }
                }
            }

            // Emit merged horizontal walls (along X)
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
                        BuildSolidWall(grpWalls, $"MazeWH_{y}_{runStart}",
                            new Vector3(originX + runStart * cellSize, 0f, wz),
                            new Vector3(originX + x * cellSize, 0f, wz),
                            isOuter ? matOuterWall : matWall);
                        runStart = -1;
                    }
                }
            }

            // Emit merged vertical walls (along Z)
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
                        BuildSolidWall(grpWalls, $"MazeWV_{x}_{runStart}",
                            new Vector3(wx, 0f, originZ + runStart * cellSize),
                            new Vector3(wx, 0f, originZ + y * cellSize),
                            isOuter ? matOuterWall : matWall);
                        runStart = -1;
                    }
                }
            }
        }

        #endregion

        private static void AddCrawlspacesAndDropsToLowerFloors(Transform floor0, Transform floor1, Material matCrawlCyan, Material matDropMag)
        {
            if (floor0 != null)
            {
                Transform grp0 = ResetGroup(floor0, "Granny_Crawlspaces");
                PlaceCrawlspaceMarker(grp0, "Crawl_Workshop_To_Vault",  new Vector3(-21f, 0f, 12f), Vector3.forward, "CRAWLSPACE\n(NO DOOR)", matCrawlCyan);
                PlaceCrawlspaceMarker(grp0, "Crawl_Cold_To_Cistern",    new Vector3( 20f, 0f, 10f), Vector3.forward, "CRAWLSPACE\n(NO DOOR)", matCrawlCyan);
            }
            if (floor1 != null)
            {
                Transform grp1 = ResetGroup(floor1, "Granny_Crawlspaces_And_DropLanding");
                PlaceCrawlspaceMarker(grp1, "Crawl_Wash_To_WestStore",  new Vector3(-20f, 0f, 20f), Vector3.forward, "CRAWLSPACE\n(NO DOOR)", matCrawlCyan);
                PlaceCrawlspaceMarker(grp1, "Crawl_InnerStore_To_Din",  new Vector3( -2f, 0f, 14f), Vector3.right,   "CRAWLSPACE\n(NO DOOR)", matCrawlCyan);
                PlaceDropDownMarker(grp1, "Landing_From_Floor2Drop2",   new Vector3( 19f, 0.18f, 14f), "DROP #2 LANDING\n(FROM FLOOR 2)", matDropMag);
            }
        }

        private static void PlaceCrawlspaceMarker(Transform parent, string name, Vector3 wallPos, Vector3 thruDir, string label, Material mat)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = wallPos;

            // Low crouched 1.2m x 1.2m glowing crawlspace tunnel portal punching through the solid wall!
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Crawl_Opening";
            box.transform.SetParent(root.transform, false);
            box.transform.localPosition = Vector3.up * 0.65f;
            box.transform.localRotation = Quaternion.LookRotation(thruDir, Vector3.up);
            box.transform.localScale = new Vector3(1.25f, 1.25f, 1.35f);
            box.GetComponent<MeshRenderer>().sharedMaterial = mat;

            AddRoomLabel(root.transform, label, Vector3.up * 5.6f, new Color(0.25f, 1f, 1f), 38, 0.20f);
        }

        private static void PlaceDropDownMarker(Transform parent, string name, Vector3 pos, string label, Material mat)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;

            GameObject hole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hole.name = "DropDown_Chute";
            hole.transform.SetParent(root.transform, false);
            hole.transform.localPosition = Vector3.zero;
            hole.transform.localScale = new Vector3(2.2f, 0.16f, 2.2f);
            hole.GetComponent<MeshRenderer>().sharedMaterial = mat;

            AddRoomLabel(root.transform, label, Vector3.up * 5.8f, new Color(1f, 0.45f, 0.95f), 42, 0.22f);
        }

        #region Shared Helpers

        private static void ResizeDraftingPad(Transform floor, Vector3 padCenter, Vector3 padScale, Vector3 labelPos)
        {
            Transform pad = floor.Find("Drafting_Pad");
            if (pad != null) { pad.localPosition = padCenter; pad.localScale = padScale; }
            Transform lbl = floor.Find("Floor_Label");
            if (lbl != null) { lbl.localPosition = labelPos; }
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

        private static void BuildRailing(Transform parent, string name, Vector3 a, Vector3 b, Material mat)
        {
            Vector3 diff = b - a;
            float len = diff.magnitude;
            if (len < 0.05f) return;
            GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = name;
            rail.transform.SetParent(parent, false);
            rail.transform.localPosition = (a + b) * 0.5f + Vector3.up * 0.65f;
            rail.transform.localRotation = Quaternion.LookRotation(diff.normalized, Vector3.up);
            rail.transform.localScale = new Vector3(0.22f, 1.15f, len);
            rail.GetComponent<MeshRenderer>().sharedMaterial = mat;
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

        private static void BuildWallWithDoors(Transform parent, string name, Vector3 start, Vector3 end, float[] doorCenterDists, Material wallMat, Material trimMat)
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
                    BuildSegment(parent, $"{name}_Seg{segIdx++}", start + unitDir * cursor, start + unitDir * d0, 0f, WallHeight, WallThickness, rot, wallMat);
                if (WallHeight - DoorHeight > 0.05f)
                    BuildSegment(parent, $"{name}_Lintel{segIdx}", start + unitDir * d0, start + unitDir * d1, DoorHeight, WallHeight - DoorHeight, WallThickness, rot, wallMat);
                BuildJamb(parent, $"{name}_JambL{segIdx}", start + unitDir * (d0 + 0.05f), rot, trimMat);
                BuildJamb(parent, $"{name}_JambR{segIdx}", start + unitDir * (d1 - 0.05f), rot, trimMat);
                BuildSegment(parent, $"{name}_TopTrim{segIdx}", start + unitDir * d0, start + unitDir * d1, DoorHeight - 0.08f, 0.10f, WallThickness + 0.06f, rot, trimMat);
                cursor = d1;
            }
            if (totalLen - cursor > 0.08f)
                BuildSegment(parent, $"{name}_Seg{segIdx}", start + unitDir * cursor, end, 0f, WallHeight, WallThickness, rot, wallMat);
        }

        private static void BuildSegment(Transform parent, string name, Vector3 a, Vector3 b, float baseY, float height, float thickness, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (a + b) * 0.5f + Vector3.up * (baseY + height * 0.5f);
            go.transform.localRotation = rot;
            go.transform.localScale = new Vector3(thickness, height, Vector3.Distance(a, b));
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

        private static void AddZoneFloor(Transform parent, string name, float x0, float x1, float z0, float z1, Material mat, float yPos = 0.08f)
        {
            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = name;
            slab.transform.SetParent(parent, false);
            slab.transform.localPosition = new Vector3((x0 + x1) * 0.5f, yPos, (z0 + z1) * 0.5f);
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
                if (root.name == name) return root;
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
