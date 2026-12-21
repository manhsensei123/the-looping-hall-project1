using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using TheLoopingHall.Environment;

namespace TheLoopingHall.Editor
{
    /// <summary>
    /// Installs HospitalLightingManager, links all 28 ceiling lights to their zones & lamp sprites,
    /// creates PF_HospitalLightTrigger.prefab, and places named event trigger zones in AbandonedHospital.unity.
    /// Auto-runs once on script reload when AbandonedHospital.unity is open in Unity Editor.
    /// </summary>
    [InitializeOnLoad]
    public static class HospitalLightEventInstaller
    {
        private const string ScenePath = "Assets/Scenes/Hospital/AbandonedHospital.unity";
        private const string TriggerPrefabPath = "Assets/Prefabs/Environment/PF_HospitalLightTrigger.prefab";
        private const string InstalledPrefKey = "TheLoopingHall_LightEventSystem_v1";

        static HospitalLightEventInstaller()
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
                if (Object.FindFirstObjectByType<HospitalLightingManager>() != null &&
                    GameObject.Find("LightingEventTriggers") != null)
                {
                    EditorPrefs.SetBool(InstalledPrefKey, true);
                    return;
                }

                InstallIntoScene(active, saveScene: true);
                EditorPrefs.SetBool(InstalledPrefKey, true);
            }
        }

        [MenuItem("Tools/The Looping Hall/Install Hospital Light Event System")]
        public static void InstallLightEventSystem()
        {
            Scene active = SceneManager.GetActiveScene();
            Scene target = (active.IsValid() && active.path == ScenePath)
                ? active
                : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            if (!target.IsValid())
            {
                Debug.LogError("[LightEventInstaller] Failed to open scene: " + ScenePath);
                return;
            }

            InstallIntoScene(target, saveScene: true);
            EditorPrefs.SetBool(InstalledPrefKey, true);
        }

        private static void InstallIntoScene(Scene scene, bool saveScene)
        {
            GameObject triggerPrefab = CreateOrUpdateTriggerPrefab();

            GameObject lightsRoot = GameObject.Find("Lighting");
            if (lightsRoot == null)
            {
                Debug.LogError("[LightEventInstaller] 'Lighting' root not found in scene!");
                return;
            }

            // 1. Assign zoneName & nearest visual lamp sprite to every FluorescentLightController
            var zones = Object.FindObjectsByType<HospitalZoneMarker>(FindObjectsSortMode.None);
            GameObject decorRoot = GameObject.Find("Decorations");
            SpriteRenderer[] decorRenderers = decorRoot != null
                ? decorRoot.GetComponentsInChildren<SpriteRenderer>()
                : new SpriteRenderer[0];

            var fixtures = new List<FluorescentLightController>(
                lightsRoot.GetComponentsInChildren<FluorescentLightController>(includeInactive: true));

            foreach (var f in fixtures)
            {
                if (f == null) continue;
                string zone = ResolveZoneName(f.transform.position, zones);
                SpriteRenderer lampSr = FindNearestLampRenderer(f.transform.position, decorRenderers);
                f.SetZoneInfo(zone, lampSr);
                EditorUtility.SetDirty(f);
            }

            // 2. Attach & configure HospitalLightingManager on Lighting root
            var mgr = lightsRoot.GetComponent<HospitalLightingManager>();
            if (mgr == null) mgr = lightsRoot.AddComponent<HospitalLightingManager>();

            Light2D globalLight = null;
            Transform globalTf = lightsRoot.transform.Find("GlobalLight_2D");
            if (globalTf != null) globalLight = globalTf.GetComponent<Light2D>();

            mgr.ConfigureReferences(globalLight, fixtures);
            EditorUtility.SetDirty(mgr);

            // 3. Create LightingEventTriggers hierarchy with ready-to-use named triggers
            GameObject oldTriggers = GameObject.Find("LightingEventTriggers");
            if (oldTriggers != null)
            {
                Object.DestroyImmediate(oldTriggers);
            }

            GameObject triggersRoot = new GameObject("LightingEventTriggers");

            SpawnTrigger(
                triggerPrefab,
                triggersRoot.transform,
                name: "Trigger_Corridor_LightFlicker",
                pos: new Vector2(42.0f, 27.0f),
                size: new Vector2(4.0f, 8.0f),
                type: HospitalLightEventType.Flicker,
                zone: "MainCorridor",
                duration: 4.5f);

            SpawnTrigger(
                triggerPrefab,
                triggersRoot.transform,
                name: "Trigger_LoopingCorridor_Flicker",
                pos: new Vector2(56.0f, 68.5f),
                size: new Vector2(5.0f, 9.0f),
                type: HospitalLightEventType.Flicker,
                zone: "LoopingCorridor",
                duration: 0f);

            SpawnTrigger(
                triggerPrefab,
                triggersRoot.transform,
                name: "Trigger_OperatingRoom_Blackout",
                pos: new Vector2(75.5f, 36.5f),
                size: new Vector2(5.0f, 3.0f),
                type: HospitalLightEventType.FlickerThenBlackout,
                zone: "OperatingRoom",
                duration: 1.8f);

            SpawnTrigger(
                triggerPrefab,
                triggersRoot.transform,
                name: "Trigger_Hospital_FullBlackout",
                pos: new Vector2(90.5f, 55.5f),
                size: new Vector2(3.0f, 5.0f),
                type: HospitalLightEventType.Blackout,
                zone: "ALL",
                duration: 0f);

            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene)
            {
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[LightEventInstaller] Installed HospitalLightingManager ({fixtures.Count} lights mapped to zones) + 4 named triggers under LightingEventTriggers!");
        }

        private static GameObject CreateOrUpdateTriggerPrefab()
        {
            GameObject go = new GameObject("PF_HospitalLightTrigger");
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(4f, 4f);

            var trig = go.AddComponent<HospitalLightTriggerZone>();
            trig.Configure("Trigger_LightFlicker", HospitalLightEventType.Flicker, "ALL", 0f, onEnter: true, once: true);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, TriggerPrefabPath);
            Object.DestroyImmediate(go);
            return saved;
        }

        private static void SpawnTrigger(
            GameObject prefab,
            Transform parent,
            string name,
            Vector2 pos,
            Vector2 size,
            HospitalLightEventType type,
            string zone,
            float duration)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = name;
            inst.transform.position = new Vector3(pos.x, pos.y, 0f);

            var col = inst.GetComponent<BoxCollider2D>();
            if (col != null)
            {
                col.isTrigger = true;
                col.size = size;
                EditorUtility.SetDirty(col);
            }

            var trig = inst.GetComponent<HospitalLightTriggerZone>();
            if (trig != null)
            {
                trig.Configure(name, type, zone, duration, onEnter: true, once: true);
                EditorUtility.SetDirty(trig);
            }
        }

        private static string ResolveZoneName(Vector3 pos, HospitalZoneMarker[] zones)
        {
            int tx = Mathf.FloorToInt(pos.x);
            int ty = Mathf.FloorToInt(pos.y);

            // 1. Exact tile bounds containment
            for (int i = 0; i < zones.Length; i++)
            {
                var z = zones[i];
                if (z != null && z.tileBounds.Contains(new Vector2Int(tx, ty)))
                {
                    return z.zoneName;
                }
            }

            // 2. Fallback for vertical corridor connectors -> MainCorridor
            if ((tx >= 10 && tx <= 17 && ty >= 31 && ty <= 60) ||
                (tx >= 52 && tx <= 59 && ty >= 31 && ty <= 60) ||
                (tx >= 94 && tx <= 101 && ty >= 31 && ty <= 60))
            {
                return "MainCorridor";
            }

            // 3. Nearest zone center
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
