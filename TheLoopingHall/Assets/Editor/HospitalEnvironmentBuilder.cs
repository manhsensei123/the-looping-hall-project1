using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using TheLoopingHall.Environment;

namespace TheLoopingHall.Editor
{
    public static class HospitalEnvironmentBuilder
    {
        private const string ArtRoot = "Assets/Art";
        private const string TilesRoot = "Assets/Art/Tilesets/GeneratedTiles";
        private const string PrefabsRoot = "Assets/Prefabs";
        private const string ScenePath = "Assets/Scenes/Hospital/AbandonedHospital.unity";
        private const string Week1ScenePath = "Assets/week1.unity";
        private const int MapW = 112;
        private const int MapH = 80;

        // Cell occupancy grid: 0 = void/wall, 1 = standard floor, 2 = corridor floor, 3 = OR floor, 4 = storage concrete
        private static int[,] floorGrid;
        private static bool[,] doorwayGrid;

        [MenuItem("Tools/The Looping Hall/Build Abandoned Hospital")]
        public static void BuildAll()
        {
            Debug.Log("[HospitalBuilder] Starting complete hospital environment build...");

            EnsureFolders();
            ConfigureSpriteImporters();
            ConfigureRenderer2DYSorting();

            var tiles = CreateTileAssets();
            var prefabs = CreatePrefabs();

            BuildHospitalScene(tiles, prefabs);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[HospitalBuilder] BuildAll completed successfully!");
        }

        [MenuItem("Tools/The Looping Hall/Rebuild Map Collision")]
        public static void RebuildMapCollision()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError("[HospitalBuilder] Failed to open scene: " + ScenePath);
                return;
            }

            var collObj = GameObject.Find("Collision_Tilemap");
            if (collObj == null)
            {
                Debug.LogError("[HospitalBuilder] Collision_Tilemap not found in scene!");
                return;
            }

            var tm = collObj.GetComponent<Tilemap>();
            var tmCol = collObj.GetComponent<TilemapCollider2D>();
            var compCol = collObj.GetComponent<CompositeCollider2D>();
            if (collObj.GetComponent<TilemapCollisionSync>() == null)
            {
                collObj.AddComponent<TilemapCollisionSync>();
            }

            if (tm != null)
            {
                tm.CompressBounds();
                tm.RefreshAllTiles();
            }
            if (tmCol != null)
            {
                tmCol.compositeOperation = Collider2D.CompositeOperation.Merge;
                tmCol.ProcessTilemapChanges();
            }
            if (compCol != null)
            {
                compCol.geometryType = CompositeCollider2D.GeometryType.Polygons;
                compCol.generationType = CompositeCollider2D.GenerationType.Synchronous;
                compCol.GenerateGeometry();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[HospitalBuilder] Rebuilt Collision_Tilemap geometry! Composite pathCount={compCol?.pathCount ?? 0}, shapeCount={tmCol?.shapeCount ?? 0}");
        }

        [MenuItem("Tools/The Looping Hall/Validate and Capture Hospital")]
        public static void ValidateAndCapture()
        {
            Debug.Log("[HospitalBuilder] Starting validation and render capture...");
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError("[HospitalBuilder] Failed to open scene: " + ScenePath);
                return;
            }

