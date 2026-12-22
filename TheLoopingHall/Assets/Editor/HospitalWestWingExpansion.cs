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
    /// <summary>
    /// Expands the left (West) side of AbandonedHospital.unity with 3 interconnected rooms:
    ///   1. Restroom (Phòng Vệ Sinh): x -14..6, y 14..28 (doorway East into Main Corridor)
    ///   2. RecordsRoom (Phòng Hồ Sơ Dữ Liệu): x -16..6, y 32..45 (doorway East into West Wing + North to Camera Room)
    ///   3. SecurityCameraRoom (Phòng Camera): x -16..6, y 49..61 (doorway East into West Wing + South to Records Room)
    /// Integrates seamlessly with Tilemaps, CompositeCollider2D, ShadowCaster2D, YSortByFeet,
    /// PlayerLineOfSight2D, HospitalLightingManager, ON/OFF Wall Light Switches, and CameraFollow2D bounds.
    /// </summary>
    [InitializeOnLoad]
    public static class HospitalWestWingExpansion
    {
        private const string ScenePath = "Assets/Scenes/Hospital/AbandonedHospital.unity";
        private const string ArtRoot = "Assets/Art";
        private const string TilesRoot = "Assets/Art/Tilesets/GeneratedTiles";
        private const string PrefabsRoot = "Assets/Prefabs";
        private const string SwitchPrefabPath = "Assets/Prefabs/Environment/PF_WallLightSwitch.prefab";
        private const string SwitchOnSpritePath = "Assets/Art/Decorations/light_switch_on.png";
        private const string SwitchOffSpritePath = "Assets/Art/Decorations/light_switch_off.png";
        private const string InstalledPrefKey = "TheLoopingHall_WestWingExpansion_v1";

        static HospitalWestWingExpansion()
        {
            EditorApplication.delayCall += AutoInstallOnce;
        }

        private static void AutoInstallOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(InstalledPrefKey, false)) return;

            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.path == ScenePath)
            {
                if (GameObject.Find("WestWingExpansion") != null)
                {
                    EditorPrefs.SetBool(InstalledPrefKey, true);
                    return;
                }

                ExpandWestWingInScene(active, saveScene: true);
                EditorPrefs.SetBool(InstalledPrefKey, true);
            }
        }

        [MenuItem("Tools/The Looping Hall/Expand West Wing (Camera, Records, Restroom)")]
        public static void ExpandWestWing()
        {
            Scene active = SceneManager.GetActiveScene();
            Scene target = (active.IsValid() && active.path == ScenePath)
                ? active
                : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            if (!target.IsValid())
            {
                Debug.LogError("[WestWing] Failed to open scene: " + ScenePath);
                return;
            }

            ExpandWestWingInScene(target, saveScene: true);
            EditorPrefs.SetBool(InstalledPrefKey, true);
        }

        private static void ExpandWestWingInScene(Scene scene, bool saveScene)
        {
            Debug.Log("[WestWing] Starting West Wing expansion (Restroom, RecordsRoom, SecurityCameraRoom)...");

            ConfigureNewSpriteImporters();
            Tile restroomFloorTile = CreateRestroomFloorTile();
            var newPrefabs = CreateNewPrefabs();

            ExpandTilemapsAndCollision(restroomFloorTile);
            AddZoneMarkers();
            PopulateWestWingObjects(newPrefabs);
            AddWestWingLightsAndSwitches();
            ExpandCameraBounds();

            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene)
            {
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            ValidateExpansion();
            Debug.Log("[WestWing] West Wing expansion completed successfully!");
        }

        private static void ConfigureNewSpriteImporters()
        {
            var newSprites = new (string relPath, bool isFurniture)[]
            {
                ("Tilesets/Floors/floor_restroom_tile.png", false),
                ("Furniture/Desks/cctv_console.png", true),
                ("Furniture/Cabinets/server_rack.png", true),
                ("Furniture/Cabinets/archive_shelf.png", true),
                ("Furniture/MedicalEquipment/toilet_stall.png", true),
                ("Furniture/MedicalEquipment/bathroom_sink.png", true),
                ("Decorations/wall_monitors_cctv.png", false),
                ("Decorations/restroom_sign.png", false),
                ("Decorations/floor_puddle.png", false),
            };

            foreach (var item in newSprites)
            {
                string path = $"{ArtRoot}/{item.relPath}";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    Debug.LogWarning("[WestWing] Missing texture for import: " + path);
                    continue;
                }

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
                if (item.isFurniture)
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
            }
        }

        private static Tile CreateRestroomFloorTile()
        {
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/Tilesets/Floors/floor_restroom_tile.png");
            string tilePath = $"{TilesRoot}/floor_restroom_tile.asset";
            Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
            if (tile == null)
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                AssetDatabase.CreateAsset(tile, tilePath);
            }
            tile.sprite = sp;
            tile.colliderType = Tile.ColliderType.Grid;
            EditorUtility.SetDirty(tile);
            return tile;
        }

        private static int[] GetAllSortingLayerIDs()
        {
            return SortingLayer.layers.Select(l => l.id).ToArray();
        }

        private static void ConfigureColliderShadowCaster(ShadowCaster2D caster, Collider2D sourceCollider)
        {
            int[] allIds = GetAllSortingLayerIDs();
            Type providerType = typeof(ShadowCaster2D).Assembly.GetType(
                "UnityEngine.Rendering.Universal.ShadowShape2DProvider_Collider2D");

            caster.castsShadows = true;
            caster.selfShadows = false;
            caster.castingOption = ShadowCaster2D.ShadowCastingOptions.CastShadow;

            var so = new SerializedObject(caster);
            var srcModeProp = so.FindProperty("m_ShadowCastingSource");
            if (srcModeProp != null) srcModeProp.intValue = 2;

            var compProp = so.FindProperty("m_ShadowShape2DComponent");
            if (compProp != null) compProp.objectReferenceValue = sourceCollider;

            var provProp = so.FindProperty("m_ShadowShape2DProvider");
            if (provProp != null && providerType != null)
            {
                provProp.managedReferenceValue = Activator.CreateInstance(providerType);
            }

            var layersProp = so.FindProperty("m_ApplyToSortingLayers");
            if (layersProp != null)
            {
                layersProp.arraySize = allIds.Length;
                for (int i = 0; i < allIds.Length; i++)
                {
                    layersProp.GetArrayElementAtIndex(i).intValue = allIds[i];
                }
            }

            var selfProp = so.FindProperty("m_SelfShadows");
            if (selfProp != null) selfProp.boolValue = false;
            var castsProp = so.FindProperty("m_CastsShadows");
            if (castsProp != null) castsProp.boolValue = true;
            var optProp = so.FindProperty("m_CastingOption");
            if (optProp != null) optProp.intValue = (int)ShadowCaster2D.ShadowCastingOptions.CastShadow;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(caster);
        }

        private static Dictionary<string, GameObject> CreateNewPrefabs()
        {
            var dict = new Dictionary<string, GameObject>();
            Material litMat = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");

            // Solid furniture prefabs with exact bottom-aligned BoxCollider2D, YSortByFeet, and ShadowCaster2D
            var furnSpecs = new (string spriteRel, string name, Vector2 colSize, Vector2 colOffset, float visBottomY)[]
            {
                ("Furniture/Desks/cctv_console.png",              "PF_CCTVConsole",  new Vector2(2.67f, 1.00f), new Vector2(0f, 0.33f), -0.17f),
                ("Furniture/Cabinets/server_rack.png",            "PF_ServerRack",   new Vector2(1.55f, 0.96f), new Vector2(0f, 0.31f), -0.17f),
                ("Furniture/Cabinets/archive_shelf.png",          "PF_ArchiveShelf", new Vector2(2.67f, 0.98f), new Vector2(0f, 0.32f), -0.17f),
                ("Furniture/MedicalEquipment/toilet_stall.png",   "PF_ToiletStall",  new Vector2(1.68f, 0.96f), new Vector2(0f, 0.31f), -0.17f),
                ("Furniture/MedicalEquipment/bathroom_sink.png",  "PF_BathroomSink", new Vector2(1.68f, 0.94f), new Vector2(0f, 0.30f), -0.17f),
            };

            foreach (var s in furnSpecs)
            {
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/{s.spriteRel}");
                GameObject go = new GameObject(s.name);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.sortingLayerName = "Player";
                sr.sortingOrder = 0;
                sr.spriteSortPoint = SpriteSortPoint.Pivot;
                if (litMat != null) sr.sharedMaterial = litMat;

                var box = go.AddComponent<BoxCollider2D>();
                box.size = s.colSize;
                box.offset = s.colOffset;

                var ysort = go.AddComponent<YSortByFeet>();
                ysort.Configure(s.visBottomY, dynamicObject: false);

                var caster = go.AddComponent<ShadowCaster2D>();
                ConfigureColliderShadowCaster(caster, box);

                string pfPath = $"{PrefabsRoot}/Furniture/{s.name}.prefab";
                GameObject pf = PrefabUtility.SaveAsPrefabAsset(go, pfPath);
                UnityEngine.Object.DestroyImmediate(go);
                dict[s.name] = pf;
            }

            // Wall & floor decorations
            var decorSpecs = new (string spriteRel, string name, string layer, int order)[]
            {
                ("Decorations/wall_monitors_cctv.png", "PF_WallMonitorsCCTV", "WalkInfront", 3),
                ("Decorations/restroom_sign.png",      "PF_RestroomSign",     "WalkInfront", 3),
                ("Decorations/floor_puddle.png",       "PF_FloorPuddle",      "Ground",      2),
            };

            foreach (var s in decorSpecs)
            {
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/{s.spriteRel}");
                GameObject go = new GameObject(s.name);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.sortingLayerName = s.layer;
                sr.sortingOrder = s.order;
                if (litMat != null) sr.sharedMaterial = litMat;

                string pfPath = $"{PrefabsRoot}/Decorations/{s.name}.prefab";
                GameObject pf = PrefabUtility.SaveAsPrefabAsset(go, pfPath);
                UnityEngine.Object.DestroyImmediate(go);
                dict[s.name] = pf;
            }

            return dict;
        }

        private static Tile LoadTile(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Tile>($"{TilesRoot}/{name}.asset");
        }

        private static void ExpandTilemapsAndCollision(Tile tRestroom)
        {
            Tilemap groundTm = GameObject.Find("Ground_Tilemap").GetComponent<Tilemap>();
            Tilemap floorDetailsTm = GameObject.Find("FloorDetails_Tilemap").GetComponent<Tilemap>();
            Tilemap wallsTm = GameObject.Find("Walls_Tilemap").GetComponent<Tilemap>();
            Tilemap collisionTm = GameObject.Find("Collision_Tilemap").GetComponent<Tilemap>();

            Tile tFloor1 = LoadTile("floor_standard_01");
            Tile tFloor2 = LoadTile("floor_standard_02");
            Tile tFloor3 = LoadTile("floor_standard_03");
            Tile tDirty = LoadTile("floor_dirty_01");
            Tile tCracked = LoadTile("floor_cracked_01");
            Tile tScratched = LoadTile("floor_scratched_01");
            Tile tWallShadow = LoadTile("floor_wall_shadow");
            Tile tThreshH = LoadTile("floor_threshold_h");
            Tile tThreshV = LoadTile("floor_threshold_v");

            Tile tWallUpperClean = LoadTile("wall_upper_clean");
            Tile tWallUpperFaded = LoadTile("wall_upper_faded");
            Tile tWallUpperDamaged = LoadTile("wall_upper_damaged");
            Tile tWallUpperStained = LoadTile("wall_upper_stained");
            Tile tWallLowerClean = LoadTile("wall_lower_clean");
            Tile tWallLowerDamaged = LoadTile("wall_lower_damaged");
            Tile tWallLowerStained = LoadTile("wall_lower_stained");
            Tile tCapSolid = LoadTile("wall_cap_solid");
            Tile tCapHorizTop = LoadTile("wall_cap_horiz_top");
            Tile tSideLeft = LoadTile("wall_side_left");
            Tile tSideRight = LoadTile("wall_side_right");

            var rng = new System.Random(108);

            // 1. Paint Floors for the 3 New Rooms
            // Room A: Restroom (Phòng Vệ Sinh): x -14..6, y 14..28
            for (int y = 14; y <= 28; y++)
                for (int x = -14; x <= 6; x++)
                    groundTm.SetTile(new Vector3Int(x, y, 0), tRestroom);

            // Room B: RecordsRoom (Phòng Hồ Sơ Dữ Liệu): x -16..6, y 32..45
            for (int y = 32; y <= 45; y++)
            {
                for (int x = -16; x <= 6; x++)
                {
                    int r = rng.Next(100);
                    Tile ft = r < 50 ? tFloor1 : (r < 78 ? tFloor2 : (r < 92 ? tFloor3 : (r < 96 ? tScratched : tDirty)));
                    groundTm.SetTile(new Vector3Int(x, y, 0), ft);
                }
            }

            // Room C: SecurityCameraRoom (Phòng Camera): x -16..6, y 49..61
            for (int y = 49; y <= 61; y++)
            {
                for (int x = -16; x <= 6; x++)
                {
                    int r = rng.Next(100);
                    Tile ft = r < 52 ? tFloor1 : (r < 84 ? tFloor2 : (r < 95 ? tFloor3 : tCracked));
                    groundTm.SetTile(new Vector3Int(x, y, 0), ft);
                }
            }

            // 2. Carve 4 Generous Connecting Doorways (4 tiles wide/tall for smooth navigation!)
            // Doorway 1: Restroom <-> Main Corridor (x 7..9, y 24..27)
            for (int y = 24; y <= 27; y++)
            {
                for (int x = 7; x <= 9; x++)
                {
                    Vector3Int p = new Vector3Int(x, y, 0);
                    groundTm.SetTile(p, x == 7 ? tRestroom : tFloor1);
                    floorDetailsTm.SetTile(p, x == 8 ? tThreshV : null);
                }
            }

            // Doorway 2: RecordsRoom <-> West Vertical Wing (x 7..9, y 37..40)
            for (int y = 37; y <= 40; y++)
            {
                for (int x = 7; x <= 9; x++)
                {
                    Vector3Int p = new Vector3Int(x, y, 0);
                    groundTm.SetTile(p, tFloor1);
                    floorDetailsTm.SetTile(p, x == 8 ? tThreshV : null);
                }
            }

            // Doorway 3: SecurityCameraRoom <-> West Vertical Wing (x 7..9, y 53..56)
            for (int y = 53; y <= 56; y++)
            {
                for (int x = 7; x <= 9; x++)
                {
                    Vector3Int p = new Vector3Int(x, y, 0);
                    groundTm.SetTile(p, tFloor1);
                    floorDetailsTm.SetTile(p, x == 8 ? tThreshV : null);
                }
            }

            // Doorway 4 (Internal): RecordsRoom <-> SecurityCameraRoom (x -5..-3, y 46..48 = exact 3 tiles for double open door!)
            for (int y = 46; y <= 48; y++)
            {
                for (int x = -5; x <= -3; x++)
                {
                    Vector3Int p = new Vector3Int(x, y, 0);
                    groundTm.SetTile(p, tFloor1);
                    floorDetailsTm.SetTile(p, y == 47 ? tThreshH : null);
                }
            }

            // 3. Rebuild Walls, Floor Wall-Shadows & Wall Collision cleanly across the entire West Wing region (x -19..10, y 11..65)
            bool HasFloor(int x, int y) => groundTm.HasTile(new Vector3Int(x, y, 0));

            for (int y = 11; y <= 65; y++)
            {
                for (int x = -19; x <= 10; x++)
                {
                    Vector3Int pos = new Vector3Int(x, y, 0);

                    if (HasFloor(x, y))
                    {
                        // Clear any old exterior wall or collision where new rooms/doorways now sit
                        wallsTm.SetTile(pos, null);
                        collisionTm.SetTile(pos, null);

                        // Apply north-wall cast shadow on floor row directly beneath any north wall
                        if (!HasFloor(x, y + 1))
                        {
                            floorDetailsTm.SetTile(pos, tWallShadow);
                        }
                        else if (floorDetailsTm.GetTile(pos) == tWallShadow)
                        {
                            floorDetailsTm.SetTile(pos, null);
                        }
                        continue;
                    }

                    // Non-floor cell: check if within 3 tiles of any walkable floor
                    bool nearFloor = false;
                    for (int dy = -3; dy <= 3 && !nearFloor; dy++)
                        for (int dx = -2; dx <= 2 && !nearFloor; dx++)
                            if (HasFloor(x + dx, y + dy)) nearFloor = true;

                    if (!nearFloor) continue;

                    bool floorSouth = HasFloor(x, y - 1);
                    bool floorSouth2 = HasFloor(x, y - 2);
                    bool floorNorth = HasFloor(x, y + 1);
                    bool floorEast = HasFloor(x + 1, y);
                    bool floorWest = HasFloor(x - 1, y);

                    if (floorSouth)
                    {
                        int r = rng.Next(100);
                        Tile lw = r < 5 ? tWallLowerDamaged : (r < 10 ? tWallLowerStained : tWallLowerClean);
                        wallsTm.SetTile(pos, lw);
                        collisionTm.SetTile(pos, tCapSolid);
                    }
                    else if (floorSouth2)
                    {
                        int r = rng.Next(100);
                        Tile uw = r < 14 ? tWallUpperFaded : (r < 19 ? tWallUpperDamaged : (r < 24 ? tWallUpperStained : tWallUpperClean));
                        wallsTm.SetTile(pos, uw);
                        collisionTm.SetTile(pos, tCapSolid);
                    }
                    else
                    {
                        Tile cap = tCapSolid;
                        if (floorNorth) cap = tCapHorizTop;
                        else if (floorEast && !floorWest) cap = tSideLeft;
                        else if (floorWest && !floorEast) cap = tSideRight;

                        wallsTm.SetTile(pos, cap);

                        bool adjacentToFloor = floorNorth || floorEast || floorWest ||
                                               HasFloor(x + 1, y + 1) || HasFloor(x - 1, y + 1) ||
                                               HasFloor(x + 1, y - 1) || HasFloor(x - 1, y - 1);
                        collisionTm.SetTile(pos, adjacentToFloor ? tCapSolid : null);
                    }
                }
            }

            // 4. Force rebuild CompositeCollider2D geometry & wall ShadowCaster2D
            collisionTm.CompressBounds();
            collisionTm.RefreshAllTiles();
            var tmCol = collisionTm.GetComponent<TilemapCollider2D>();
            var compCol = collisionTm.GetComponent<CompositeCollider2D>();
            if (tmCol != null) tmCol.ProcessTilemapChanges();
            if (compCol != null) compCol.GenerateGeometry();

            var wallCaster = collisionTm.GetComponent<ShadowCaster2D>();
            if (wallCaster != null && compCol != null)
            {
                ConfigureColliderShadowCaster(wallCaster, compCol);
            }

            Debug.Log($"[WestWing] Rebuilt Tilemaps & Collision! CompositeCollider2D pathCount={compCol?.pathCount ?? 0}");
        }

        private static void AddZoneMarkers()
        {
            GameObject zonesRoot = GameObject.Find("HospitalZones");
            if (zonesRoot == null) zonesRoot = new GameObject("HospitalZones");

            UpsertZone(zonesRoot.transform, "Restroom", "Restroom", new RectInt(-14, 14, 21, 15));
            UpsertZone(zonesRoot.transform, "RecordsRoom", "RecordsRoom", new RectInt(-16, 32, 23, 14));
            UpsertZone(zonesRoot.transform, "SecurityCameraRoom", "SecurityCameraRoom", new RectInt(-16, 49, 23, 13));
        }

        private static void UpsertZone(Transform parent, string zoneName, string zoneType, RectInt bounds)
        {
            string goName = "Zone_" + zoneName;
            Transform existing = parent.Find(goName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(goName);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(bounds.center.x, bounds.center.y, 0f);
            var marker = go.GetComponent<HospitalZoneMarker>();
            if (marker == null) marker = go.AddComponent<HospitalZoneMarker>();
            marker.zoneName = zoneName;
            marker.zoneType = zoneType;
            marker.tileBounds = bounds;
            marker.isLoopingCandidate = false;
            marker.isRestricted = false;
            EditorUtility.SetDirty(marker);
        }

        private static GameObject LoadExistingPrefab(string relPath)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsRoot}/{relPath}");
        }

        private static void Spawn(GameObject pf, Transform parent, float x, float y, string customName = null)
        {
            if (pf == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            inst.transform.position = new Vector3(x, y, 0f);
            if (!string.IsNullOrEmpty(customName)) inst.name = customName;
            var ys = inst.GetComponent<YSortByFeet>();
            if (ys != null) ys.UpdateSortingOrder();
        }

        private static void PopulateWestWingObjects(Dictionary<string, GameObject> newPf)
        {
            GameObject envRoot = GameObject.Find("EnvironmentObjects");
            if (envRoot == null) envRoot = new GameObject("EnvironmentObjects");

            Transform oldWest = envRoot.transform.Find("WestWingExpansion");
            if (oldWest != null) UnityEngine.Object.DestroyImmediate(oldWest.gameObject);

            GameObject westRoot = new GameObject("WestWingExpansion");
            westRoot.transform.SetParent(envRoot.transform);

            // Load reusable existing prefabs
            GameObject pfDesk = LoadExistingPrefab("Furniture/PF_ComputerDesk.prefab");
            GameObject pfChair = LoadExistingPrefab("Furniture/PF_OfficeChair.prefab");
            GameObject pfFiling = LoadExistingPrefab("Furniture/PF_FilingCabinet.prefab");
            GameObject pfBoxes = LoadExistingPrefab("Decorations/PF_CardboardBoxes.prefab");
            GameObject pfMop = LoadExistingPrefab("Decorations/PF_MopBucket.prefab");
            GameObject pfTrash = LoadExistingPrefab("Decorations/PF_TrashBin.prefab");
            GameObject pfPapers = LoadExistingPrefab("Decorations/PF_FloorPapers.prefab");
            GameObject pfLamp = LoadExistingPrefab("Decorations/PF_FluorescentLamp.prefab");
            GameObject pfWallLight = LoadExistingPrefab("Decorations/PF_WallLight.prefab");
            GameObject pfNotice = LoadExistingPrefab("Decorations/PF_NoticeBoard.prefab");
            GameObject pfSign = LoadExistingPrefab("Decorations/PF_HospitalSign.prefab");
            GameObject pfPlaque = LoadExistingPrefab("Decorations/PF_RoomPlaque.prefab");
            GameObject pfPipes = LoadExistingPrefab("Decorations/PF_WallPipes.prefab");
            GameObject pfElec = LoadExistingPrefab("Decorations/PF_ElectricalPanel.prefab");
            GameObject pfWindow = LoadExistingPrefab("Decorations/PF_Window.prefab");
            GameObject pfDoorDoubleOpen = LoadExistingPrefab("Environment/PF_Door_DoubleOpen.prefab");

            // =================================================================
            // 1. PHÒNG VỆ SINH (Restroom: x -14..6, y 14..28)
            // =================================================================
            GameObject restroomParent = new GameObject("Restroom_Props");
            restroomParent.transform.SetParent(westRoot.transform);

            // 4 Toilet Stalls along North wall
            Spawn(newPf["PF_ToiletStall"], restroomParent.transform, -11.5f, 26.8f, "Restroom_Stall_1");
            Spawn(newPf["PF_ToiletStall"], restroomParent.transform, -8.5f,  26.8f, "Restroom_Stall_2");
            Spawn(newPf["PF_ToiletStall"], restroomParent.transform, -5.5f,  26.8f, "Restroom_Stall_3");
            Spawn(newPf["PF_ToiletStall"], restroomParent.transform, -2.5f,  26.8f, "Restroom_Stall_4");

            // 3 Double Sinks with Mirrors along South area
            Spawn(newPf["PF_BathroomSink"], restroomParent.transform, -11.0f, 16.0f, "Restroom_Sink_1");
            Spawn(newPf["PF_BathroomSink"], restroomParent.transform, -7.2f,  16.0f, "Restroom_Sink_2");
            Spawn(newPf["PF_BathroomSink"], restroomParent.transform, -3.4f,  16.0f, "Restroom_Sink_3");

            // Restroom decorations, signs, cleaning supplies & puddles
            Spawn(newPf["PF_RestroomSign"], restroomParent.transform, 1.5f,   30.0f, "Restroom_Sign_Interior");
            Spawn(newPf["PF_RestroomSign"], restroomParent.transform, 8.5f,   29.8f, "Restroom_Sign_Doorway");
            Spawn(pfPipes,                  restroomParent.transform, -10.0f, 29.9f);
            Spawn(pfLamp,                   restroomParent.transform, -7.0f,  30.3f);
            Spawn(pfLamp,                   restroomParent.transform, 1.5f,   30.3f);
            Spawn(pfWindow,                 restroomParent.transform, -2.5f,  30.0f);
            Spawn(pfMop,                    restroomParent.transform, 4.2f,   16.2f, "Restroom_MopBucket");
            Spawn(pfTrash,                  restroomParent.transform, 1.2f,   16.0f);
            Spawn(pfTrash,                  restroomParent.transform, -13.0f, 21.0f);
            Spawn(newPf["PF_FloorPuddle"],  restroomParent.transform, -8.0f,  22.5f);
            Spawn(newPf["PF_FloorPuddle"],  restroomParent.transform, -2.8f,  19.5f);

            // =================================================================
            // 2. PHÒNG HỒ SƠ DỮ LIỆU (RecordsRoom: x -16..6, y 32..45)
            // =================================================================
            GameObject recordsParent = new GameObject("RecordsRoom_Props");
            recordsParent.transform.SetParent(westRoot.transform);

            // Archive Shelf Aisles (generous walkable aisles between rows)
            Spawn(newPf["PF_ArchiveShelf"], recordsParent.transform, -13.0f, 43.2f, "Records_Shelf_NW1");
            Spawn(newPf["PF_ArchiveShelf"], recordsParent.transform, -9.2f,  43.2f, "Records_Shelf_NW2");
            Spawn(newPf["PF_ArchiveShelf"], recordsParent.transform, -13.0f, 38.2f, "Records_Shelf_Mid1");
            Spawn(newPf["PF_ArchiveShelf"], recordsParent.transform, -9.2f,  38.2f, "Records_Shelf_Mid2");
            Spawn(newPf["PF_ArchiveShelf"], recordsParent.transform, -13.0f, 33.8f, "Records_Shelf_SW1");
            Spawn(newPf["PF_ArchiveShelf"], recordsParent.transform, -9.2f,  33.8f, "Records_Shelf_SW2");
            Spawn(newPf["PF_ArchiveShelf"], recordsParent.transform, -4.2f,  33.8f, "Records_Shelf_S3");
            Spawn(newPf["PF_ArchiveShelf"], recordsParent.transform, 0.8f,   43.2f, "Records_Shelf_NE");

            // Filing Cabinets & Archivist Desk
            Spawn(pfFiling, recordsParent.transform, 4.4f, 43.5f);
            Spawn(pfFiling, recordsParent.transform, 5.4f, 43.5f);
            Spawn(pfDesk,   recordsParent.transform, 1.5f, 35.8f, "Records_ArchivistDesk");
            Spawn(pfChair,  recordsParent.transform, 1.5f, 34.2f);
            Spawn(pfTrash,  recordsParent.transform, 3.6f, 35.6f);

            // Boxes, papers, signs, lamps & open connecting doorway frame to Security Camera Room
            Spawn(pfBoxes,    recordsParent.transform, -14.8f, 35.8f);
            Spawn(pfBoxes,    recordsParent.transform, 4.6f,   33.8f);
            Spawn(pfPapers,   recordsParent.transform, -1.5f,  39.0f);
            Spawn(pfPapers,   recordsParent.transform, 2.5f,   39.5f);
            Spawn(pfNotice,   recordsParent.transform, -11.0f, 46.9f);
            Spawn(pfSign,     recordsParent.transform, 1.5f,   47.0f, "RecordsRoom_Sign");
            Spawn(pfPlaque,   recordsParent.transform, 10.6f,  42.2f, "Plaque_RecordsRoom");
            Spawn(pfLamp,           recordsParent.transform, -10.5f, 47.3f);
            Spawn(pfLamp,           recordsParent.transform, 1.5f,   47.3f);
            Spawn(pfDoorDoubleOpen, recordsParent.transform, -3.5f,  46.9f, "Door_RecordsToCamera_DoubleOpen");

            // =================================================================
            // 3. PHÒNG CAMERA (SecurityCameraRoom: x -16..6, y 49..61)
            // =================================================================
            GameObject camRoomParent = new GameObject("SecurityCameraRoom_Props");
            camRoomParent.transform.SetParent(westRoot.transform);

            // Dual Multi-Monitor CCTV Console Desk + Chairs + Wall Monitor Bank
            Spawn(newPf["PF_CCTVConsole"],      camRoomParent.transform, -10.2f, 58.2f, "CCTV_Console_Left");
            Spawn(newPf["PF_CCTVConsole"],      camRoomParent.transform, -6.4f,  58.2f, "CCTV_Console_Right");
            Spawn(pfChair,                      camRoomParent.transform, -10.2f, 56.4f);
            Spawn(pfChair,                      camRoomParent.transform, -6.4f,  56.4f);
            Spawn(newPf["PF_WallMonitorsCCTV"], camRoomParent.transform, -10.2f, 62.9f, "CCTV_WallMonitors_1");
            Spawn(newPf["PF_WallMonitorsCCTV"], camRoomParent.transform, -6.4f,  62.9f, "CCTV_WallMonitors_2");

            // DVR / Data Server Racks
            Spawn(newPf["PF_ServerRack"], camRoomParent.transform, -14.2f, 59.2f, "CCTV_ServerRack_1");
            Spawn(newPf["PF_ServerRack"], camRoomParent.transform, -14.2f, 55.2f, "CCTV_ServerRack_2");
            Spawn(newPf["PF_ServerRack"], camRoomParent.transform, 2.2f,   59.2f, "CCTV_ServerRack_3");

            // Secondary Desk, Filing Cabinets & Security Room Wall Details
            Spawn(pfDesk,      camRoomParent.transform, -1.2f,  53.8f, "Security_LogDesk");
            Spawn(pfChair,     camRoomParent.transform, -1.2f,  52.2f);
            Spawn(pfFiling,    camRoomParent.transform, 4.6f,   59.2f);
            Spawn(pfFiling,    camRoomParent.transform, 5.5f,   59.2f);
            Spawn(pfElec,      camRoomParent.transform, 0.2f,   62.6f);
            Spawn(pfNotice,    camRoomParent.transform, -2.5f,  62.9f);
            Spawn(pfTrash,     camRoomParent.transform, -13.5f, 51.2f);
            Spawn(pfPapers,    camRoomParent.transform, -4.5f,  54.0f);
            Spawn(pfPlaque,    camRoomParent.transform, 10.6f,  58.2f, "Plaque_SecurityCameraRoom");
            Spawn(pfWallLight, camRoomParent.transform, -14.0f, 63.1f);
            Spawn(pfLamp,      camRoomParent.transform, -8.3f,  63.3f);
            Spawn(pfLamp,      camRoomParent.transform, 2.2f,   63.3f);
        }

        private static void SetLightTargetAllSortingLayers(Light2D light2D)
        {
            int[] allIds = GetAllSortingLayerIDs();
            var so = new SerializedObject(light2D);
            var prop = so.FindProperty("m_ApplyToSortingLayers");
            if (prop != null)
            {
                prop.arraySize = allIds.Length;
                for (int i = 0; i < allIds.Length; i++)
                {
                    prop.GetArrayElementAtIndex(i).intValue = allIds[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void AddWestWingLightsAndSwitches()
        {
            GameObject lightsRoot = GameObject.Find("Lighting");
            if (lightsRoot == null)
            {
                Debug.LogError("[WestWing] 'Lighting' root not found!");
                return;
            }

            // Remove any previous WestWing lights to keep idempotent
            var toDelete = new List<GameObject>();
            for (int i = 0; i < lightsRoot.transform.childCount; i++)
            {
                Transform c = lightsRoot.transform.GetChild(i);
                if (c.name.StartsWith("Fluorescent_West_")) toDelete.Add(c.gameObject);
            }
            foreach (var d in toDelete) UnityEngine.Object.DestroyImmediate(d);

            Color restroomWhite = new Color(0.92f, 0.98f, 0.98f, 1f);
            Color recordsWhite = new Color(0.94f, 0.97f, 0.95f, 1f);
            Color cameraCool = new Color(0.88f, 0.96f, 0.94f, 1f);

            var lightSpecs = new (string name, string zone, Vector2 pos, float intensity, float radius, Color col)[]
            {
                ("Fluorescent_West_Restroom_W",  "Restroom",           new Vector2(-9.0f,  21.5f), 0.98f, 11.0f, restroomWhite),
                ("Fluorescent_West_Restroom_E",  "Restroom",           new Vector2(0.5f,   21.5f), 0.98f, 11.0f, restroomWhite),
                ("Fluorescent_West_Records_W",   "RecordsRoom",        new Vector2(-10.5f, 39.0f), 0.96f, 11.5f, recordsWhite),
                ("Fluorescent_West_Records_E",   "RecordsRoom",        new Vector2(0.5f,   39.0f), 0.96f, 11.5f, recordsWhite),
                ("Fluorescent_West_Camera_W",    "SecurityCameraRoom", new Vector2(-10.0f, 55.5f), 0.96f, 11.5f, cameraCool),
                ("Fluorescent_West_Camera_E",    "SecurityCameraRoom", new Vector2(0.5f,   55.5f), 0.96f, 11.5f, cameraCool),
            };

            foreach (var s in lightSpecs)
            {
                GameObject lObj = new GameObject(s.name);
                lObj.transform.SetParent(lightsRoot.transform);
                lObj.transform.position = new Vector3(s.pos.x, s.pos.y, 0f);

                var l2d = lObj.AddComponent<Light2D>();
                l2d.lightType = Light2D.LightType.Point;
                l2d.color = s.col;
                l2d.intensity = s.intensity;
                l2d.pointLightInnerAngle = 360f;
                l2d.pointLightOuterAngle = 360f;
                l2d.pointLightInnerRadius = 2.4f;
                l2d.pointLightOuterRadius = s.radius;
                l2d.falloffIntensity = 0.48f;
                l2d.shadowsEnabled = true;
                l2d.shadowIntensity = 0.82f;
                l2d.shadowSoftness = 0.12f;
                l2d.shadowSoftnessFalloffIntensity = 0.5f;
                SetLightTargetAllSortingLayers(l2d);

                var ctrl = lObj.AddComponent<FluorescentLightController>();
                ctrl.Configure(s.intensity, subtleFlicker: false, strength: 0.15f);
                ctrl.SetZoneInfo(s.zone, null);
                EditorUtility.SetDirty(ctrl);
            }

            // Re-register ALL hospital lights in HospitalLightingManager
            var mgr = lightsRoot.GetComponent<HospitalLightingManager>();
            if (mgr != null)
            {
                var allFixtures = new List<FluorescentLightController>(
                    lightsRoot.GetComponentsInChildren<FluorescentLightController>(includeInactive: true));
                Transform globalTf = lightsRoot.transform.Find("GlobalLight_2D");
                Light2D globalLight = globalTf != null ? globalTf.GetComponent<Light2D>() : null;
                mgr.ConfigureReferences(globalLight, allFixtures);
                EditorUtility.SetDirty(mgr);
            }

            // Add 3 interactive ON/OFF Wall Light Switches ([E]) for the 3 new rooms
            GameObject switchesRoot = GameObject.Find("LightSwitches");
            if (switchesRoot == null) switchesRoot = new GameObject("LightSwitches");

            GameObject switchPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SwitchPrefabPath);
            Sprite onSp = AssetDatabase.LoadAssetAtPath<Sprite>(SwitchOnSpritePath);
            Sprite offSp = AssetDatabase.LoadAssetAtPath<Sprite>(SwitchOffSpritePath);

            var switchSpecs = new (string name, Vector2 pos, string zone)[]
            {
                ("Switch_Restroom",           new Vector2(4.2f, 29.5f), "Restroom"),
                ("Switch_RecordsRoom",        new Vector2(3.2f, 46.5f), "RecordsRoom"),
                ("Switch_SecurityCameraRoom", new Vector2(3.6f, 62.5f), "SecurityCameraRoom"),
            };

            foreach (var sp in switchSpecs)
            {
                Transform existing = switchesRoot.transform.Find(sp.name);
                if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);

                if (switchPrefab == null) continue;
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(switchPrefab, switchesRoot.transform);
                inst.name = sp.name;
                inst.transform.position = new Vector3(sp.pos.x, sp.pos.y, 0f);

                var sw = inst.GetComponent<HospitalLightSwitch>();
                Transform ledTf = inst.transform.Find("SwitchIndicatorLED");
                Transform promptTf = inst.transform.Find("PromptKeyE");
                Light2D led = ledTf != null ? ledTf.GetComponent<Light2D>() : null;
                SpriteRenderer promptSr = promptTf != null ? promptTf.GetComponent<SpriteRenderer>() : null;
                if (sw != null)
                {
                    sw.Configure(sp.name, sp.zone, initialOn: true, onSp, offSp, led, promptTf, promptSr);
                    EditorUtility.SetDirty(sw);
                }
            }
        }

        private static void ExpandCameraBounds()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            var follow = cam.GetComponent<CameraFollow2D>();
            if (follow != null)
            {
                follow.SetBounds(new Vector2(-18f, 2f), new Vector2(106f, 78f));
                EditorUtility.SetDirty(follow);
                Debug.Log("[WestWing] Expanded CameraFollow2D minBounds to (-18, 2).");
            }
        }

        private static void ValidateExpansion()
        {
            var groundTm = GameObject.Find("Ground_Tilemap")?.GetComponent<Tilemap>();
            var collTm = GameObject.Find("Collision_Tilemap")?.GetComponent<Tilemap>();
            var compCol = collTm?.GetComponent<CompositeCollider2D>();
            var markers = UnityEngine.Object.FindObjectsByType<HospitalZoneMarker>(FindObjectsSortMode.None);
            var lights = UnityEngine.Object.FindObjectsByType<FluorescentLightController>(FindObjectsSortMode.None);
            var switches = UnityEngine.Object.FindObjectsByType<HospitalLightSwitch>(FindObjectsSortMode.None);

            Debug.Log($"[WestWingValidation] Zones={markers.Length}, CeilingLights={lights.Length}, LightSwitches={switches.Length}, CompositePaths={compCol?.pathCount ?? 0}");
        }
    }
}
