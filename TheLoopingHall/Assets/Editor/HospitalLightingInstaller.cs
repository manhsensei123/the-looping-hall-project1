using System;
using System.Collections.Generic;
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
    /// Installs and configures URP 2D environmental lighting, wall & furniture ShadowCaster2Ds,
    /// and the directional PlayerFlashlight2D inside the existing AbandonedHospital scene
    /// without altering the map, Tilemaps, or player movement systems.
    /// </summary>
    public static class HospitalLightingInstaller
    {
        private const string ScenePath = "Assets/Scenes/Hospital/AbandonedHospital.unity";
        private const string FlashlightPrefabPath = "Assets/Prefabs/Environment/PF_PlayerFlashlight.prefab";
        private const string FlashlightOnSpritePath = "Assets/Art/Lighting/flashlight_handheld_on.png";
        private const string FlashlightOffSpritePath = "Assets/Art/Lighting/flashlight_handheld_off.png";

        // Substantial furniture prefabs that should cast realistic 2D shadows
        private static readonly string[] ShadowCastingPrefabs =
        {
            "Assets/Prefabs/Furniture/PF_HospitalBed_V_Clean.prefab",
            "Assets/Prefabs/Furniture/PF_HospitalBed_V_Worn.prefab",
            "Assets/Prefabs/Furniture/PF_HospitalBed_H.prefab",
            "Assets/Prefabs/Furniture/PF_OperatingTable.prefab",
            "Assets/Prefabs/Furniture/PF_Gurney.prefab",
            "Assets/Prefabs/Furniture/PF_BedsideCabinet.prefab",
            "Assets/Prefabs/Furniture/PF_MedicineCabinet.prefab",
            "Assets/Prefabs/Furniture/PF_FilingCabinet.prefab",
            "Assets/Prefabs/Furniture/PF_StorageShelf.prefab",
            "Assets/Prefabs/Furniture/PF_ReceptionCounter.prefab",
            "Assets/Prefabs/Furniture/PF_NurseCounter.prefab",
            "Assets/Prefabs/Furniture/PF_ComputerDesk.prefab",
            "Assets/Prefabs/Furniture/PF_WaitingChairsRow.prefab",
            "Assets/Prefabs/Furniture/PF_ChairSingle.prefab",
            "Assets/Prefabs/Furniture/PF_OfficeChair.prefab",
            "Assets/Prefabs/Furniture/PF_Wheelchair.prefab",
            "Assets/Prefabs/Furniture/PF_VitalsMonitor.prefab",
            "Assets/Prefabs/Decorations/PF_CardboardBoxes.prefab",
        };

        [MenuItem("Tools/The Looping Hall/Install Lighting & Player Flashlight")]
        public static void InstallAll()
        {
            Debug.Log("[LightingInstaller] Starting Lighting & Player Flashlight installation...");

            ConfigureFlashlightSprites();
            int furnitureCasters = AddShadowCastersToFurniturePrefabs();
            GameObject flashlightPrefab = CreateFlashlightPrefab();

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError("[LightingInstaller] Failed to open scene: " + ScenePath);
                return;
            }

            ConfigureWallShadowCaster();
            AttachFlashlightToPlayer(flashlightPrefab);
            RebuildEnvironmentalLighting();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            ValidateLightingSystem(furnitureCasters);
            Debug.Log("[LightingInstaller] Completed successfully!");
        }

        private static int[] GetAllSortingLayerIDs()
        {
            return SortingLayer.layers.Select(l => l.id).ToArray();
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
            if (srcModeProp != null) srcModeProp.intValue = 2; // ShadowCastingSources.ShapeProvider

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

        private static int AddShadowCastersToFurniturePrefabs()
        {
            int updated = 0;
            foreach (string path in ShadowCastingPrefabs)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                {
                    Debug.LogWarning("[LightingInstaller] Prefab not found: " + path);
                    continue;
                }

                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var boxCol = root.GetComponent<BoxCollider2D>();
                    if (boxCol == null)
                    {
                        Debug.LogWarning("[LightingInstaller] No BoxCollider2D on furniture prefab: " + path);
                        continue;
                    }

                    var caster = root.GetComponent<ShadowCaster2D>();
                    if (caster == null)
                    {
                        caster = root.AddComponent<ShadowCaster2D>();
                    }

                    ConfigureColliderShadowCaster(caster, boxCol);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    updated++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            Debug.Log($"[LightingInstaller] Configured ShadowCaster2D on {updated} furniture prefabs.");
            return updated;
        }

        private static void ConfigureFlashlightSprites()
        {
            foreach (string path in new[] { FlashlightOnSpritePath, FlashlightOffSpritePath })
            {
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 16f;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
        }

        private static GameObject CreateFlashlightPrefab()
        {
            Sprite onSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FlashlightOnSpritePath);
            Sprite offSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FlashlightOffSpritePath);
            Material litMat = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");

            GameObject root = new GameObject("PlayerFlashlight");
            var controller = root.AddComponent<PlayerFlashlight2D>();

            // Rotating pivot that orbits around the player's hand
            GameObject pivotObj = new GameObject("FlashlightPivot");
            pivotObj.transform.SetParent(root.transform, false);
            pivotObj.transform.localPosition = new Vector3(0.10f, -0.42f, 0f);
            pivotObj.transform.localRotation = Quaternion.Euler(0f, 0f, -180f);

            // Physical handheld flashlight visual object
            GameObject spriteObj = new GameObject("FlashlightSprite");
            spriteObj.transform.SetParent(pivotObj.transform, false);
            spriteObj.transform.localPosition = Vector3.zero;
            spriteObj.transform.localScale = new Vector3(0.75f, 0.75f, 1f);
            var sr = spriteObj.AddComponent<SpriteRenderer>();
            sr.sprite = onSprite;
            sr.sortingLayerName = "Player";
            sr.sortingOrder = 1;
            if (litMat != null) sr.sharedMaterial = litMat;

            // Primary cone-shaped directional beam anchored at the flashlight lens tip (55 deg outer, 28 deg soft inner, 7.5u reach)
            GameObject beamObj = new GameObject("FlashlightBeam");
            beamObj.transform.SetParent(pivotObj.transform, false);
            beamObj.transform.localPosition = new Vector3(0f, 0.34f, 0f);
            var beam = beamObj.AddComponent<Light2D>();
            beam.lightType = Light2D.LightType.Point;
            beam.color = new Color(0.96f, 0.98f, 1.0f, 1f); // Neutral white
            beam.intensity = 1.75f;
            beam.pointLightInnerAngle = 28f;
            beam.pointLightOuterAngle = 55f;
            beam.pointLightInnerRadius = 0.35f;
            beam.pointLightOuterRadius = 7.5f;
            beam.falloffIntensity = 0.55f;
            beam.shadowsEnabled = true;
            beam.shadowIntensity = 0.98f; // Deep dark shadows behind walls & furniture
            beam.shadowSoftness = 0.06f;
            beam.shadowSoftnessFalloffIntensity = 0.5f;
            SetLightTargetAllSortingLayers(beam);

            // Very tight subtle close-range spill around the flashlight head so hand & flashlight stay legible in pitch darkness
            GameObject spillObj = new GameObject("FlashlightSpill");
            spillObj.transform.SetParent(pivotObj.transform, false);
            spillObj.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            var spill = spillObj.AddComponent<Light2D>();
            spill.lightType = Light2D.LightType.Point;
            spill.color = new Color(0.90f, 0.95f, 0.98f, 1f);
            spill.intensity = 0.16f;
            spill.pointLightInnerAngle = 360f;
            spill.pointLightOuterAngle = 360f;
            spill.pointLightInnerRadius = 0.15f;
            spill.pointLightOuterRadius = 1.45f;
            spill.falloffIntensity = 0.78f;
            spill.shadowsEnabled = true;
            spill.shadowIntensity = 0.90f;
            spill.shadowSoftness = 0.08f;
            SetLightTargetAllSortingLayers(spill);

            controller.ConfigureReferences(pivotObj.transform, sr, onSprite, offSprite, beam, spill);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, FlashlightPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log("[LightingInstaller] Saved handheld flashlight prefab to " + FlashlightPrefabPath);
            return saved;
        }

        private static void ConfigureWallShadowCaster()
        {
            GameObject collObj = GameObject.Find("Collision_Tilemap");
            if (collObj == null)
            {
                Debug.LogError("[LightingInstaller] Collision_Tilemap not found in scene!");
                return;
            }

            var tm = collObj.GetComponent<Tilemap>();
            var tmCol = collObj.GetComponent<TilemapCollider2D>();
            var compCol = collObj.GetComponent<CompositeCollider2D>();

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

            var wallCaster = collObj.GetComponent<ShadowCaster2D>();
            if (wallCaster == null)
            {
                wallCaster = collObj.AddComponent<ShadowCaster2D>();
            }

            ConfigureColliderShadowCaster(wallCaster, compCol != null ? (Collider2D)compCol : tmCol);
            Debug.Log($"[LightingInstaller] Configured wall ShadowCaster2D on Collision_Tilemap (Composite paths={compCol?.pathCount ?? 0}).");
        }

        private static void AttachFlashlightToPlayer(GameObject flashlightPrefab)
        {
            GameObject player = GameObject.Find("Player");
            if (player == null)
            {
                Debug.LogError("[LightingInstaller] Existing Player not found in scene!");
                return;
            }

            // Remove any previous flashlight child to avoid duplicates
            Transform existing = player.transform.Find("PlayerFlashlight");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(flashlightPrefab, player.transform);
            inst.name = "PlayerFlashlight";
            inst.transform.localPosition = new Vector3(0f, -0.22f, 0f);
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            Debug.Log("[LightingInstaller] Attached PF_PlayerFlashlight to existing Player.");
        }

        private static void RebuildEnvironmentalLighting()
        {
            GameObject oldRoot = GameObject.Find("Lighting");
            if (oldRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(oldRoot);
            }

            GameObject lightsRoot = new GameObject("Lighting");

            // 1. Deep low-intensity ambient Global Light 2D (much darker psychological horror atmosphere)
            GameObject globalObj = new GameObject("GlobalLight_2D");
            globalObj.transform.SetParent(lightsRoot.transform);
            var globalLight = globalObj.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.color = new Color(0.24f, 0.31f, 0.34f, 1f); // Deep cold muted slate
            globalLight.intensity = 0.06f;
            SetLightTargetAllSortingLayers(globalLight);

            // Palette: Pale green & neutral white fluorescent lighting (dimmer so darkness feels oppressive)
            Color paleGreen = new Color(0.74f, 0.89f, 0.80f, 1f);
            Color neutralWhite = new Color(0.88f, 0.93f, 0.92f, 1f);
            Color sterileWhite = new Color(0.84f, 0.94f, 0.92f, 1f);

            // Curated room-by-room dimness variation + truly dark unlit zones
            var fixtures = new (string label, Vector2 pos, float intensity, float radius, bool flicker, float flickerStr, Color col, bool shadows)[]
            {
                // A. MAIN ENTRANCE (dim lobby, dark waiting corners)
                ("Entrance_Center",      new Vector2(55.5f, 11.5f), 0.44f, 8.2f, false, 0.12f, neutralWhite, true),
                ("Entrance_Reception",   new Vector2(44.5f, 15.5f), 0.36f, 7.2f, false, 0.12f, paleGreen,    true),
                ("Entrance_Waiting",     new Vector2(65.5f, 14.5f), 0.24f, 6.2f, true,  0.18f, paleGreen,    true),

                // B. MAIN CORRIDOR (sparse dim pools + deep dark stretches)
                ("Corridor_WestEnd",     new Vector2(14.5f, 27.0f), 0.30f, 7.0f, false, 0.14f, paleGreen,    true),
                ("Corridor_WestMid",     new Vector2(28.0f, 27.0f), 0.22f, 6.2f, true,  0.22f, paleGreen,    true),
                ("Corridor_Center",      new Vector2(54.0f, 27.0f), 0.36f, 7.5f, false, 0.12f, neutralWhite, true),
                ("Corridor_OR_Entrance", new Vector2(75.5f, 27.5f), 0.34f, 7.2f, false, 0.12f, neutralWhite, true),
                ("Corridor_EastFlicker", new Vector2(92.0f, 27.0f), 0.20f, 6.0f, true,  0.24f, paleGreen,    true),

                // Vertical connectors (dark transitional hallways)
                ("WingWest_South",       new Vector2(13.5f, 41.0f), 0.24f, 6.0f, false, 0.14f, paleGreen,    true),
                ("WingWest_North",       new Vector2(13.5f, 56.0f), 0.18f, 5.5f, true,  0.20f, paleGreen,    true),
                ("WingCenter_Mid",       new Vector2(55.5f, 45.0f), 0.26f, 6.4f, false, 0.14f, neutralWhite, true),
                ("WingEast_North",       new Vector2(97.5f, 55.0f), 0.18f, 5.8f, true,  0.22f, paleGreen,    true),

                // C. PATIENT ROOMS (dim or completely unlit)
                ("Room101_Ceiling",      new Vector2(28.0f, 40.5f), 0.28f, 6.5f, false, 0.12f, paleGreen,    true),
                ("Room102_Flicker",      new Vector2(27.5f, 55.0f), 0.18f, 5.8f, true,  0.24f, paleGreen,    true),
                // Patient Room 103 completely unlit!
                ("Room104_Ward",         new Vector2(43.0f, 55.0f), 0.24f, 6.2f, false, 0.14f, neutralWhite, true),

                // D. NURSE STATION
                ("Nurse_Counter",        new Vector2(17.0f, 14.0f), 0.38f, 7.2f, false, 0.12f, neutralWhite, true),
                ("Nurse_Records",        new Vector2(28.5f, 14.5f), 0.20f, 5.6f, true,  0.16f, paleGreen,    true),

                // E. OPERATING ROOM (stark surgical center pool, dark edges)
                ("OR_SurgicalCenter",    new Vector2(76.0f, 41.5f), 0.56f, 8.2f, false, 0.10f, sterileWhite, true),
                ("OR_WestCorner",        new Vector2(67.5f, 44.0f), 0.22f, 5.5f, false, 0.12f, neutralWhite, true),

                // F. STORAGE ROOM (mostly pitch dark; single weak flickering doorway bulb)
                ("Storage_EntryBulb",    new Vector2(88.0f, 17.0f), 0.20f, 5.8f, true,  0.26f, neutralWhite, true),

                // G. LOOPING CORRIDOR (uncanny repeating dim pale-green pools)
                ("Loop_Pool_01",         new Vector2(22.0f, 68.5f), 0.28f, 6.5f, false, 0.14f, paleGreen,    true),
                ("Loop_Pool_02",         new Vector2(34.0f, 68.5f), 0.28f, 6.5f, false, 0.14f, paleGreen,    true),
                ("Loop_Pool_03",         new Vector2(46.0f, 68.5f), 0.28f, 6.5f, false, 0.14f, paleGreen,    true),
                ("Loop_Pool_04",         new Vector2(58.0f, 68.5f), 0.28f, 6.5f, true,  0.20f, paleGreen,    true),
                ("Loop_Pool_05",         new Vector2(70.0f, 68.5f), 0.28f, 6.5f, false, 0.14f, paleGreen,    true),
                ("Loop_Pool_06",         new Vector2(82.0f, 68.5f), 0.28f, 6.5f, false, 0.14f, paleGreen,    true),
                ("Loop_Pool_07",         new Vector2(94.0f, 68.5f), 0.28f, 6.5f, false, 0.14f, paleGreen,    true),

                // H. RESTRICTED AREA (very dim examination room)
                ("Restricted_Exam",      new Vector2(75.5f, 56.5f), 0.18f, 6.2f, true,  0.18f, paleGreen,    true),
            };

            for (int i = 0; i < fixtures.Length; i++)
            {
                var f = fixtures[i];
                GameObject lObj = new GameObject($"Fluorescent_{i:00}_{f.label}");
                lObj.transform.SetParent(lightsRoot.transform);
                lObj.transform.position = new Vector3(f.pos.x, f.pos.y, 0f);

                var l2d = lObj.AddComponent<Light2D>();
                l2d.lightType = Light2D.LightType.Point;
                l2d.color = f.col;
                l2d.intensity = f.intensity;
                l2d.pointLightInnerAngle = 360f;
                l2d.pointLightOuterAngle = 360f;
                l2d.pointLightInnerRadius = 0.8f;
                l2d.pointLightOuterRadius = f.radius;
                l2d.falloffIntensity = 0.72f;
                l2d.shadowsEnabled = f.shadows;
                l2d.shadowIntensity = 0.86f;
                l2d.shadowSoftness = 0.10f;
                l2d.shadowSoftnessFalloffIntensity = 0.5f;
                SetLightTargetAllSortingLayers(l2d);

                var ctrl = lObj.AddComponent<FluorescentLightController>();
                ctrl.Configure(f.intensity, f.flicker, f.flickerStr);
            }

            Debug.Log($"[LightingInstaller] Built Lighting hierarchy: 1 GlobalLight_2D + {fixtures.Length} Fluorescent ceiling lights.");
        }

        private static void ValidateLightingSystem(int furniturePrefabCasters)
        {
            var lights = UnityEngine.Object.FindObjectsByType<Light2D>(FindObjectsSortMode.None);
            var casters = UnityEngine.Object.FindObjectsByType<ShadowCaster2D>(FindObjectsSortMode.None);
            var flashlight = UnityEngine.Object.FindFirstObjectByType<PlayerFlashlight2D>();
            var player = GameObject.Find("Player");

            bool playerIntact = player != null &&
                                player.GetComponent<player_movement>() != null &&
                                player.GetComponent<Animator>() != null &&
                                player.GetComponent<Rigidbody2D>() != null &&
                                player.GetComponent<BoxCollider2D>() != null;

            bool flashlightAttached = flashlight != null &&
                                      player != null &&
                                      flashlight.transform.parent == player.transform;

            var wallColl = GameObject.Find("Collision_Tilemap");
            bool wallCasterOk = wallColl != null &&
                                wallColl.GetComponent<ShadowCaster2D>() != null &&
                                (wallColl.GetComponent<CompositeCollider2D>()?.pathCount ?? 0) > 0;

            Debug.Log($"[LightingValidation] Lights2D={lights.Length}, ShadowCasters2D_InScene={casters.Length}, FurniturePrefabsWithCaster={furniturePrefabCasters}, WallShadowCasterOK={wallCasterOk}, FlashlightAttached={flashlightAttached}, PlayerIntact={playerIntact}");
        }
    }
}