            RunValidationChecks();
            CaptureInspectionScreenshots();
            Debug.Log("[HospitalBuilder] ValidateAndCapture finished!");
        }

        private static void EnsureFolders()
        {
            string[] folders =
            {
                "Assets/Art/Tilesets/GeneratedTiles",
                "Assets/Prefabs/Environment",
                "Assets/Prefabs/Furniture",
                "Assets/Prefabs/Decorations",
                "Assets/Scenes/Hospital",
                "Assets/Scripts/Environment"
            };
            foreach (string f in folders)
            {
                string full = Path.Combine(Application.dataPath, f.Substring("Assets/".Length));
                if (!Directory.Exists(full))
                {
                    Directory.CreateDirectory(full);
                }
            }
            AssetDatabase.Refresh();
        }

        private static void ConfigureSpriteImporters()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot });
            int count = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                bool isFurniture = path.Contains("/Furniture/") || path.Contains("/Decorations/cardboard_boxes") ||
                                   path.Contains("/Decorations/mop_bucket") || path.Contains("/Decorations/trash_bin");

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 16f;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                if (isFurniture)
                {
                    settings.spriteAlignment = (int)SpriteAlignment.Custom;
                    settings.spritePivot = new Vector2(0.5f, 0.18f);
                }
                else
                {
                    settings.spriteAlignment = (int)SpriteAlignment.Center;
                    settings.spritePivot = new Vector2(0.5f, 0.5f);
                }
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
                count++;
            }
            Debug.Log($"[HospitalBuilder] Configured {count} sprite importers at 16 PPU, Point, Uncompressed.");
        }

        private static void ConfigureRenderer2DYSorting()
        {
            const string rendererPath = "Assets/Settings/Renderer2D.asset";
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(rendererPath);
            if (asset == null)
            {
                Debug.LogWarning("[HospitalBuilder] Renderer2D.asset not found at " + rendererPath);
                return;
            }
            var so = new SerializedObject(asset);
            var modeProp = so.FindProperty("m_TransparencySortMode");
            var axisProp = so.FindProperty("m_TransparencySortAxis");
            if (modeProp != null && axisProp != null)
            {
                modeProp.intValue = (int)TransparencySortMode.CustomAxis;
                axisProp.vector3Value = new Vector3(0f, 1f, 0f);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                Debug.Log("[HospitalBuilder] Configured Renderer2D.asset for CustomAxis Y-sorting (0, 1, 0).");
            }
        }

        private static Dictionary<string, Tile> CreateTileAssets()
        {
            var dict = new Dictionary<string, Tile>();
            string[] tileFolders =
            {
                "Assets/Art/Tilesets/Floors",
                "Assets/Art/Tilesets/Walls",
                "Assets/Art/Tilesets/Transitions"
            };

            string[] guids = AssetDatabase.FindAssets("t:Sprite", tileFolders);
            foreach (string guid in guids)
            {
                string spritePath = AssetDatabase.GUIDToAssetPath(guid);
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                if (sprite == null) continue;

                string key = Path.GetFileNameWithoutExtension(spritePath);
                string tileAssetPath = $"{TilesRoot}/{key}.asset";

                Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(tileAssetPath);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    AssetDatabase.CreateAsset(tile, tileAssetPath);
                }
                tile.sprite = sprite;
                tile.colliderType = Tile.ColliderType.Grid;
                EditorUtility.SetDirty(tile);
                dict[key] = tile;
            }
            Debug.Log($"[HospitalBuilder] Created/updated {dict.Count} Tile assets.");
            return dict;
        }

        private static Dictionary<string, GameObject> CreatePrefabs()
        {
            var prefabs = new Dictionary<string, GameObject>();
            Material litMat = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");

            // Furniture specs: (spriteRelPath, prefabName, hasCollider, colliderSize, colliderOffset)
            var furnitureSpecs = new (string path, string name, bool solid, Vector2 colSize, Vector2 colOffset)[]
            {
                ("Furniture/Beds/hospital_bed_v_clean.png", "PF_HospitalBed_V_Clean", true, new Vector2(1.6f, 1.8f), new Vector2(0f, 0.8f)),
                ("Furniture/Beds/hospital_bed_v_worn.png", "PF_HospitalBed_V_Worn", true, new Vector2(1.6f, 1.8f), new Vector2(0f, 0.8f)),
                ("Furniture/Beds/hospital_bed_h.png", "PF_HospitalBed_H", true, new Vector2(2.6f, 1.1f), new Vector2(0f, 0.45f)),
                ("Furniture/Beds/operating_table.png", "PF_OperatingTable", true, new Vector2(2.6f, 1.1f), new Vector2(0f, 0.5f)),
                ("Furniture/Beds/gurney.png", "PF_Gurney", true, new Vector2(2.6f, 0.9f), new Vector2(0f, 0.4f)),
                ("Furniture/Cabinets/bedside_cabinet.png", "PF_BedsideCabinet", true, new Vector2(0.85f, 0.65f), new Vector2(0f, 0.3f)),
                ("Furniture/Cabinets/medicine_cabinet.png", "PF_MedicineCabinet", true, new Vector2(1.8f, 0.8f), new Vector2(0f, 0.4f)),
                ("Furniture/Cabinets/filing_cabinet.png", "PF_FilingCabinet", true, new Vector2(0.85f, 0.75f), new Vector2(0f, 0.35f)),
                ("Furniture/Cabinets/storage_shelf.png", "PF_StorageShelf", true, new Vector2(2.75f, 0.85f), new Vector2(0f, 0.4f)),
                ("Furniture/Desks/reception_counter.png", "PF_ReceptionCounter", true, new Vector2(2.9f, 1.0f), new Vector2(0f, 0.5f)),
                ("Furniture/Desks/nurse_counter_desk.png", "PF_NurseCounter", true, new Vector2(2.9f, 1.0f), new Vector2(0f, 0.5f)),
                ("Furniture/Desks/computer_desk.png", "PF_ComputerDesk", true, new Vector2(1.85f, 0.9f), new Vector2(0f, 0.45f)),
                ("Furniture/Chairs/waiting_chairs_row.png", "PF_WaitingChairsRow", true, new Vector2(2.75f, 0.8f), new Vector2(0f, 0.35f)),
                ("Furniture/Chairs/chair_single.png", "PF_ChairSingle", true, new Vector2(0.75f, 0.6f), new Vector2(0f, 0.3f)),
                ("Furniture/Chairs/office_chair.png", "PF_OfficeChair", true, new Vector2(0.75f, 0.6f), new Vector2(0f, 0.3f)),
                ("Furniture/Chairs/wheelchair.png", "PF_Wheelchair", true, new Vector2(1.1f, 0.8f), new Vector2(0f, 0.4f)),
                ("Furniture/MedicalEquipment/iv_stand.png", "PF_IVStand", true, new Vector2(0.55f, 0.45f), new Vector2(0f, 0.2f)),
                ("Furniture/MedicalEquipment/vitals_monitor.png", "PF_VitalsMonitor", true, new Vector2(1.15f, 0.75f), new Vector2(0f, 0.35f)),
                ("Furniture/MedicalEquipment/surgical_lamp.png", "PF_SurgicalLamp", true, new Vector2(0.7f, 0.5f), new Vector2(0f, 0.25f)),
                ("Furniture/MedicalEquipment/medical_tray.png", "PF_MedicalTray", true, new Vector2(0.75f, 0.5f), new Vector2(0f, 0.25f)),
            };

            foreach (var spec in furnitureSpecs)
            {
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/{spec.path}");
                if (sp == null)
                {
                    Debug.LogWarning("[HospitalBuilder] Missing furniture sprite: " + spec.path);
                    continue;
                }
                GameObject go = new GameObject(spec.name);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.sortingLayerName = "Player"; // Same layer as Player for true Y-sorting!
                sr.sortingOrder = 0;
                sr.spriteSortPoint = SpriteSortPoint.Pivot;
                if (litMat != null) sr.sharedMaterial = litMat;

                if (spec.solid)
                {
                    var col = go.AddComponent<BoxCollider2D>();
                    col.size = spec.colSize;
                    col.offset = spec.colOffset;
                }

                string prefabPath = $"{PrefabsRoot}/Furniture/{spec.name}.prefab";
                GameObject pf = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                UnityEngine.Object.DestroyImmediate(go);
                prefabs[spec.name] = pf;
            }

            // Decoration & Door specs: (spriteRelPath, prefabName, folder, sortingLayer, sortingOrder, solid, colSize, colOffset)
            var decorSpecs = new (string path, string name, string folder, string layer, int order, bool solid, Vector2 colSize, Vector2 colOffset)[]
            {
                ("Tilesets/Doors/door_hospital_closed.png", "PF_Door_Closed", "Environment", "WalkInfront", 2, false, Vector2.zero, Vector2.zero),
                ("Tilesets/Doors/door_hospital_open.png", "PF_Door_Open", "Environment", "WalkInfront", 2, false, Vector2.zero, Vector2.zero),
                ("Tilesets/Doors/door_restricted_closed.png", "PF_Door_Restricted", "Environment", "WalkInfront", 2, false, Vector2.zero, Vector2.zero),
                ("Tilesets/Doors/door_double_closed.png", "PF_Door_DoubleClosed", "Environment", "WalkInfront", 2, false, Vector2.zero, Vector2.zero),
                ("Tilesets/Doors/door_double_open.png", "PF_Door_DoubleOpen", "Environment", "WalkInfront", 2, false, Vector2.zero, Vector2.zero),
                ("Tilesets/Doors/door_frame_32x32.png", "PF_Door_Frame", "Environment", "WalkInfront", 2, false, Vector2.zero, Vector2.zero),

                ("Decorations/window_hospital.png", "PF_Window", "Decorations", "WalkInfront", 2, false, Vector2.zero, Vector2.zero),
                ("Decorations/window_hospital_cracked.png", "PF_WindowCracked", "Decorations", "WalkInfront", 2, false, Vector2.zero, Vector2.zero),
                ("Decorations/wall_light.png", "PF_WallLight", "Decorations", "WalkInfront", 3, false, Vector2.zero, Vector2.zero),
                ("Decorations/fluorescent_lamp.png", "PF_FluorescentLamp", "Decorations", "WalkInfront", 3, false, Vector2.zero, Vector2.zero),
                ("Decorations/hospital_sign.png", "PF_HospitalSign", "Decorations", "WalkInfront", 3, false, Vector2.zero, Vector2.zero),
                ("Decorations/exit_sign.png", "PF_ExitSign", "Decorations", "WalkInfront", 3, false, Vector2.zero, Vector2.zero),
                ("Decorations/room_number_plaque.png", "PF_RoomPlaque", "Decorations", "WalkInfront", 3, false, Vector2.zero, Vector2.zero),
                ("Decorations/electrical_panel.png", "PF_ElectricalPanel", "Decorations", "WalkInfront", 2, false, Vector2.zero, Vector2.zero),
                ("Decorations/wall_pipes_h.png", "PF_WallPipes", "Decorations", "WalkInfront", 2, false, Vector2.zero, Vector2.zero),
                ("Decorations/wall_crack.png", "PF_WallCrack", "Decorations", "WalkInfront", 2, false, Vector2.zero, Vector2.zero),
                ("Decorations/wall_stain.png", "PF_WallStain", "Decorations", "WalkInfront", 2, false, Vector2.zero, Vector2.zero),
                ("Decorations/notice_board.png", "PF_NoticeBoard", "Decorations", "WalkInfront", 2, false, Vector2.zero, Vector2.zero),
                ("Decorations/floor_papers.png", "PF_FloorPapers", "Decorations", "Ground", 2, false, Vector2.zero, Vector2.zero),

                // Floor-standing small props (Y-sorted on Player layer)
                ("Decorations/cardboard_boxes.png", "PF_CardboardBoxes", "Decorations", "Player", 0, true, new Vector2(1.25f, 0.7f), new Vector2(0f, 0.35f)),
                ("Decorations/mop_bucket.png", "PF_MopBucket", "Decorations", "Player", 0, true, new Vector2(0.65f, 0.55f), new Vector2(0f, 0.25f)),
                ("Decorations/trash_bin.png", "PF_TrashBin", "Decorations", "Player", 0, true, new Vector2(0.6f, 0.5f), new Vector2(0f, 0.25f)),
            };

            foreach (var spec in decorSpecs)
            {
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/{spec.path}");
                if (sp == null)
                {
                    Debug.LogWarning("[HospitalBuilder] Missing decoration sprite: " + spec.path);
                    continue;
                }
                GameObject go = new GameObject(spec.name);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.sortingLayerName = spec.layer;
                sr.sortingOrder = spec.order;
                sr.spriteSortPoint = spec.layer == "Player" ? SpriteSortPoint.Pivot : SpriteSortPoint.Center;
                if (litMat != null) sr.sharedMaterial = litMat;

                if (spec.solid)
                {
                    var col = go.AddComponent<BoxCollider2D>();
                    col.size = spec.colSize;
                    col.offset = spec.colOffset;
                }

                string prefabPath = $"{PrefabsRoot}/{spec.folder}/{spec.name}.prefab";
                GameObject pf = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                UnityEngine.Object.DestroyImmediate(go);
                prefabs[spec.name] = pf;
            }

            Debug.Log($"[HospitalBuilder] Created/updated {prefabs.Count} reusable Prefabs.");
            return prefabs;
        }

        private static void BuildHospitalScene(Dictionary<string, Tile> tiles, Dictionary<string, GameObject> prefabs)
        {
            Scene newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Material litMat = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");

            // 1. Grid & Tilemap Hierarchy (exact Section 8 hierarchy)
            GameObject gridObj = new GameObject("Grid");
            var grid = gridObj.AddComponent<Grid>();
            grid.cellSize = new Vector3(1f, 1f, 0f);
            grid.cellLayout = GridLayout.CellLayout.Rectangle;

            Tilemap groundTm = CreateTilemapChild(gridObj.transform, "Ground_Tilemap", "Ground", 0, litMat, false);
            Tilemap floorDetailsTm = CreateTilemapChild(gridObj.transform, "FloorDetails_Tilemap", "Ground", 1, litMat, false);
            Tilemap wallsTm = CreateTilemapChild(gridObj.transform, "Walls_Tilemap", "WalkInfront", 0, litMat, false);
            Tilemap wallDetailsTm = CreateTilemapChild(gridObj.transform, "WallDetails_Tilemap", "WalkInfront", 1, litMat, false);
            Tilemap collisionTm = CreateTilemapChild(gridObj.transform, "Collision_Tilemap", "Collision", 0, litMat, true);
            Tilemap decorationsTm = CreateTilemapChild(gridObj.transform, "Decorations_Tilemap", "Decor", 0, litMat, false);

            // 2. Define Floorplan & Paint Tilemaps
            floorGrid = new int[MapW, MapH];
            doorwayGrid = new bool[MapW, MapH];

            // Carve all 8 interconnected zones
            CarveRect(38, 4, 73, 19, 1);    // A. Main Entrance (Lobby & Reception)
            CarveRect(10, 23, 101, 30, 2);  // B1. Main Horizontal Corridor
            CarveRect(10, 31, 17, 60, 2);   // B2. West Vertical Wing
            CarveRect(52, 31, 59, 60, 2);   // B3. Center-East Vertical Wing
            CarveRect(94, 31, 101, 60, 2);  // B4. Far-East Vertical Wing

            CarveRect(21, 34, 34, 45, 1);   // C1. Patient Room 101
            CarveRect(21, 49, 34, 60, 1);   // C2. Patient Room 102
            CarveRect(38, 34, 48, 45, 1);   // C3. Patient Room 103
            CarveRect(38, 49, 48, 60, 1);   // C4. Patient Room 104

            CarveRect(10, 6, 34, 19, 1);    // D. Nurse Station
            CarveRect(63, 34, 89, 48, 3);   // E. Operating Room (sterile floor)
            CarveRect(78, 6, 101, 19, 4);   // F. Storage Room (concrete floor)

            CarveRect(10, 64, 101, 72, 2);  // G. Looping Corridor (North Spine)
            CarveRect(63, 52, 90, 60, 1);   // H. Restricted Area (Examination Room)

            // Carve generous doorways (3-4 tiles wide so player's existing 0.72x2 collider moves freely)
            CarveDoorway(53, 20, 58, 22, 2); // Main Entrance -> Main Corridor (6 wide)
            CarveDoorway(20, 20, 24, 22, 1); // Nurse Station -> Main Corridor (5 wide)
            CarveDoorway(87, 20, 90, 22, 4); // Storage Room -> Main Corridor (4 wide)

            CarveDoorway(18, 38, 20, 41, 1); // West Wing -> Patient Room 101
            CarveDoorway(18, 53, 20, 56, 1); // West Wing -> Patient Room 102
            CarveDoorway(49, 38, 51, 41, 1); // Center-East Wing -> Patient Room 103
            CarveDoorway(49, 53, 51, 56, 1); // Center-East Wing -> Patient Room 104

            CarveDoorway(74, 31, 77, 33, 3); // Main Corridor -> Operating Room (double door)
            CarveDoorway(60, 39, 62, 42, 3); // Center-East Wing -> Operating Room

            CarveDoorway(12, 61, 15, 63, 2); // West Wing -> Looping Corridor
            CarveDoorway(54, 61, 57, 63, 2); // Center-East Wing -> Looping Corridor
            CarveDoorway(96, 61, 99, 63, 2); // Far-East Wing -> Looping Corridor

            CarveDoorway(91, 54, 93, 57, 1); // Far-East Wing -> Restricted Area

            PaintTilemaps(tiles, groundTm, floorDetailsTm, wallsTm, wallDetailsTm, collisionTm, decorationsTm);

            // Force TilemapCollider2D & CompositeCollider2D geometry generation so wall collision is baked into the scene
            collisionTm.CompressBounds();
            collisionTm.RefreshAllTiles();
            var tmCol = collisionTm.GetComponent<TilemapCollider2D>();
            var compCol = collisionTm.GetComponent<CompositeCollider2D>();
            if (tmCol != null) tmCol.ProcessTilemapChanges();
            if (compCol != null) compCol.GenerateGeometry();

            // 3. Create Zone Markers
            GameObject zonesRoot = new GameObject("HospitalZones");
            AddZoneMarker(zonesRoot.transform, "MainEntrance", "Entrance", new RectInt(38, 4, 36, 16), false, false);
            AddZoneMarker(zonesRoot.transform, "MainCorridor", "Corridor", new RectInt(10, 23, 92, 8), false, false);
            AddZoneMarker(zonesRoot.transform, "PatientRoom_101", "PatientRoom", new RectInt(21, 34, 14, 12), false, false);
            AddZoneMarker(zonesRoot.transform, "PatientRoom_102", "PatientRoom", new RectInt(21, 49, 14, 12), false, false);
            AddZoneMarker(zonesRoot.transform, "PatientRoom_103", "PatientRoom", new RectInt(38, 34, 11, 12), false, false);
            AddZoneMarker(zonesRoot.transform, "PatientRoom_104", "PatientRoom", new RectInt(38, 49, 11, 12), false, false);
            AddZoneMarker(zonesRoot.transform, "NurseStation", "NurseStation", new RectInt(10, 6, 25, 14), false, false);
            AddZoneMarker(zonesRoot.transform, "OperatingRoom", "OperatingRoom", new RectInt(63, 34, 27, 15), false, false);
            AddZoneMarker(zonesRoot.transform, "StorageRoom", "StorageRoom", new RectInt(78, 6, 24, 14), false, false);
            AddZoneMarker(zonesRoot.transform, "LoopingCorridor", "LoopingCorridor", new RectInt(10, 64, 92, 9), true, false);
            AddZoneMarker(zonesRoot.transform, "RestrictedArea", "RestrictedArea", new RectInt(63, 52, 28, 9), false, true);

            // 4. Populate Furniture, Doors & Decorations
            GameObject envRoot = new GameObject("EnvironmentObjects");
            GameObject furnitureRoot = new GameObject("Furniture");
            furnitureRoot.transform.SetParent(envRoot.transform);
            GameObject decorRoot = new GameObject("Decorations");
            decorRoot.transform.SetParent(envRoot.transform);
            GameObject doorsRoot = new GameObject("Doors");
            doorsRoot.transform.SetParent(envRoot.transform);

            PopulateAllAreas(prefabs, furnitureRoot.transform, decorRoot.transform, doorsRoot.transform);

            // 5. Integrate Existing Player from week1.unity
            GameObject player = IntegrateExistingPlayer(newScene, new Vector3(55.5f, 9.5f, 0f));

            // 6. Configure Main Camera
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.094f, 0.118f, 0.141f, 1f); // #181E24
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1000f;
            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<UniversalAdditionalCameraData>();
            camObj.transform.position = new Vector3(55.5f, 9.5f, -10f);

            var follow = camObj.AddComponent<CameraFollow2D>();
            if (player != null)
            {
                follow.SetTarget(player.transform);
            }
            follow.SetBounds(new Vector2(6f, 2f), new Vector2(106f, 78f));

            // 7. URP 2D Lighting Setup
            SetupLighting();

            // 8. Save Scene and register in Build Settings
            EditorSceneManager.SaveScene(newScene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            Debug.Log("[HospitalBuilder] Saved scene to " + ScenePath);
        }

        private static Tilemap CreateTilemapChild(Transform parent, string name, string sortingLayer, int order, Material mat, bool isCollision)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tm = go.AddComponent<Tilemap>();
            var tr = go.AddComponent<TilemapRenderer>();
            tr.sortingLayerName = sortingLayer;
            tr.sortingOrder = order;
            if (mat != null) tr.sharedMaterial = mat;

            if (isCollision)
            {
                tr.enabled = false;
                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Static;
                var tmCol = go.AddComponent<TilemapCollider2D>();
                tmCol.compositeOperation = Collider2D.CompositeOperation.Merge;
                var compCol = go.AddComponent<CompositeCollider2D>();
                compCol.geometryType = CompositeCollider2D.GeometryType.Polygons;
                compCol.generationType = CompositeCollider2D.GenerationType.Synchronous;
                go.AddComponent<TilemapCollisionSync>();
            }
            return tm;
        }

        private static void CarveRect(int x0, int y0, int x1, int y1, int floorType)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    if (x >= 0 && x < MapW && y >= 0 && y < MapH)
                    {
                        floorGrid[x, y] = floorType;
                    }
                }
            }
        }

        private static void CarveDoorway(int x0, int y0, int x1, int y1, int floorType)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    if (x >= 0 && x < MapW && y >= 0 && y < MapH)
                    {
                        floorGrid[x, y] = floorType;
                        doorwayGrid[x, y] = true;
                    }
                }
            }
        }

        private static bool IsFloor(int x, int y)
        {
            if (x < 0 || x >= MapW || y < 0 || y >= MapH) return false;
            return floorGrid[x, y] != 0;
        }

        private static void PaintTilemaps(
            Dictionary<string, Tile> tiles,
            Tilemap groundTm,
            Tilemap floorDetailsTm,
            Tilemap wallsTm,
            Tilemap wallDetailsTm,
            Tilemap collisionTm,
            Tilemap decorationsTm)
        {
            var rng = new System.Random(42);

            Tile tFloor1 = tiles["floor_standard_01"];
            Tile tFloor2 = tiles["floor_standard_02"];
            Tile tFloor3 = tiles["floor_standard_03"];
            Tile tDirty = tiles["floor_dirty_01"];
            Tile tCracked = tiles["floor_cracked_01"];
            Tile tScratched = tiles["floor_scratched_01"];
            Tile tDiscolored = tiles["floor_discolored_01"];
            Tile tWallShadow = tiles["floor_wall_shadow"];
            Tile tStripeH = tiles["floor_corridor_stripe_h"];
            Tile tStripeV = tiles["floor_corridor_stripe_v"];
            Tile tOR = tiles["floor_operating_room"];
            Tile tConc = tiles["floor_storage_concrete"];
            Tile tThreshH = tiles["floor_threshold_h"];
            Tile tThreshV = tiles["floor_threshold_v"];

            Tile tWallUpperClean = tiles["wall_upper_clean"];
            Tile tWallUpperFaded = tiles["wall_upper_faded"];
            Tile tWallUpperDamaged = tiles["wall_upper_damaged"];
            Tile tWallUpperStained = tiles["wall_upper_stained"];
            Tile tWallLowerClean = tiles["wall_lower_clean"];
            Tile tWallLowerDamaged = tiles["wall_lower_damaged"];
            Tile tWallLowerStained = tiles["wall_lower_stained"];
            Tile tCapSolid = tiles["wall_cap_solid"];
            Tile tCapHorizTop = tiles["wall_cap_horiz_top"];
            Tile tSideLeft = tiles["wall_side_left"];
            Tile tSideRight = tiles["wall_side_right"];

            // Pass 1: Floors & subtle floor deterioration
            for (int y = 0; y < MapH; y++)
            {
                for (int x = 0; x < MapW; x++)
                {
                    int ft = floorGrid[x, y];
                    if (ft == 0) continue;

                    Vector3Int pos = new Vector3Int(x, y, 0);
                    Tile chosen = tFloor1;

                    if (ft == 3)
                    {
                        chosen = tOR;
                    }
                    else if (ft == 4)
                    {
                        chosen = tConc;
                    }
                    else if (ft == 2)
                    {
                        // Corridor with repeating subtle guide stripe
                        if (y == 26 || y == 68)
                        {
                            chosen = tStripeH;
                        }
                        else if ((x == 13 || x == 55 || x == 97) && (y >= 31 && y <= 63))
                        {
                            chosen = tStripeV;
                        }
                        else
                        {
                            chosen = ((x + y) % 2 == 0) ? tFloor1 : tFloor2;
                        }
                    }
                    else
                    {
                        int v = rng.Next(100);
                        if (v < 50) chosen = tFloor1;
                        else if (v < 80) chosen = tFloor2;
                        else chosen = tFloor3;
                    }

                    // Subtle deterioration (avoiding Looping Corridor stripe uniformity)
                    if (!doorwayGrid[x, y] && ft != 3 && !(y >= 64 && y <= 72))
                    {
                        int r = rng.Next(100);
                        if (r < 4) chosen = tDirty;
                        else if (r < 6) chosen = tCracked;
                        else if (r < 9) chosen = tScratched;
                        else if (r < 11) chosen = tDiscolored;
                    }

                    groundTm.SetTile(pos, chosen);

                    // Threshold strips in doorways
                    if (doorwayGrid[x, y])
                    {
                        if (y == 21 || y == 32 || y == 62)
                            floorDetailsTm.SetTile(pos, tThreshH);
                        else if (x == 19 || x == 50 || x == 61 || x == 92)
                            floorDetailsTm.SetTile(pos, tThreshV);
                    }

                    // Cast shadow right below North walls
                    if (!IsFloor(x, y + 1))
                    {
                        floorDetailsTm.SetTile(pos, tWallShadow);
                    }
                }
            }

            // Pass 2: Walls (2-tile-high North-facing walls + caps + collision)
            for (int y = 0; y < MapH; y++)
            {
                for (int x = 0; x < MapW; x++)
                {
                    if (IsFloor(x, y)) continue;

                    Vector3Int pos = new Vector3Int(x, y, 0);
                    bool floorSouth = IsFloor(x, y - 1);
                    bool floorSouth2 = IsFloor(x, y - 2);
                    bool floorNorth = IsFloor(x, y + 1);
                    bool floorEast = IsFloor(x + 1, y);
                    bool floorWest = IsFloor(x - 1, y);

                    // Check if within 3 tiles of any floor (so we don't fill empty far outer margin unnecessarily)
                    bool nearFloor = false;
                    for (int dy = -3; dy <= 3 && !nearFloor; dy++)
                        for (int dx = -2; dx <= 2 && !nearFloor; dx++)
                            if (IsFloor(x + dx, y + dy)) nearFloor = true;

                    if (!nearFloor) continue;

                    bool inLooping = (y >= 72 && y <= 76);

                    if (floorSouth)
                    {
                        // Lower front wall face (ceramic tiles + baseboard)
                        Tile lw = tWallLowerClean;
                        if (!inLooping)
                        {
                            int r = rng.Next(100);
                            if (r < 6) lw = tWallLowerDamaged;
                            else if (r < 12) lw = tWallLowerStained;
                        }
                        wallsTm.SetTile(pos, lw);
                        collisionTm.SetTile(pos, tCapSolid);
                    }
                    else if (floorSouth2)
                    {
                        // Upper front wall face (hospital green painted surface)
                        Tile uw = tWallUpperClean;
                        if (!inLooping)
                        {
                            int r = rng.Next(100);
                            if (r < 18) uw = tWallUpperFaded;
                            else if (r < 24) uw = tWallUpperDamaged;
                            else if (r < 30) uw = tWallUpperStained;
                        }
                        wallsTm.SetTile(pos, uw);
                        collisionTm.SetTile(pos, tCapSolid);
                    }
                    else
                    {
                        // Wall cap / side wall / divider
                        Tile cap = tCapSolid;
                        if (floorNorth) cap = tCapHorizTop;
                        else if (floorEast && !floorWest) cap = tSideLeft;
                        else if (floorWest && !floorEast) cap = tSideRight;

                        wallsTm.SetTile(pos, cap);
                        // Put collision on all boundary wall tiles adjacent to walkable floor
                        if (floorNorth || floorEast || floorWest ||
                            IsFloor(x + 1, y + 1) || IsFloor(x - 1, y + 1) ||
                            IsFloor(x + 1, y - 1) || IsFloor(x - 1, y - 1))
                        {
                            collisionTm.SetTile(pos, tCapSolid);
                        }
                    }
                }
            }
        }

        private static GameObject Spawn(Dictionary<string, GameObject> prefabs, string key, Transform parent, float x, float y, string customName = null)
        {
            if (!prefabs.TryGetValue(key, out GameObject pf) || pf == null)
            {
                Debug.LogWarning("[HospitalBuilder] Prefab missing: " + key);
                return null;
            }
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            inst.transform.position = new Vector3(x, y, 0f);
            if (!string.IsNullOrEmpty(customName)) inst.name = customName;
            return inst;
        }

        private static void PopulateAllAreas(
            Dictionary<string, GameObject> pf,
            Transform furn,
            Transform decor,
            Transform doors)
        {
            // =========================================================
            // A. MAIN ENTRANCE (x: 38..73, y: 4..19)
            // =========================================================
            // South outer entrance double doors + exit sign
            Spawn(pf, "PF_Door_DoubleClosed", doors, 55.5f, 3.0f, "MainEntrance_DoubleDoors");
            Spawn(pf, "PF_ExitSign", decor, 55.5f, 21.3f, "MainEntrance_CorridorSign");
            Spawn(pf, "PF_HospitalSign", decor, 46.0f, 21.1f, "Reception_Sign");
            Spawn(pf, "PF_NoticeBoard", decor, 64.5f, 20.9f, "Lobby_NoticeBoard");
            Spawn(pf, "PF_Window", decor, 41.5f, 21.0f);
            Spawn(pf, "PF_Window", decor, 69.5f, 21.0f);
            Spawn(pf, "PF_WallLight", decor, 50.5f, 21.2f);
            Spawn(pf, "PF_WallLight", decor, 60.5f, 21.2f);

            // Reception Desk (West side of Lobby)
            Spawn(pf, "PF_NurseCounter", furn, 43.0f, 14.2f, "Reception_Counter_1");
            Spawn(pf, "PF_ReceptionCounter", furn, 46.0f, 14.2f, "Reception_Counter_2");
            Spawn(pf, "PF_ComputerDesk", furn, 41.5f, 17.5f, "Reception_BackDesk");
            Spawn(pf, "PF_OfficeChair", furn, 43.5f, 16.0f);
            Spawn(pf, "PF_FilingCabinet", furn, 39.5f, 18.2f);
            Spawn(pf, "PF_FilingCabinet", furn, 40.6f, 18.2f);
            Spawn(pf, "PF_TrashBin", decor, 48.2f, 15.0f);

            // Waiting Area (East side of Lobby)
            Spawn(pf, "PF_WaitingChairsRow", furn, 65.0f, 15.5f, "Waiting_Row_North");
            Spawn(pf, "PF_WaitingChairsRow", furn, 65.0f, 10.5f, "Waiting_Row_South");
            Spawn(pf, "PF_WaitingChairsRow", furn, 69.5f, 15.5f, "Waiting_Row_East1");
            Spawn(pf, "PF_TrashBin", decor, 61.5f, 17.5f);
            Spawn(pf, "PF_Wheelchair", furn, 71.0f, 7.5f, "Lobby_Wheelchair");
            Spawn(pf, "PF_FloorPapers", decor, 52.0f, 13.0f);
            Spawn(pf, "PF_FloorPapers", decor, 62.5f, 8.0f);

            // =========================================================
            // B. MAIN CORRIDOR (x: 10..101, y: 23..30)
            // =========================================================
            for (int x = 14; x <= 98; x += 12)
            {
                if (x >= 72 && x <= 79) continue; // Operating room double door area
                Spawn(pf, "PF_FluorescentLamp", decor, x, 32.3f);
            }
            Spawn(pf, "PF_HospitalSign", decor, 22.0f, 32.0f, "Sign_WestWing");
            Spawn(pf, "PF_HospitalSign", decor, 75.5f, 32.5f, "Sign_OperatingRoom");
            Spawn(pf, "PF_WallPipes", decor, 30.0f, 31.8f);
            Spawn(pf, "PF_WallPipes", decor, 86.0f, 31.8f);
            Spawn(pf, "PF_ElectricalPanel", decor, 91.5f, 31.5f);
            Spawn(pf, "PF_WallCrack", decor, 44.0f, 31.6f);
            Spawn(pf, "PF_WallStain", decor, 66.0f, 31.2f);

            // Corridor props (leaving wide central walkway clear!)
            Spawn(pf, "PF_Gurney", furn, 32.0f, 29.0f, "Corridor_Gurney");
            Spawn(pf, "PF_WaitingChairsRow", furn, 44.0f, 29.2f, "Corridor_WaitingBench");
            Spawn(pf, "PF_Wheelchair", furn, 83.0f, 29.0f, "Corridor_Wheelchair");
            Spawn(pf, "PF_TrashBin", decor, 37.0f, 29.2f);
            Spawn(pf, "PF_TrashBin", decor, 64.0f, 29.2f);
            Spawn(pf, "PF_FloorPapers", decor, 50.0f, 25.0f);

            // Operating Room double door frame on Main Corridor north wall
            Spawn(pf, "PF_Door_DoubleOpen", doors, 75.5f, 31.9f, "OperatingRoom_DoubleDoor");

            // =========================================================
            // C. PATIENT ROOMS (4 Distinct Arrangements)
            // =========================================================
            // Patient Room 101 (x: 21..34, y: 34..45)
            Spawn(pf, "PF_Window", decor, 26.5f, 47.0f);
            Spawn(pf, "PF_Window", decor, 31.5f, 47.0f);
            Spawn(pf, "PF_WallLight", decor, 23.0f, 47.2f);
            Spawn(pf, "PF_RoomPlaque", decor, 16.5f, 42.5f, "Plaque_101");
            Spawn(pf, "PF_HospitalBed_V_Clean", furn, 29.5f, 41.5f, "Room101_Bed");
            Spawn(pf, "PF_BedsideCabinet", furn, 32.2f, 43.2f);
            Spawn(pf, "PF_IVStand", furn, 27.6f, 43.0f);
            Spawn(pf, "PF_VitalsMonitor", furn, 25.2f, 43.5f);
            Spawn(pf, "PF_ChairSingle", furn, 32.0f, 36.0f);
            Spawn(pf, "PF_TrashBin", decor, 22.5f, 44.0f);

            // Patient Room 102 (x: 21..34, y: 49..60)
            Spawn(pf, "PF_WindowCracked", decor, 27.5f, 62.0f);
            Spawn(pf, "PF_WallLight", decor, 23.0f, 62.2f);
            Spawn(pf, "PF_WallStain", decor, 32.0f, 61.5f);
            Spawn(pf, "PF_RoomPlaque", decor, 16.5f, 57.5f, "Plaque_102");
            Spawn(pf, "PF_HospitalBed_H", furn, 31.2f, 55.5f, "Room102_Bed");
            Spawn(pf, "PF_BedsideCabinet", furn, 32.5f, 58.2f);
            Spawn(pf, "PF_MedicalTray", furn, 28.0f, 58.2f);
            Spawn(pf, "PF_Wheelchair", furn, 24.0f, 51.0f);
            Spawn(pf, "PF_ChairSingle", furn, 29.0f, 51.0f);
            Spawn(pf, "PF_FloorPapers", decor, 26.0f, 53.5f);

            // Patient Room 103 (x: 38..48, y: 34..45)
            Spawn(pf, "PF_Window", decor, 43.0f, 47.0f);
            Spawn(pf, "PF_WallLight", decor, 46.5f, 47.2f);
            Spawn(pf, "PF_WallCrack", decor, 40.0f, 46.8f);
            Spawn(pf, "PF_RoomPlaque", decor, 53.5f, 42.5f, "Plaque_103");
            Spawn(pf, "PF_HospitalBed_V_Worn", furn, 40.8f, 41.2f, "Room103_Bed");
            Spawn(pf, "PF_BedsideCabinet", furn, 43.3f, 43.0f);
            Spawn(pf, "PF_IVStand", furn, 39.2f, 43.0f);
            Spawn(pf, "PF_VitalsMonitor", furn, 45.8f, 43.5f);
            Spawn(pf, "PF_ChairSingle", furn, 40.0f, 36.0f);
            Spawn(pf, "PF_ChairSingle", furn, 42.0f, 36.0f);

            // Patient Room 104 (x: 38..48, y: 49..60 - Two-bed ward)
            Spawn(pf, "PF_Window", decor, 40.5f, 62.0f);
            Spawn(pf, "PF_Window", decor, 45.5f, 62.0f);
            Spawn(pf, "PF_NoticeBoard", decor, 43.0f, 61.9f);
            Spawn(pf, "PF_RoomPlaque", decor, 53.5f, 57.5f, "Plaque_104");
            Spawn(pf, "PF_HospitalBed_V_Worn", furn, 40.5f, 56.5f, "Room104_BedA");
            Spawn(pf, "PF_HospitalBed_V_Clean", furn, 45.8f, 56.5f, "Room104_BedB");
            Spawn(pf, "PF_BedsideCabinet", furn, 43.1f, 58.2f);
            Spawn(pf, "PF_IVStand", furn, 43.1f, 55.2f);
            Spawn(pf, "PF_Wheelchair", furn, 40.2f, 51.0f);
            Spawn(pf, "PF_TrashBin", decor, 47.0f, 51.0f);

            // =========================================================
            // D. NURSE STATION (x: 10..34, y: 6..19)
            // =========================================================
            Spawn(pf, "PF_HospitalSign", decor, 15.0f, 21.1f, "NurseStation_Sign");
            Spawn(pf, "PF_NoticeBoard", decor, 29.0f, 21.0f);
            Spawn(pf, "PF_FluorescentLamp", decor, 15.0f, 21.4f);
            Spawn(pf, "PF_FluorescentLamp", decor, 29.0f, 21.4f);

            // Reception counter & desks
            Spawn(pf, "PF_NurseCounter", furn, 15.5f, 14.0f, "Nurse_Counter_1");
            Spawn(pf, "PF_ReceptionCounter", furn, 18.5f, 14.0f, "Nurse_Counter_2");
            Spawn(pf, "PF_ComputerDesk", furn, 13.0f, 10.0f);
            Spawn(pf, "PF_ComputerDesk", furn, 17.5f, 10.0f);
            Spawn(pf, "PF_OfficeChair", furn, 13.0f, 8.5f);
            Spawn(pf, "PF_OfficeChair", furn, 17.5f, 8.5f);
            Spawn(pf, "PF_OfficeChair", furn, 16.0f, 12.6f);

            // Medical records, filing cabinets & shelves
            Spawn(pf, "PF_FilingCabinet", furn, 26.5f, 17.8f);
            Spawn(pf, "PF_FilingCabinet", furn, 27.7f, 17.8f);
            Spawn(pf, "PF_FilingCabinet", furn, 28.9f, 17.8f);
            Spawn(pf, "PF_MedicineCabinet", furn, 31.8f, 17.8f);
            Spawn(pf, "PF_StorageShelf", furn, 30.5f, 8.5f);
            Spawn(pf, "PF_StorageShelf", furn, 25.5f, 8.5f);
            Spawn(pf, "PF_TrashBin", decor, 11.2f, 17.5f);
            Spawn(pf, "PF_FloorPapers", decor, 23.0f, 13.5f);
            Spawn(pf, "PF_FloorPapers", decor, 27.5f, 11.5f);

            // =========================================================
            // E. OPERATING ROOM (x: 63..89, y: 34..48)
            // =========================================================
            Spawn(pf, "PF_FluorescentLamp", decor, 69.0f, 50.3f);
            Spawn(pf, "PF_FluorescentLamp", decor, 76.0f, 50.3f);
            Spawn(pf, "PF_FluorescentLamp", decor, 83.0f, 50.3f);
            Spawn(pf, "PF_WallPipes", decor, 65.5f, 49.8f);
            Spawn(pf, "PF_ElectricalPanel", decor, 87.5f, 49.5f);

            // Central Operating Table + Surgical Lighting + Monitors
            Spawn(pf, "PF_OperatingTable", furn, 76.0f, 41.0f, "OperatingRoom_Table");
            Spawn(pf, "PF_SurgicalLamp", furn, 76.0f, 43.2f, "OperatingRoom_SurgicalLamp");
            Spawn(pf, "PF_VitalsMonitor", furn, 72.2f, 42.5f);
            Spawn(pf, "PF_VitalsMonitor", furn, 79.8f, 42.5f);
            Spawn(pf, "PF_MedicalTray", furn, 72.5f, 39.2f);
            Spawn(pf, "PF_MedicalTray", furn, 79.5f, 39.2f);
            Spawn(pf, "PF_IVStand", furn, 74.0f, 42.8f);

            // North wall cabinets & parked gurney
            Spawn(pf, "PF_MedicineCabinet", furn, 68.0f, 47.0f);
            Spawn(pf, "PF_MedicineCabinet", furn, 72.0f, 47.0f);
            Spawn(pf, "PF_MedicineCabinet", furn, 82.0f, 47.0f);
            Spawn(pf, "PF_Gurney", furn, 85.5f, 36.5f);
            Spawn(pf, "PF_TrashBin", decor, 65.0f, 46.8f);

            // =========================================================
            // F. STORAGE ROOM (x: 78..101, y: 6..19)
            // =========================================================
            Spawn(pf, "PF_ElectricalPanel", decor, 80.5f, 20.6f);
            Spawn(pf, "PF_WallPipes", decor, 95.0f, 20.8f);
            Spawn(pf, "PF_WallLight", decor, 84.0f, 21.2f);
            Spawn(pf, "PF_WallLight", decor, 94.0f, 21.2f);
            Spawn(pf, "PF_WallCrack", decor, 99.0f, 20.8f);

            // Shelves, boxes, cleaning equipment, old furniture
            Spawn(pf, "PF_StorageShelf", furn, 81.5f, 17.5f);
            Spawn(pf, "PF_StorageShelf", furn, 94.5f, 17.5f);
            Spawn(pf, "PF_StorageShelf", furn, 98.5f, 17.5f);
            Spawn(pf, "PF_StorageShelf", furn, 81.5f, 8.0f);
            Spawn(pf, "PF_StorageShelf", furn, 86.0f, 8.0f);

            Spawn(pf, "PF_CardboardBoxes", decor, 80.5f, 13.0f);
            Spawn(pf, "PF_CardboardBoxes", decor, 82.5f, 12.2f);
            Spawn(pf, "PF_CardboardBoxes", decor, 97.5f, 11.5f);
            Spawn(pf, "PF_CardboardBoxes", decor, 99.2f, 10.5f);
            Spawn(pf, "PF_MopBucket", decor, 85.5f, 16.5f);
            Spawn(pf, "PF_Wheelchair", furn, 93.0f, 8.5f);
            Spawn(pf, "PF_Gurney", furn, 97.0f, 7.5f);
            Spawn(pf, "PF_FilingCabinet", furn, 79.2f, 10.5f);
            Spawn(pf, "PF_FloorPapers", decor, 90.0f, 13.0f);

            // =========================================================
            // G. LOOPING CORRIDOR (x: 10..101, y: 64..72)
            // Strictly repeating architectural rhythm every 12 tiles!
            // =========================================================
            for (int x = 16; x <= 90; x += 12)
            {
                Spawn(pf, "PF_Door_Closed", doors, x, 73.9f, $"LoopingDoor_{x}");
                Spawn(pf, "PF_RoomPlaque", decor, x + 2.0f, 74.2f, $"LoopingPlaque_{x}");
                Spawn(pf, "PF_FluorescentLamp", decor, x + 6.0f, 74.3f, $"LoopingLamp_{x}");
                Spawn(pf, "PF_ChairSingle", furn, x + 4.5f, 71.2f, $"LoopingChair_{x}");
                Spawn(pf, "PF_TrashBin", decor, x + 7.5f, 71.2f, $"LoopingBin_{x}");
            }

            // =========================================================
            // H. RESTRICTED AREA (x: 63..90, y: 52..60)
            // =========================================================
            Spawn(pf, "PF_Door_Restricted", doors, 88.0f, 61.9f, "Restricted_DecorativeDoor");
            Spawn(pf, "PF_ElectricalPanel", decor, 92.0f, 59.5f);
            Spawn(pf, "PF_HospitalSign", decor, 76.0f, 62.0f, "Restricted_Sign");
            Spawn(pf, "PF_NoticeBoard", decor, 68.5f, 61.9f, "Restricted_CaseBoard");
            Spawn(pf, "PF_WindowCracked", decor, 82.0f, 62.0f);
            Spawn(pf, "PF_WallLight", decor, 72.0f, 62.2f);
            Spawn(pf, "PF_WallLight", decor, 85.0f, 62.2f);

            // Examination room & narrative storytelling objects
            Spawn(pf, "PF_ComputerDesk", furn, 67.0f, 58.2f, "Restricted_ExamDesk");
            Spawn(pf, "PF_OfficeChair", furn, 67.0f, 56.8f);
            Spawn(pf, "PF_FilingCabinet", furn, 64.2f, 58.5f);
            Spawn(pf, "PF_FilingCabinet", furn, 65.4f, 58.5f);
            Spawn(pf, "PF_Gurney", furn, 76.5f, 56.5f, "Restricted_ExamGurney");
            Spawn(pf, "PF_VitalsMonitor", furn, 74.0f, 58.5f);
            Spawn(pf, "PF_MedicalTray", furn, 79.5f, 57.5f);
            Spawn(pf, "PF_MedicineCabinet", furn, 83.5f, 58.8f);
            Spawn(pf, "PF_FloorPapers", decor, 71.0f, 54.5f);
            Spawn(pf, "PF_FloorPapers", decor, 81.0f, 54.0f);
        }

        private static GameObject IntegrateExistingPlayer(Scene targetScene, Vector3 spawnPos)
        {
            Scene week1 = EditorSceneManager.OpenScene(Week1ScenePath, OpenSceneMode.Additive);
            GameObject existingPlayer = null;
            foreach (GameObject root in week1.GetRootGameObjects())
            {
                if (root.name == "Player")
                {
                    existingPlayer = root;
                    break;
                }
            }

            GameObject clonedPlayer = null;
            if (existingPlayer != null)
            {
                clonedPlayer = UnityEngine.Object.Instantiate(existingPlayer);
                clonedPlayer.name = "Player";
                SceneManager.MoveGameObjectToScene(clonedPlayer, targetScene);
                clonedPlayer.transform.position = spawnPos;

                // Ensure SpriteSortPoint is Pivot or Center consistent with Y-sorting
                var sr = clonedPlayer.GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    sr.sortingLayerName = "Player";
                    sr.sortingOrder = 0;
                }
                Debug.Log("[HospitalBuilder] Integrated existing Player from week1.unity at " + spawnPos);
            }
            else
            {
                Debug.LogError("[HospitalBuilder] Could not find existing Player in " + Week1ScenePath);
            }

            EditorSceneManager.CloseScene(week1, true);
            return clonedPlayer;
        }

        private static void SetupLighting()
        {
            GameObject lightsRoot = new GameObject("Lighting");

            // Subtle Global Light 2D (dim cool abandoned hospital ambient)
            GameObject globalObj = new GameObject("GlobalLight_2D");
            globalObj.transform.SetParent(lightsRoot.transform);
            var globalLight = globalObj.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.color = new Color(0.42f, 0.49f, 0.50f, 1f); // Muted desaturated blue-green gray
            globalLight.intensity = 0.62f;

            // Fluorescent Point Lights across all zones
            Color fluorColor = new Color(0.78f, 0.90f, 0.85f, 1f); // Cold pale fluorescent
            Color dimWarmColor = new Color(0.82f, 0.86f, 0.78f, 1f);

            var lightPositions = new (Vector2 pos, float intensity, float radius, bool flicker, Color col)[]
            {
                // Main Entrance
                (new Vector2(55.5f, 10.5f), 0.85f, 10.5f, false, fluorColor),
                (new Vector2(44.5f, 15.0f), 0.75f, 9.0f, false, fluorColor),
                (new Vector2(66.0f, 13.5f), 0.72f, 9.0f, true, fluorColor),

                // Main Corridor
                (new Vector2(14.0f, 27.0f), 0.72f, 9.0f, false, fluorColor),
                (new Vector2(26.0f, 27.0f), 0.68f, 9.0f, true, fluorColor),
                (new Vector2(38.0f, 27.0f), 0.72f, 9.0f, false, fluorColor),
                (new Vector2(50.0f, 27.0f), 0.75f, 9.5f, false, fluorColor),
                (new Vector2(62.0f, 27.0f), 0.70f, 9.0f, false, fluorColor),
                (new Vector2(75.5f, 27.5f), 0.78f, 9.5f, false, fluorColor),
                (new Vector2(88.0f, 27.0f), 0.65f, 9.0f, true, fluorColor),
                (new Vector2(98.0f, 27.0f), 0.65f, 8.5f, false, fluorColor),

                // Vertical Wings
                (new Vector2(13.5f, 40.0f), 0.62f, 8.0f, false, fluorColor),
                (new Vector2(13.5f, 55.0f), 0.60f, 8.0f, true, fluorColor),
                (new Vector2(55.5f, 40.0f), 0.65f, 8.0f, false, fluorColor),
                (new Vector2(55.5f, 55.0f), 0.62f, 8.0f, false, fluorColor),
                (new Vector2(97.5f, 44.0f), 0.58f, 8.0f, false, fluorColor),
                (new Vector2(97.5f, 56.0f), 0.58f, 8.0f, true, fluorColor),

                // Patient Rooms
                (new Vector2(27.5f, 40.0f), 0.65f, 8.5f, false, dimWarmColor),
                (new Vector2(27.5f, 55.0f), 0.60f, 8.5f, true, dimWarmColor),
                (new Vector2(43.0f, 40.0f), 0.64f, 8.0f, false, dimWarmColor),
                (new Vector2(43.0f, 55.0f), 0.64f, 8.0f, false, dimWarmColor),

                // Nurse Station
                (new Vector2(16.0f, 13.0f), 0.78f, 9.5f, false, fluorColor),
                (new Vector2(28.0f, 13.0f), 0.70f, 9.0f, false, fluorColor),

                // Operating Room (slightly crisper sterile fluorescent)
                (new Vector2(76.0f, 41.5f), 0.92f, 11.0f, false, new Color(0.84f, 0.95f, 0.92f, 1f)),
                (new Vector2(68.0f, 42.0f), 0.65f, 8.0f, false, fluorColor),
                (new Vector2(84.0f, 42.0f), 0.65f, 8.0f, false, fluorColor),

                // Storage Room (dimmer)
                (new Vector2(85.0f, 13.0f), 0.55f, 8.5f, true, dimWarmColor),
                (new Vector2(95.0f, 13.0f), 0.52f, 8.0f, false, dimWarmColor),

                // Looping Corridor (strictly repeating identical light pools every 12 tiles!)
                (new Vector2(22.0f, 68.5f), 0.68f, 8.5f, false, fluorColor),
                (new Vector2(34.0f, 68.5f), 0.68f, 8.5f, false, fluorColor),
                (new Vector2(46.0f, 68.5f), 0.68f, 8.5f, false, fluorColor),
                (new Vector2(58.0f, 68.5f), 0.68f, 8.5f, true, fluorColor),
                (new Vector2(70.0f, 68.5f), 0.68f, 8.5f, false, fluorColor),
                (new Vector2(82.0f, 68.5f), 0.68f, 8.5f, false, fluorColor),
                (new Vector2(94.0f, 68.5f), 0.68f, 8.5f, false, fluorColor),

                // Restricted Area
                (new Vector2(71.0f, 56.5f), 0.58f, 8.5f, false, dimWarmColor),
                (new Vector2(83.0f, 56.5f), 0.56f, 8.5f, true, dimWarmColor),
            };

            for (int i = 0; i < lightPositions.Length; i++)
            {
                var lp = lightPositions[i];
                GameObject lObj = new GameObject($"FluorescentLight_{i:00}");
                lObj.transform.SetParent(lightsRoot.transform);
                lObj.transform.position = new Vector3(lp.pos.x, lp.pos.y, 0f);

                var l2d = lObj.AddComponent<Light2D>();
                l2d.lightType = Light2D.LightType.Point;
                l2d.color = lp.col;
                l2d.intensity = lp.intensity;
                l2d.pointLightInnerRadius = 1.4f;
                l2d.pointLightOuterRadius = lp.radius;
                l2d.falloffIntensity = 0.62f;

                var ctrl = lObj.AddComponent<FluorescentLightController>();
                ctrl.Configure(lp.intensity, lp.flicker);
            }
        }

        private static void AddZoneMarker(Transform parent, string name, string type, RectInt bounds, bool looping, bool restricted)
        {
            GameObject go = new GameObject($"Zone_{name}");
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(bounds.center.x, bounds.center.y, 0f);
            var marker = go.AddComponent<HospitalZoneMarker>();
            marker.zoneName = name;
            marker.zoneType = type;
            marker.tileBounds = bounds;
            marker.isLoopingCandidate = looping;
            marker.isRestricted = restricted;
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == scenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
        }

        // =====================================================================
        // VALIDATION & VISUAL RENDER CAPTURE
        // =====================================================================
        private static void RunValidationChecks()
        {
            int missingSprites = 0;
            int brokenPrefabs = 0;
            var allSR = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None);
            foreach (var sr in allSR)
            {
                if (sr.sprite == null)
                {
                    missingSprites++;
                    Debug.LogError("[Validation] Missing sprite on: " + sr.gameObject.name);
                }
            }

            var allGOs = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
            foreach (var go in allGOs)
            {
                if (PrefabUtility.IsPrefabAssetMissing(go))
                {
                    brokenPrefabs++;
                    Debug.LogError("[Validation] Broken prefab reference on: " + go.name);
                }
            }

            var player = GameObject.Find("Player");
            bool playerOk = player != null &&
                            player.GetComponent<player_movement>() != null &&
                            player.GetComponent<Rigidbody2D>() != null &&
                            player.GetComponent<Animator>() != null &&
                            player.GetComponent<BoxCollider2D>() != null;

            var collisionTm = GameObject.Find("Collision_Tilemap")?.GetComponent<Tilemap>();
            var groundTm = GameObject.Find("Ground_Tilemap")?.GetComponent<Tilemap>();

            // BFS reachability from Player spawn to every HospitalZoneMarker
            int reachableZones = 0;
            var markers = UnityEngine.Object.FindObjectsByType<HospitalZoneMarker>(FindObjectsSortMode.None);
            if (player != null && groundTm != null && collisionTm != null)
            {
                Vector3Int startCell = groundTm.WorldToCell(player.transform.position);
                var visited = new HashSet<Vector3Int>();
                var queue = new Queue<Vector3Int>();
                queue.Enqueue(startCell);
                visited.Add(startCell);
                Vector3Int[] dirs = { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right };

                while (queue.Count > 0)
                {
                    var cur = queue.Dequeue();
                    foreach (var d in dirs)
                    {
                        var nxt = cur + d;
                        if (visited.Contains(nxt)) continue;
                        if (groundTm.HasTile(nxt) && !collisionTm.HasTile(nxt))
                        {
                            visited.Add(nxt);
                            queue.Enqueue(nxt);
                        }
                    }
                }

                foreach (var m in markers)
                {
                    bool reached = false;
                    for (int y = m.tileBounds.yMin; y < m.tileBounds.yMax && !reached; y++)
                        for (int x = m.tileBounds.xMin; x < m.tileBounds.xMax && !reached; x++)
                            if (visited.Contains(new Vector3Int(x, y, 0))) reached = true;

                    if (reached) reachableZones++;
                    else Debug.LogError($"[Validation] Zone NOT reachable from Player spawn: {m.zoneName}");
                }
                Debug.Log($"[Validation] Walkable tiles reached via BFS: {visited.Count}");
            }

            Debug.Log($"[Validation SUMMARY] SpriteRenderers={allSR.Length}, MissingSprites={missingSprites}, BrokenPrefabs={brokenPrefabs}, PlayerOK={playerOk}, ReachableZones={reachableZones}/{markers.Length}");
        }

        private static void CaptureInspectionScreenshots()
        {
            string outDir = @"C:\Users\caoha\.gemini\antigravity\brain\484a9868-e172-48a1-9a72-7f1cdfebedb0\scratch\renders";
            Directory.CreateDirectory(outDir);

            Camera cam = Camera.main;
            if (cam == null)
            {
                Debug.LogError("[Validation] No Main Camera found for screenshot capture.");
                return;
            }

            Vector3 origPos = cam.transform.position;
            float origSize = cam.orthographicSize;

            var shots = new (string name, Vector2 pos, float orthoSize, int w, int h)[]
            {
                ("01_main_entrance_player", new Vector2(55.5f, 12.0f), 6.5f, 1280, 720),
                ("02_main_corridor", new Vector2(45.0f, 27.0f), 6.5f, 1280, 720),
                ("03_patient_rooms", new Vector2(34.0f, 47.0f), 11.0f, 1280, 720),
                ("04_nurse_station", new Vector2(22.0f, 13.0f), 8.0f, 1280, 720),
                ("05_operating_room", new Vector2(76.0f, 41.5f), 8.5f, 1280, 720),
                ("06_looping_corridor", new Vector2(52.0f, 69.0f), 7.5f, 1280, 720),
                ("07_restricted_and_storage", new Vector2(83.0f, 56.5f), 8.5f, 1280, 720),
                ("08_full_hospital_overview", new Vector2(56.0f, 40.0f), 39.0f, 1600, 1140),
            };

            foreach (var s in shots)
            {
                cam.transform.position = new Vector3(s.pos.x, s.pos.y, -10f);
                cam.orthographicSize = s.orthoSize;

                RenderTexture rt = new RenderTexture(s.w, s.h, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(s.w, s.h, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, s.w, s.h), 0, 0);
                tex.Apply();

                File.WriteAllBytes(Path.Combine(outDir, s.name + ".png"), tex.EncodeToPNG());

                cam.targetTexture = null;
                RenderTexture.active = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }

            cam.transform.position = origPos;
            cam.orthographicSize = origSize;
            Debug.Log("[Validation] Captured 8 inspection renders to " + outDir);
        }
    }
}
