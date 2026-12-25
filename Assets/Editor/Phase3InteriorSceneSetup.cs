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
    /// Creates the second scene (Assets/Scenes/Bungalow_Interior.unity) by copying the exact current
    /// Bungalow_Exterior from World_Main.unity (preserving all scene overrides/edits) as an independent copy.
    /// Does NOT modify or save World_Main.unity or Bungalow_Exterior.prefab.
    /// </summary>
    public static class Phase3InteriorSceneSetup
    {
        private const string WorldScenePath = "Assets/Scenes/World_Main.unity";
        private const string InteriorScenePath = "Assets/Scenes/Bungalow_Interior.unity";
        private const string SkyMatPath = "Assets/World/Materials/Mat_OvercastCloudySky.mat";
        private const string VolumeProfilePath = "Assets/World/Lighting/World_VolumeProfile.asset";
        private const string GroundMatPath = "Assets/World/Materials/Mat_InteriorSceneGround.mat";
        private const string GroundTexPath = "Assets/World/Textures/Tex_GroundGrass.png";

        [MenuItem("TheBungalow/Phase 3/Create Interior Scene Copy")]
        public static void CreateInteriorSceneMenu()
        {
            CreateInteriorScene();
        }

        [MenuItem("TheBungalow/Phase 3/Prepare Floor Plans Side-by-Side (No Sky & Fog)")]
        public static void PrepareFloorPlansMenu()
        {
            PrepareFloorPlansInInteriorScene();
        }

        public static void CreateBatch()
        {
            CreateInteriorScene();
        }

        public static void PrepareFloorPlansBatch()
        {
            PrepareFloorPlansInInteriorScene();
        }

        public static void CreateInteriorScene()
        {
            if (!File.Exists(WorldScenePath))
            {
                Debug.LogError($"[Phase3InteriorSceneSetup] Source scene '{WorldScenePath}' not found.");
                return;
            }

            // Open Scene 1 (World_Main) read-only just to clone the exact current Bungalow_Exterior
            Scene worldScene = EditorSceneManager.OpenScene(WorldScenePath, OpenSceneMode.Single);
            GameObject sourceBungalow = FindRootByName(worldScene, "Bungalow_Exterior");
            if (sourceBungalow == null)
            {
                Debug.LogError("[Phase3InteriorSceneSetup] 'Bungalow_Exterior' not found in World_Main.unity.");
                return;
            }

            // Create the new second scene additively so we can copy Bungalow_Exterior across cleanly
            Scene interiorScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(interiorScene);

            // Instantiate creates a completely independent (unpacked) copy with all current overrides preserved.
            // Any future interior edits in Scene 2 will NEVER affect World_Main.unity or Bungalow_Exterior.prefab.
            GameObject bungalowCopy = UnityEngine.Object.Instantiate(sourceBungalow);
            bungalowCopy.name = "Bungalow_Exterior";
            SceneManager.MoveGameObjectToScene(bungalowCopy, interiorScene);

            // Place cleanly at world origin (0, 0, 0) while preserving exact rotation and scale
            bungalowCopy.transform.position = Vector3.zero;

            // Close World_Main WITHOUT saving so Scene 1 stays 100% untouched
            EditorSceneManager.CloseScene(worldScene, true);

            // Create simple flat estate ground so the bungalow sits firmly on solid ground
            CreateEstateGround(interiorScene);

            // Create empty placeholder root for future interior work (do not build rooms yet)
            GameObject interiorRoot = new GameObject("Bungalow_Interior_Root");
            SceneManager.MoveGameObjectToScene(interiorRoot, interiorScene);

            // Match Scene 1's overcast cloudy sky, fog, lighting, and Volume Profile
            SetupOvercastAtmosphere(interiorScene);

            // Frame a clean Preview Camera on the front of the bungalow
            GameObject camGo = new GameObject("Preview Camera");
            SceneManager.MoveGameObjectToScene(camGo, interiorScene);
            Camera cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 800f;
            cam.fieldOfView = 55f;
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 10f, -58f);
            camGo.transform.LookAt(new Vector3(0f, 11f, 0f));

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(interiorScene, InteriorScenePath);

            Debug.Log($"[Phase3InteriorSceneSetup] Created '{InteriorScenePath}' with an independent copy of Bungalow_Exterior (World_Main.unity untouched).");
        }

        private static GameObject FindRootByName(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == name) return root;
            }
            return null;
        }

        private static void CreateEstateGround(Scene scene)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Material groundMat = AssetDatabase.LoadAssetAtPath<Material>(GroundMatPath);
            if (groundMat == null)
            {
                groundMat = new Material(urpLit);
                AssetDatabase.CreateAsset(groundMat, GroundMatPath);
            }
            else
            {
                groundMat.shader = urpLit;
            }

            Texture2D grassTex = AssetDatabase.LoadAssetAtPath<Texture2D>(GroundTexPath);
            if (grassTex != null)
            {
                groundMat.SetTexture("_BaseMap", grassTex);
                groundMat.SetTextureScale("_BaseMap", new Vector2(18f, 18f));
            }
            groundMat.SetColor("_BaseColor", new Color(0.85f, 0.88f, 0.82f, 1f));
            groundMat.SetFloat("_Smoothness", 0.08f);
            EditorUtility.SetDirty(groundMat);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Estate_Ground";
            SceneManager.MoveGameObjectToScene(ground, scene);
            ground.transform.position = new Vector3(0f, 0f, 0f);
            ground.transform.localScale = new Vector3(16f, 1f, 16f); // 160m x 160m flat ground
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;
        }

        private static void SetupOvercastAtmosphere(Scene scene)
        {
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            if (skyMat != null)
            {
                RenderSettings.skybox = skyMat;
            }
            RenderSettings.sun = null;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.40f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.27f, 0.30f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.16f, 0.14f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.46f, 0.50f, 0.53f, 1f);
            RenderSettings.fogDensity = 0.0085f;

            GameObject lightGo = new GameObject("Directional Light");
            SceneManager.MoveGameObjectToScene(lightGo, scene);
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.75f, 0.80f, 0.86f);
            dirLight.intensity = 0.88f;
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.48f;
            lightGo.transform.rotation = Quaternion.Euler(38f, -40f, 0f);

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null)
            {
                GameObject volGo = new GameObject("Global Volume");
                SceneManager.MoveGameObjectToScene(volGo, scene);
                Volume vol = volGo.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }

            DynamicGI.UpdateEnvironment();
        }

        /// <summary>
        /// Modifies ONLY Assets/Scenes/Bungalow_Interior.unity (never touches World_Main.unity):
        /// 1. Removes skybox, fog, and Global Volume; applies bright neutral studio lighting for clear floor-plan viewing.
        /// 2. Creates open-top copies of each floor (Basement, Floor 1, Floor 2, Floor 3, Floor 4 Towers) laid out side by side
        ///    with clear 3D floor labels and interior floor reference slabs so you can plan rooms easily.
        /// </summary>
        public static void PrepareFloorPlansInInteriorScene()
        {
            if (!File.Exists(InteriorScenePath))
            {
                Debug.LogError($"[Phase3InteriorSceneSetup] '{InteriorScenePath}' not found. Create it first.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(InteriorScenePath, OpenSceneMode.Single);
            GameObject sourceBungalow = FindRootByName(scene, "Bungalow_Exterior");
            if (sourceBungalow == null)
            {
                Debug.LogError("[Phase3InteriorSceneSetup] 'Bungalow_Exterior' not found in Bungalow_Interior.unity.");
                return;
            }

            // 1. Remove Sky, Fog, and dark post-processing Volume for crisp architectural planning
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.64f, 0.67f, 1f);

            GameObject volGo = FindRootByName(scene, "Global Volume");
            if (volGo != null) UnityEngine.Object.DestroyImmediate(volGo);

            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (Light l in lights)
            {
                if (l.type == LightType.Directional)
                {
                    l.color = Color.white;
                    l.intensity = 1.05f;
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.22f;
                    l.transform.rotation = Quaternion.Euler(58f, -32f, 0f);
                }
            }

            // Neutral flat ground color & hide grass under floor plans (keep Estate_Ground only under reference exterior)
            GameObject existingFloorPlans = FindRootByName(scene, "Floor_Plans_SideBySide");
            if (existingFloorPlans != null) UnityEngine.Object.DestroyImmediate(existingFloorPlans);

            GameObject plansRoot = new GameObject("Floor_Plans_SideBySide");
            SceneManager.MoveGameObjectToScene(plansRoot, scene);

            // Place the side-by-side floor plans cleanly in a horizontal row starting at X = 95m, Z = 0m, spaced every 76m
            // (so the full 3D Bungalow_Exterior remains intact at X = 0 for side-by-side reference)
            var floors = new[]
            {
                new { Name = "Floor_0_Basement",        Label = "BASEMENT (FOUNDATION)", BaseY = -0.06f, MinY = -1.2f, MaxY = 3.65f,  IncludeMansard = false },
                new { Name = "Floor_1_GroundFloor",     Label = "FLOOR 1 (GROUND)",      BaseY =  3.94f, MinY =  3.4f, MaxY = 10.55f, IncludeMansard = false },
                new { Name = "Floor_2_SecondFloor",     Label = "FLOOR 2 (SECOND)",      BaseY = 10.94f, MinY = 10.4f, MaxY = 17.55f, IncludeMansard = false },
                new { Name = "Floor_3_ThirdFloor_Attic",Label = "FLOOR 3 (ATTIC)",       BaseY = 17.94f, MinY = 17.4f, MaxY = 24.55f, IncludeMansard = true  },
                new { Name = "Floor_4_Tower_Belfry",    Label = "FLOOR 4 (TOWERS)",      BaseY = 24.94f, MinY = 24.4f, MaxY = 32.0f,  IncludeMansard = false }
            };

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Material slabMat     = CreateOrUpdatePlanMat("Assets/World/Materials/Mat_FloorPlanSlab.mat",    urpLit, new Color(0.82f, 0.80f, 0.75f, 1f));
            Material porchMat    = CreateOrUpdatePlanMat("Assets/World/Materials/Mat_FloorPlanPorch.mat",   urpLit, new Color(0.56f, 0.58f, 0.62f, 1f));
            Material padMat      = CreateOrUpdatePlanMat("Assets/World/Materials/Mat_FloorPlanPad.mat",     urpLit, new Color(0.22f, 0.24f, 0.27f, 1f));
            Material matMainIn   = CreateOrUpdatePlanMat("Assets/World/Materials/Mat_MarkerMainEntry.mat",  urpLit, new Color(0.15f, 0.85f, 0.30f, 1f), true);
            Material matSideExit = CreateOrUpdatePlanMat("Assets/World/Materials/Mat_MarkerSideExit.mat",   urpLit, new Color(0.95f, 0.45f, 0.12f, 1f), true);
            Material matBalcony  = CreateOrUpdatePlanMat("Assets/World/Materials/Mat_MarkerBalconyDoor.mat",urpLit, new Color(0.18f, 0.72f, 0.95f, 1f), true);
            Material matInfo     = CreateOrUpdatePlanMat("Assets/World/Materials/Mat_MarkerInfo.mat",       urpLit, new Color(0.92f, 0.78f, 0.18f, 1f), true);

            const float startX = 95f;
            const float spacingX = 78f;

            for (int i = 0; i < floors.Length; i++)
            {
                var f = floors[i];
                Vector3 slotPos = new Vector3(startX + i * spacingX, 0f, 0f);

                GameObject floorGo = new GameObject(f.Name);
                floorGo.transform.SetParent(plansRoot.transform, false);
                floorGo.transform.position = slotPos;

                // Dark neutral drafting board pad underneath each floor copy for crisp visual separation
                GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pad.name = "Drafting_Pad";
                pad.transform.SetParent(floorGo.transform, false);
                pad.transform.localPosition = new Vector3(-2f, -0.35f, 6f);
                pad.transform.localScale = new Vector3(72f, 0.4f, 62f);
                pad.GetComponent<MeshRenderer>().sharedMaterial = padMat;

                // Clone Bungalow_Exterior and filter strictly to this floor's walls, doors, windows, railings & balconies
                GameObject copy = UnityEngine.Object.Instantiate(sourceBungalow);
                copy.name = "Walls_And_Structure";
                copy.transform.SetParent(floorGo.transform, false);
                // Shift down by -BaseY so every floor rests cleanly at Y = 0 on its drafting board!
                copy.transform.localPosition = new Vector3(0f, -f.BaseY, 0f);

                // Remove exterior grounds, light blockers, and foundation seals so the interior is 100% open and visible
                DestroyChildIfExists(copy.transform, "08_Estate_Wall_Gates_Graveyard_And_Grounds");
                DestroyChildIfExists(copy.transform, "09_Stone_Stair_And_Foundation_Seals");
                DestroyChildIfExists(copy.transform, "Interior_LightBlockers");

                // Filter individual modular pieces by their original world Y height
                FilterGroupPiecesByHeight(copy.transform, f.BaseY, f.MinY, f.MaxY, f.IncludeMansard);

                // Add exact interior floor slabs (light cream) and outdoor porch/balcony slabs (cool grey) matching Phase2BungalowBuilder
                AddFloorReferenceSlabs(floorGo.transform, i, slabMat, porchMat);

                // Mark every real entrance, exit, and balcony door on this floor with high-visibility beacons, arrows & labels
                AddEntranceExitMarkers(floorGo.transform, i, matMainIn, matSideExit, matBalcony, matInfo);

                // Add readable 3D label in front of each floor copy (facing South / up for top-down & angled views)
                CreateFloorLabel(floorGo.transform, f.Label, new Vector3(-2f, 0.5f, -27.5f), 64, 0.46f, Color.white);
            }

            // Update Preview Camera to frame all 5 side-by-side floor plans cleanly with a neutral background (no sky)
            GameObject camGo = FindRootByName(scene, "Preview Camera");
            if (camGo != null)
            {
                Camera cam = camGo.GetComponent<Camera>();
                if (cam != null)
                {
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0.18f, 0.20f, 0.23f, 1f);
                    cam.farClipPlane = 1200f;
                    cam.fieldOfView = 48f;
                }
                camGo.transform.position = new Vector3(startX + 2f * spacingX, 165f, -155f);
                camGo.transform.LookAt(new Vector3(startX + 2f * spacingX, 0f, 5f));
            }

            DynamicGI.UpdateEnvironment();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log("[Phase3InteriorSceneSetup] Removed sky & fog and created 5 side-by-side open-top floor plan copies in Bungalow_Interior.unity.");
        }

        private static void DestroyChildIfExists(Transform parent, string childName)
        {
            Transform t = parent.Find(childName);
            if (t != null) UnityEngine.Object.DestroyImmediate(t.gameObject);
        }

        private static void FilterGroupPiecesByHeight(Transform bungalowRoot, float baseY, float minY, float maxY, bool includeMansard)
        {
            // Each direct child of bungalowRoot is a section group (01..07); its direct children are modular architectural pieces
            for (int g = bungalowRoot.childCount - 1; g >= 0; g--)
            {
                Transform group = bungalowRoot.GetChild(g);
                for (int c = group.childCount - 1; c >= 0; c--)
                {
                    Transform piece = group.GetChild(c);
                    string n = piece.name.ToLowerInvariant();

                    // Remove non-floor roof spires, chimneys, cresting, gables, and the backyard well from floor-plan slices
                    if (n.Contains("spire") || n.Contains("chimney") || n.Contains("crest") ||
                        n.Contains("gable") || n.Contains("finial") || n.Contains("well") ||
                        n.Contains("vase") || n.Contains("outhouse") || n.Contains("guardhouse"))
                    {
                        UnityEngine.Object.DestroyImmediate(piece.gameObject);
                        continue;
                    }

                    if (!includeMansard && n.Contains("roof"))
                    {
                        UnityEngine.Object.DestroyImmediate(piece.gameObject);
                        continue;
                    }

                    // Original world Y before shifting down by baseY
                    float origY = piece.localPosition.y;
                    Renderer r = piece.GetComponentInChildren<Renderer>(true);
                    if (r != null)
                    {
                        // Use the bottom of the piece's bounds (restored to original Y space) for accurate floor membership
                        float origMinY = r.bounds.min.y + baseY;
                        // Keep pieces that start on this floor level (not upper-floor slabs that act as ceilings blocking top-down view!)
                        bool isFloorSlab = n.Contains("floor");
                        if (isFloorSlab)
                        {
                            // Keep floor slabs belonging to THIS floor's bottom, NOT the ceiling slab at the top of this floor
                            if (origMinY < minY - 0.5f || origMinY > baseY + 1.2f)
                            {
                                UnityEngine.Object.DestroyImmediate(piece.gameObject);
                            }
                        }
                        else
                        {
                            if (origMinY < minY || origMinY >= maxY)
                            {
                                UnityEngine.Object.DestroyImmediate(piece.gameObject);
                            }
                        }
                    }
                    else if (origY < minY || origY >= maxY)
                    {
                        UnityEngine.Object.DestroyImmediate(piece.gameObject);
                    }
                }
            }
        }

        private static void AddFloorReferenceSlabs(Transform floorParent, int floorIndex, Material interiorMat, Material porchMat)
        {
            GameObject slabs = new GameObject("Interior_Floor_Slabs");
            slabs.transform.SetParent(floorParent, false);

            // Exact footprint rectangles from Phase2BungalowBuilder.cs:
            // - Central Main Hall:          X=[-24 .. +12], Z=[ -4 .. +12]
            // - Front-Left Watchtower:      X=[-24 .. -12], Z=[-12 ..   0]
            // - Front-Right Mansard Turret: X=[+12 .. +28], Z=[ -8 ..  +8]
            // - Front-Right South Bay:      X=[+16 .. +24], Z=[-12 ..  -8]
            // - Rear Mansard Wing:          X=[-16 ..   0], Z=[+12 .. +28]
            // - Rear-East Needle Tower:     X=[ +4 .. +12], Z=[+12 .. +20]

            if (floorIndex <= 3)
            {
                AddSlab(slabs.transform, "Slab_MainHall",        -23.65f,  11.65f,  -3.65f,  11.65f, 0.08f, interiorMat);
                AddSlab(slabs.transform, "Slab_LeftWatchtower",  -23.65f, -12.35f, -11.65f,  -0.35f, 0.08f, interiorMat);
                AddSlab(slabs.transform, "Slab_RightTurret",      12.35f,  27.65f,  -7.65f,   7.65f, 0.08f, interiorMat);
                AddSlab(slabs.transform, "Slab_RearWing",        -15.65f,  -0.35f,  12.35f,  27.65f, 0.08f, interiorMat);
                AddSlab(slabs.transform, "Slab_RearNeedleTower",   4.35f,  11.65f,  12.35f,  19.65f, 0.08f, interiorMat);
            }

            if (floorIndex <= 2)
            {
                // Front-Right 2-story Projecting South Bay is indoor space on Basement, Floor 1, and Floor 2
                AddSlab(slabs.transform, "Slab_RightFrontBay",    16.35f,  23.65f, -11.65f,  -7.65f, 0.08f, interiorMat);
            }

            if (floorIndex == 0)
            {
                // Basement sub-cellar / foundation chambers under Front Portico, West Veranda & Rear Porch
                AddSlab(slabs.transform, "Slab_Cellar_UnderPortico",  -5.65f,   1.65f,  -9.65f,  -3.65f, 0.06f, porchMat);
                AddSlab(slabs.transform, "Slab_Cellar_UnderWest",    -31.65f, -23.65f,  -7.65f,   7.65f, 0.06f, porchMat);
                AddSlab(slabs.transform, "Slab_Cellar_UnderRear",    -11.65f,  -4.35f,  27.65f,  31.65f, 0.06f, porchMat);
            }
            else if (floorIndex == 1 || floorIndex == 2)
            {
                // Outdoor porches (Floor 1) / balconies (Floor 2) in cool grey so indoor vs outdoor is unmistakable
                AddSlab(slabs.transform, "Slab_Outdoor_FrontPortico", -5.85f,   1.85f,  -9.85f,  -4.00f, 0.04f, porchMat);
                AddSlab(slabs.transform, "Slab_Outdoor_WestVeranda", -31.85f, -24.00f,  -7.85f,   7.85f, 0.04f, porchMat);
                AddSlab(slabs.transform, "Slab_Outdoor_RearPorch",   -11.85f,  -4.15f,  28.00f,  31.85f, 0.04f, porchMat);

                if (floorIndex == 2)
                {
                    AddSlab(slabs.transform, "Slab_Outdoor_EastBalcony", 28.00f, 31.85f, -5.85f,  1.85f, 0.04f, porchMat);
                }
            }
            else if (floorIndex == 3)
            {
                // Floor 3 indoor Overhanging Oriel Room + outdoor Front-Right 3rd-Floor Bay Balcony
                AddSlab(slabs.transform, "Slab_OrielOverhang",          -21.65f, -14.35f, -15.65f, -11.65f, 0.08f, interiorMat);
                AddSlab(slabs.transform, "Slab_Outdoor_RightBayBalcony", 16.15f,  23.85f, -11.85f,  -8.00f, 0.04f, porchMat);
            }
            else if (floorIndex == 4)
            {
                // Floor 4 indoor Watchtower Belfry + wraparound outdoor Lookout Gallery
                AddSlab(slabs.transform, "Slab_WatchtowerBelfry",         -21.65f, -14.35f,  -9.65f,  -2.35f, 0.08f, interiorMat);
                AddSlab(slabs.transform, "Slab_Outdoor_BelfryGalleryMain",-23.85f, -12.15f, -11.85f,  -0.15f, 0.04f, porchMat);
                AddSlab(slabs.transform, "Slab_Outdoor_BelfryGallerySouth",-21.85f, -14.15f,-15.85f, -11.85f, 0.04f, porchMat);
            }
        }

        private static void AddEntranceExitMarkers(
            Transform floorParent,
            int floorIndex,
            Material matMainIn,
            Material matSideExit,
            Material matBalcony,
            Material matInfo)
        {
            GameObject markers = new GameObject("Entrance_Exit_Markers");
            markers.transform.SetParent(floorParent, false);

            if (floorIndex == 0)
            {
                // Basement has no exterior door yet — place clear planning notice
                PlaceDoorMarker(markers.transform, "Basement_Notice", new Vector3(-2f, 0f, -4f), Vector3.back,
                    "NO EXTERIOR DOOR\n(Interior Stairs / Hatch)", matInfo, new Color(1f, 0.88f, 0.25f));
            }
            else if (floorIndex == 1)
            {
                // 4 real exterior entrances/exits on Ground Floor
                PlaceDoorMarker(markers.transform, "Entry_MainFront", new Vector3(-2f, 0f, -4f), Vector3.back,
                    "MAIN ENTRANCE\n(Front Portico)", matMainIn, new Color(0.25f, 1f, 0.45f));
                PlaceDoorMarker(markers.transform, "Exit_WestMainHall", new Vector3(-24f, 0f, 2f), Vector3.left,
                    "WEST EXIT\n(Veranda)", matSideExit, new Color(1f, 0.62f, 0.25f));
                PlaceDoorMarker(markers.transform, "Exit_WestWatchtower", new Vector3(-24f, 0f, -6f), Vector3.left,
                    "WEST TOWER EXIT\n(Veranda)", matSideExit, new Color(1f, 0.62f, 0.25f));
                PlaceDoorMarker(markers.transform, "Exit_RearBackPorch", new Vector3(-6f, 0f, 28f), Vector3.forward,
                    "BACK EXIT\n(Rear Porch)", matSideExit, new Color(1f, 0.62f, 0.25f));
            }
            else if (floorIndex == 2)
            {
                // 5 real balcony doors on Second Floor
                PlaceDoorMarker(markers.transform, "Door_FrontBalcony", new Vector3(-2f, 0f, -4f), Vector3.back,
                    "FRONT BALCONY\nDOOR", matBalcony, new Color(0.35f, 0.85f, 1f));
                PlaceDoorMarker(markers.transform, "Door_WestMainBalcony", new Vector3(-24f, 0f, 2f), Vector3.left,
                    "WEST TERRACE\nDOOR", matBalcony, new Color(0.35f, 0.85f, 1f));
                PlaceDoorMarker(markers.transform, "Door_WestTowerBalcony", new Vector3(-24f, 0f, -6f), Vector3.left,
                    "WEST TOWER\nBALCONY DOOR", matBalcony, new Color(0.35f, 0.85f, 1f));
                PlaceDoorMarker(markers.transform, "Door_EastOverlook", new Vector3(28f, 0f, -2f), Vector3.right,
                    "EAST BALCONY\nDOOR", matBalcony, new Color(0.35f, 0.85f, 1f));
                PlaceDoorMarker(markers.transform, "Door_RearBalcony", new Vector3(-6f, 0f, 28f), Vector3.forward,
                    "REAR BALCONY\nDOOR", matBalcony, new Color(0.35f, 0.85f, 1f));
            }
            else if (floorIndex == 3)
            {
                // 1 real balcony door on Third Floor (Front-Right Bay Dormer)
                PlaceDoorMarker(markers.transform, "Door_AtticBayBalcony", new Vector3(20f, 0f, -8f), Vector3.back,
                    "ATTIC BALCONY\nDOOR", matBalcony, new Color(0.35f, 0.85f, 1f));
            }
            else if (floorIndex == 4)
            {
                // 1 real lookout gallery door on Fourth Floor Belfry
                PlaceDoorMarker(markers.transform, "Door_BelfryGallery", new Vector3(-18f, 0f, -10f), Vector3.back,
                    "BELFRY GALLERY\nDOOR", matBalcony, new Color(0.35f, 0.85f, 1f));
            }
        }

        private static void PlaceDoorMarker(
            Transform parent,
            string name,
            Vector3 doorPos,
            Vector3 outDir,
            string label,
            Material mat,
            Color textColor)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = doorPos;

            // Vertical glowing beacon post rising above the 7m walls so it's visible from top-down and angled views
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "Beacon_Post";
            post.transform.SetParent(root.transform, false);
            post.transform.localPosition = new Vector3(0f, 4.4f, 0f);
            post.transform.localScale = new Vector3(0.75f, 4.4f, 0.75f);
            post.GetComponent<MeshRenderer>().sharedMaterial = mat;

            // Horizontal floor threshold bar + arrow pointing outward through the doorway
            GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shaft.name = "Arrow_Shaft";
            shaft.transform.SetParent(root.transform, false);
            shaft.transform.localPosition = outDir * 1.6f + Vector3.up * 0.45f;
            shaft.transform.localRotation = Quaternion.LookRotation(outDir, Vector3.up);
            shaft.transform.localScale = new Vector3(0.95f, 0.35f, 3.2f);
            shaft.GetComponent<MeshRenderer>().sharedMaterial = mat;

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            head.name = "Arrow_Tip";
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = outDir * 3.4f + Vector3.up * 0.45f;
            head.transform.localRotation = Quaternion.LookRotation(outDir, Vector3.up) * Quaternion.Euler(0f, 45f, 0f);
            head.transform.localScale = new Vector3(1.55f, 0.38f, 1.55f);
            head.GetComponent<MeshRenderer>().sharedMaterial = mat;

            // Floating high-contrast 3D label above the doorway
            CreateFloorLabel(root.transform, label, outDir * 2.2f + Vector3.up * 9.3f, 42, 0.28f, textColor);
        }

        private static void AddSlab(Transform parent, string name, float x0, float x1, float z0, float z1, float thickness, Material mat)
        {
            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = name;
            slab.transform.SetParent(parent, false);
            slab.transform.localPosition = new Vector3((x0 + x1) * 0.5f, thickness * 0.5f, (z0 + z1) * 0.5f);
            slab.transform.localScale = new Vector3(x1 - x0, thickness, z1 - z0);
            slab.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void CreateFloorLabel(Transform parent, string text, Vector3 localPos, int fontSize, float charSize, Color color)
        {
            GameObject labelGo = new GameObject("Floor_Label");
            labelGo.transform.SetParent(parent, false);
            labelGo.transform.localPosition = localPos;
            // Tilt upward so it's readable from both top-down and angled isometric views
            labelGo.transform.localRotation = Quaternion.Euler(78f, 0f, 0f);

            TextMesh tm = labelGo.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = fontSize;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
        }

        private static Material CreateOrUpdatePlanMat(string path, Shader shader, Color color, bool emissive = false)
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
            m.SetFloat("_Smoothness", 0.05f);
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * 0.65f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
