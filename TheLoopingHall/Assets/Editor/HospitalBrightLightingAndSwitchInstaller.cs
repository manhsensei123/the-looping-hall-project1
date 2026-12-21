using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using TheLoopingHall.Environment;

namespace TheLoopingHall.Editor
{
    /// <summary>
    /// Configures bright, steady baseline hospital lighting ("sáng chưng như bình thường")
    /// that only flickers or turns off when an event or wall switch is triggered,
    /// and installs interactive [E] Wall Light Switches across all hospital rooms.
    /// </summary>
    [InitializeOnLoad]
    public static class HospitalBrightLightingAndSwitchInstaller
    {
        private const string ScenePath = "Assets/Scenes/Hospital/AbandonedHospital.unity";
        private const string SwitchOnSpritePath = "Assets/Art/Decorations/light_switch_on.png";
        private const string SwitchOffSpritePath = "Assets/Art/Decorations/light_switch_off.png";
        private const string PromptESpritePath = "Assets/Art/Decorations/prompt_key_e.png";
        private const string SwitchPrefabPath = "Assets/Prefabs/Environment/PF_WallLightSwitch.prefab";
        private const string InstalledPrefKey = "TheLoopingHall_BrightHospitalSwitches_v3";

        static HospitalBrightLightingAndSwitchInstaller()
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
                InstallIntoScene(active, saveScene: true);
                EditorPrefs.SetBool(InstalledPrefKey, true);
            }
        }

        [MenuItem("Tools/The Looping Hall/Setup Bright Hospital Lights & Wall Switches")]
        public static void InstallBrightLightsAndSwitches()
        {
            Scene active = SceneManager.GetActiveScene();
            Scene target = (active.IsValid() && active.path == ScenePath)
                ? active
                : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            if (!target.IsValid())
            {
                Debug.LogError("[BrightSwitchInstaller] Failed to open scene: " + ScenePath);
                return;
            }

            InstallIntoScene(target, saveScene: true);
            EditorPrefs.SetBool(InstalledPrefKey, true);
        }

        private static void InstallIntoScene(Scene scene, bool saveScene)
        {
            ConfigureSwitchSprites();
            GameObject switchPrefab = CreateOrUpdateSwitchPrefab();

            // 1. Rebuild bright, steady, normal hospital lighting (zero flicker until triggered!)
            var fixtures = RebuildBrightNormalLighting();

            // 2. Map every fixture to its exact zoneName & nearest lamp decoration sprite, wire HospitalLightingManager
            GameObject lightsRoot = GameObject.Find("Lighting");
            var zones = Object.FindObjectsByType<HospitalZoneMarker>(FindObjectsSortMode.None);
            GameObject decorRoot = GameObject.Find("Decorations");
            SpriteRenderer[] decorRenderers = decorRoot != null
                ? decorRoot.GetComponentsInChildren<SpriteRenderer>()
                : new SpriteRenderer[0];

            foreach (var f in fixtures)
            {
                if (f == null) continue;
                string zone = ResolveZoneName(f.transform.position, zones);
                SpriteRenderer lampSr = FindNearestLampRenderer(f.transform.position, decorRenderers);
                f.SetZoneInfo(zone, lampSr);
                EditorUtility.SetDirty(f);
            }

            var mgr = lightsRoot.GetComponent<HospitalLightingManager>();
            if (mgr == null) mgr = lightsRoot.AddComponent<HospitalLightingManager>();

            Light2D globalLight = null;
            Transform globalTf = lightsRoot.transform.Find("GlobalLight_2D");
            if (globalTf != null) globalLight = globalTf.GetComponent<Light2D>();
            mgr.ConfigureReferences(globalLight, fixtures);
            EditorUtility.SetDirty(mgr);

            // 3. Place 12 Interactive Wall Light Switches across rooms, corridors, and master breakers
            PlaceWallLightSwitches(switchPrefab);

            // 4. Ensure walk-in triggers in Main Corridor don't prematurely flicker right outside spawn
            GameObject corridorTrig = GameObject.Find("Trigger_Corridor_LightFlicker");
            if (corridorTrig != null)
            {
                var tz = corridorTrig.GetComponent<HospitalLightTriggerZone>();
                if (tz != null)
                {
                    // Move corridor surprise trigger further west so initial exploration stays bright & normal
                    corridorTrig.transform.position = new Vector3(24.0f, 27.0f, 0f);
                    EditorUtility.SetDirty(corridorTrig);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene)
            {
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[BrightSwitchInstaller] Installed {fixtures.Count} bright steady hospital lights + 12 interactive [E] Wall Light Switches!");
        }

        private static void ConfigureSwitchSprites()
        {
            foreach (string path in new[] { SwitchOnSpritePath, SwitchOffSpritePath, PromptESpritePath })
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

        private static GameObject CreateOrUpdateSwitchPrefab()
        {
            Sprite onSp = AssetDatabase.LoadAssetAtPath<Sprite>(SwitchOnSpritePath);
            Sprite offSp = AssetDatabase.LoadAssetAtPath<Sprite>(SwitchOffSpritePath);
            Sprite promptSp = AssetDatabase.LoadAssetAtPath<Sprite>(PromptESpritePath);

            Material litMat = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");
            Material unlitMat = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");

            GameObject root = new GameObject("PF_WallLightSwitch");
            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = onSp;
            sr.sortingLayerName = "WalkInfront";
            sr.sortingOrder = 4;
            if (litMat != null) sr.sharedMaterial = litMat;

            // Tiny status LED Light2D so switch remains visible on the wall during a total blackout
            GameObject ledObj = new GameObject("SwitchIndicatorLED");
            ledObj.transform.SetParent(root.transform, false);
            ledObj.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            var led = ledObj.AddComponent<Light2D>();
            led.lightType = Light2D.LightType.Point;
            led.color = new Color(0.35f, 0.92f, 0.58f, 1f);
            led.intensity = 0.22f;
            led.pointLightInnerRadius = 0.04f;
            led.pointLightOuterRadius = 0.65f;
            led.falloffIntensity = 0.65f;
            led.shadowsEnabled = false;
            SetLightTargetAllSortingLayers(led);

            // Floating unlit [E] interaction keycap icon (sortingOrder 9500 < 10000 LineOfSightOcclusion!)
            GameObject promptObj = new GameObject("PromptKeyE");
            promptObj.transform.SetParent(root.transform, false);
            promptObj.transform.localPosition = new Vector3(0f, 0.82f, 0f);
            var promptSr = promptObj.AddComponent<SpriteRenderer>();
            promptSr.sprite = promptSp;
            promptSr.sortingLayerName = "Decor";
            promptSr.sortingOrder = 9500;
            if (unlitMat != null) promptSr.sharedMaterial = unlitMat;
            promptSr.enabled = false;

            var sw = root.AddComponent<HospitalLightSwitch>();
            sw.Configure("Switch_Room", "ALL", true, onSp, offSp, led, promptObj.transform, promptSr);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, SwitchPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static List<FluorescentLightController> RebuildBrightNormalLighting()
        {
            GameObject oldRoot = GameObject.Find("Lighting");
            if (oldRoot != null)
            {
                Object.DestroyImmediate(oldRoot);
            }

            GameObject lightsRoot = new GameObject("Lighting");

            // Eerie low ambient when lights are OFF in a room: faintly visible cold silhouettes without washing out darkness
            GameObject globalObj = new GameObject("GlobalLight_2D");
            globalObj.transform.SetParent(lightsRoot.transform);
            var globalLight = globalObj.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.color = new Color(0.36f, 0.44f, 0.48f, 1f);
            globalLight.intensity = 0.045f;
            SetLightTargetAllSortingLayers(globalLight);

            // Clean hospital fluorescent white (slightly toned down for natural indoor feel)
            Color brightWhite = new Color(0.94f, 0.97f, 0.96f, 1f);
            Color softMedical = new Color(0.90f, 0.96f, 0.93f, 1f);
            Color surgicalWhite = new Color(0.94f, 0.99f, 0.98f, 1f);

            // Every single room & corridor covered evenly with steady light (flicker = false by default!)
            var specs = new (string label, Vector2 pos, float intensity, float radius, Color col)[]
            {
                // A. MAIN ENTRANCE
                ("Entrance_Center",      new Vector2(55.5f, 12.0f), 1.05f, 12.5f, brightWhite),
                ("Entrance_Reception",   new Vector2(43.5f, 12.5f), 0.98f, 12.0f, brightWhite),
                ("Entrance_Waiting",     new Vector2(67.5f, 12.5f), 0.98f, 12.0f, brightWhite),

                // B. MAIN CORRIDOR
                ("Corridor_01",          new Vector2(15.0f, 27.0f), 0.96f, 11.0f, brightWhite),
                ("Corridor_02",          new Vector2(28.0f, 27.0f), 0.96f, 11.0f, brightWhite),
                ("Corridor_03",          new Vector2(41.5f, 27.0f), 0.96f, 11.0f, brightWhite),
                ("Corridor_04",          new Vector2(55.5f, 27.0f), 1.02f, 11.5f, brightWhite),
                ("Corridor_05",          new Vector2(69.0f, 27.0f), 0.96f, 11.0f, brightWhite),
                ("Corridor_06",          new Vector2(82.5f, 27.0f), 0.96f, 11.0f, brightWhite),
                ("Corridor_07",          new Vector2(96.5f, 27.0f), 0.96f, 11.0f, brightWhite),

                // Vertical Corridor Wings
                ("WingWest_South",       new Vector2(13.5f, 38.0f), 0.92f, 10.2f, softMedical),
                ("WingWest_North",       new Vector2(13.5f, 53.0f), 0.92f, 10.2f, softMedical),
                ("WingCenter_South",     new Vector2(55.5f, 38.0f), 0.94f, 10.2f, brightWhite),
                ("WingCenter_North",     new Vector2(55.5f, 53.0f), 0.94f, 10.2f, brightWhite),
                ("WingEast_South",       new Vector2(97.5f, 38.0f), 0.90f, 10.2f, softMedical),
                ("WingEast_North",       new Vector2(97.5f, 53.0f), 0.90f, 10.2f, softMedical),

                // C. ALL 4 PATIENT ROOMS
                ("Room101_Ceiling",      new Vector2(27.5f, 40.0f), 0.98f, 11.0f, brightWhite),
                ("Room102_Ceiling",      new Vector2(27.5f, 55.0f), 0.98f, 11.0f, brightWhite),
                ("Room103_Ceiling",      new Vector2(43.0f, 40.0f), 0.98f, 10.5f, brightWhite),
                ("Room104_Ceiling",      new Vector2(43.0f, 55.0f), 0.98f, 10.5f, brightWhite),

                // D. NURSE STATION
                ("Nurse_West",           new Vector2(16.5f, 13.0f), 1.02f, 11.5f, brightWhite),
                ("Nurse_East",           new Vector2(28.5f, 13.0f), 0.98f, 11.0f, brightWhite),

                // E. OPERATING ROOM
                ("OR_SurgicalCenter",    new Vector2(76.0f, 41.5f), 1.15f, 12.5f, surgicalWhite),
                ("OR_West",              new Vector2(68.0f, 41.5f), 0.96f, 10.5f, surgicalWhite),
                ("OR_East",              new Vector2(84.0f, 41.5f), 0.96f, 10.5f, surgicalWhite),

                // F. STORAGE ROOM
                ("Storage_West",         new Vector2(83.5f, 13.0f), 0.90f, 11.0f, softMedical),
                ("Storage_East",         new Vector2(95.5f, 13.0f), 0.90f, 11.0f, softMedical),

                // G. LOOPING CORRIDOR
                ("Loop_01",              new Vector2(16.0f, 68.5f), 0.95f, 10.2f, softMedical),
                ("Loop_02",              new Vector2(28.0f, 68.5f), 0.95f, 10.2f, softMedical),
                ("Loop_03",              new Vector2(40.0f, 68.5f), 0.95f, 10.2f, softMedical),
                ("Loop_04",              new Vector2(52.0f, 68.5f), 0.95f, 10.2f, softMedical),
                ("Loop_05",              new Vector2(64.0f, 68.5f), 0.95f, 10.2f, softMedical),
                ("Loop_06",              new Vector2(76.0f, 68.5f), 0.95f, 10.2f, softMedical),
                ("Loop_07",              new Vector2(88.0f, 68.5f), 0.95f, 10.2f, softMedical),
                ("Loop_08",              new Vector2(98.0f, 68.5f), 0.95f, 10.2f, softMedical),

                // H. RESTRICTED AREA
                ("Restricted_West",      new Vector2(70.0f, 56.5f), 0.92f, 10.5f, softMedical),
                ("Restricted_East",      new Vector2(83.0f, 56.5f), 0.92f, 10.5f, softMedical),
            };

            var created = new List<FluorescentLightController>(specs.Length);
            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                GameObject lObj = new GameObject($"Fluorescent_{i:00}_{s.label}");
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
                l2d.shadowIntensity = 0.82f; // Prevents adjacent bright rooms from washing out dark switched-off rooms!
                l2d.shadowSoftness = 0.12f;
                l2d.shadowSoftnessFalloffIntensity = 0.5f;
                SetLightTargetAllSortingLayers(l2d);

                var ctrl = lObj.AddComponent<FluorescentLightController>();
                // Steady normal lighting at start (subtleFlicker = false!)
                ctrl.Configure(s.intensity, subtleFlicker: false, strength: 0.15f);
                created.Add(ctrl);
            }

            return created;
        }

        private static void PlaceWallLightSwitches(GameObject switchPrefab)
        {
            GameObject oldSwitches = GameObject.Find("LightSwitches");
            if (oldSwitches != null)
            {
                Object.DestroyImmediate(oldSwitches);
            }

            GameObject switchesRoot = new GameObject("LightSwitches");
            Sprite onSp = AssetDatabase.LoadAssetAtPath<Sprite>(SwitchOnSpritePath);
            Sprite offSp = AssetDatabase.LoadAssetAtPath<Sprite>(SwitchOffSpritePath);

            var placements = new (string name, Vector2 pos, string zone)[]
            {
                // Main Entrance Lobby (room switch + master hospital switch)
                ("Switch_MainEntrance",              new Vector2(51.8f, 20.5f), "MainEntrance"),
                ("Switch_LobbyMaster_AllHospital",   new Vector2(59.4f, 20.5f), "ALL"),

                // Main Corridor & Master Electrical Breaker (strictly ON / OFF)
                ("Switch_MainCorridor",              new Vector2(50.5f, 31.5f), "MainCorridor"),
                ("Switch_MasterBreaker_AllHospital", new Vector2(90.2f, 31.5f), "ALL"),

                // Individual Room ON / OFF Switches
                ("Switch_NurseStation",              new Vector2(18.8f, 20.5f), "NurseStation"),
                ("Switch_StorageRoom",               new Vector2(91.5f, 20.5f), "StorageRoom"),
                ("Switch_PatientRoom_101",           new Vector2(24.2f, 46.5f), "PatientRoom_101"),
                ("Switch_PatientRoom_102",           new Vector2(24.5f, 61.5f), "PatientRoom_102"),
                ("Switch_PatientRoom_103",           new Vector2(47.6f, 46.5f), "PatientRoom_103"),
                ("Switch_PatientRoom_104",           new Vector2(47.8f, 61.5f), "PatientRoom_104"),
                ("Switch_OperatingRoom",             new Vector2(76.0f, 49.5f), "OperatingRoom"),
                ("Switch_RestrictedArea",            new Vector2(89.5f, 61.5f), "RestrictedArea"),
            };

            foreach (var p in placements)
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(switchPrefab, switchesRoot.transform);
                inst.name = p.name;
                inst.transform.position = new Vector3(p.pos.x, p.pos.y, 0f);

                var sw = inst.GetComponent<HospitalLightSwitch>();
                Transform ledTf = inst.transform.Find("SwitchIndicatorLED");
                Transform promptTf = inst.transform.Find("PromptKeyE");
                Light2D led = ledTf != null ? ledTf.GetComponent<Light2D>() : null;
                SpriteRenderer promptSr = promptTf != null ? promptTf.GetComponent<SpriteRenderer>() : null;

                if (sw != null)
                {
                    sw.Configure(p.name, p.zone, initialOn: true, onSp, offSp, led, promptTf, promptSr);
                    EditorUtility.SetDirty(sw);
                }
            }
        }

        private static string ResolveZoneName(Vector3 pos, HospitalZoneMarker[] zones)
        {
            int tx = Mathf.FloorToInt(pos.x);
            int ty = Mathf.FloorToInt(pos.y);

            for (int i = 0; i < zones.Length; i++)
            {
                var z = zones[i];
                if (z != null && z.tileBounds.Contains(new Vector2Int(tx, ty)))
                {
                    return z.zoneName;
                }
            }

            if ((tx >= 10 && tx <= 17 && ty >= 31 && ty <= 60) ||
                (tx >= 52 && tx <= 59 && ty >= 31 && ty <= 60) ||
                (tx >= 94 && tx <= 101 && ty >= 31 && ty <= 60))
            {
                return "MainCorridor";
            }

            float best = float.MaxValue;
            string bestName = "MainCorridor";
            Vector2 p2 = new Vector2(pos.x, pos.y);
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i] == null) continue;
                float d = (zones[i].tileBounds.center - p2).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    bestName = zones[i].zoneName;
                }
            }
            return bestName;
        }

        private static SpriteRenderer FindNearestLampRenderer(Vector3 pos, SpriteRenderer[] renderers)
        {
            float bestSq = 4.5f * 4.5f;
            SpriteRenderer best = null;
            for (int i = 0; i < renderers.Length; i++)
            {
                var sr = renderers[i];
                if (sr == null) continue;
                string n = sr.gameObject.name;
                if (!n.Contains("Lamp") && !n.Contains("Light")) continue;
                float dSq = (sr.transform.position - pos).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = sr;
                }
            }
            return best;
        }
    }
}
