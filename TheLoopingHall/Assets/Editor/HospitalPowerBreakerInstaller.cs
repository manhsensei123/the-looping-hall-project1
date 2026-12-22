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
    /// Installs:
    ///   1. Light switches in the Top Corridor (LoopingCorridor: West & Center).
    ///   2. Distinct heavy industrial Main Power Breaker Panel (PF_MainPowerBreaker.prefab)
    ///      to restore hospital power after blackout events.
    ///   3. Updates all normal wall light switches with the No-Power warning sprite and power lock.
    /// Auto-runs once on script reload when AbandonedHospital.unity is open in Unity Editor.
    /// </summary>
    [InitializeOnLoad]
    public static class HospitalPowerBreakerInstaller
    {
        private const string ScenePath = "Assets/Scenes/Hospital/AbandonedHospital.unity";
        private const string BreakerOnSpritePath = "Assets/Art/Decorations/power_breaker_panel_on.png";
        private const string BreakerOffSpritePath = "Assets/Art/Decorations/power_breaker_panel_off.png";
        private const string NoPowerSpritePath = "Assets/Art/Decorations/prompt_no_power.png";
        private const string PromptESpritePath = "Assets/Art/Decorations/prompt_key_e.png";
        private const string SwitchOnSpritePath = "Assets/Art/Decorations/light_switch_on.png";
        private const string SwitchOffSpritePath = "Assets/Art/Decorations/light_switch_off.png";
        private const string SwitchPrefabPath = "Assets/Prefabs/Environment/PF_WallLightSwitch.prefab";
        private const string BreakerPrefabPath = "Assets/Prefabs/Environment/PF_MainPowerBreaker.prefab";
        private const string InstalledPrefKey = "TheLoopingHall_MainPowerBreaker_v1";

        static HospitalPowerBreakerInstaller()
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

        [MenuItem("Tools/The Looping Hall/Install Top Corridor Switch & Main Power Breaker")]
        public static void InstallPowerBreakerAndTopSwitch()
        {
            Scene active = SceneManager.GetActiveScene();
            Scene target = (active.IsValid() && active.path == ScenePath)
                ? active
                : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            if (!target.IsValid())
            {
                Debug.LogError("[PowerBreakerInstaller] Failed to open scene: " + ScenePath);
                return;
            }

            InstallIntoScene(target, saveScene: true);
            EditorPrefs.SetBool(InstalledPrefKey, true);
        }

        private static void InstallIntoScene(Scene scene, bool saveScene)
        {
            ConfigureSprites();

            Sprite breakerOn = AssetDatabase.LoadAssetAtPath<Sprite>(BreakerOnSpritePath);
            Sprite breakerOff = AssetDatabase.LoadAssetAtPath<Sprite>(BreakerOffSpritePath);
            Sprite keyESp = AssetDatabase.LoadAssetAtPath<Sprite>(PromptESpritePath);
            Sprite noPowerSp = AssetDatabase.LoadAssetAtPath<Sprite>(NoPowerSpritePath);
            Sprite switchOnSp = AssetDatabase.LoadAssetAtPath<Sprite>(SwitchOnSpritePath);
            Sprite switchOffSp = AssetDatabase.LoadAssetAtPath<Sprite>(SwitchOffSpritePath);

            UpdateWallSwitchPrefabWithNoPowerSprite(keyESp, noPowerSp);
            GameObject breakerPrefab = CreateOrUpdateBreakerPrefab(breakerOn, breakerOff, keyESp);

            // 1. Clean up old small ALL-hospital switches so ONLY MainPowerBreakerPanel controls main power
            GameObject switchesRoot = GameObject.Find("LightSwitches");
            if (switchesRoot == null) switchesRoot = new GameObject("LightSwitches");

            foreach (string oldMasterName in new[] { "Switch_LobbyMaster_AllHospital", "Switch_MasterBreaker_AllHospital" })
            {
                Transform oldT = switchesRoot.transform.Find(oldMasterName);
                if (oldT != null) Object.DestroyImmediate(oldT.gameObject);
            }

            // 2. Add Top Corridor (LoopingCorridor) wall light switches
            GameObject switchPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SwitchPrefabPath);
            UpsertRoomSwitch(switchesRoot.transform, switchPrefab, "Switch_LoopingCorridor_Center", new Vector2(56.0f, 73.5f), "LoopingCorridor", switchOnSp, switchOffSp, keyESp, noPowerSp);
            UpsertRoomSwitch(switchesRoot.transform, switchPrefab, "Switch_LoopingCorridor_West",   new Vector2(13.5f, 73.5f), "LoopingCorridor", switchOnSp, switchOffSp, keyESp, noPowerSp);

            // 3. Ensure all existing HospitalLightSwitch instances in scene have keyE + noPower sprites assigned
            var allSwitches = Object.FindObjectsByType<HospitalLightSwitch>(FindObjectsSortMode.None);
            foreach (var sw in allSwitches)
            {
                if (sw == null) continue;
                var so = new SerializedObject(sw);
                var pKey = so.FindProperty("promptKeyESprite");
                var pNoPow = so.FindProperty("promptNoPowerSprite");
                if (pKey != null && keyESp != null) pKey.objectReferenceValue = keyESp;
                if (pNoPow != null && noPowerSp != null) pNoPow.objectReferenceValue = noPowerSp;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(sw);
            }

            // 4. Place the distinct MainPowerBreakerPanel at Main Corridor East electrical station (91.5, 31.6)
            Vector2 breakerPos = new Vector2(91.5f, 31.6f);

            // Remove overlapping decorative electrical panel at that exact spot if present
            GameObject decorRoot = GameObject.Find("Decorations");
            if (decorRoot != null)
            {
                for (int i = decorRoot.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = decorRoot.transform.GetChild(i);
                    if (child.name.Contains("ElectricalPanel") &&
                        ((Vector2)child.position - breakerPos).sqrMagnitude < 2.25f)
                    {
                        Object.DestroyImmediate(child.gameObject);
                    }
                }
            }

            GameObject oldBreaker = GameObject.Find("MainPowerBreakerPanel");
            if (oldBreaker != null) Object.DestroyImmediate(oldBreaker);

            GameObject breakerInst = (GameObject)PrefabUtility.InstantiatePrefab(breakerPrefab, switchesRoot.transform);
            breakerInst.name = "MainPowerBreakerPanel";
            breakerInst.transform.position = new Vector3(breakerPos.x, breakerPos.y, 0f);
            EditorUtility.SetDirty(breakerInst);

            // 5. Make Trigger_OperatingRoom_Blackout trip ENTIRE hospital main power so player uses MainPowerBreakerPanel!
            GameObject orBlackout = GameObject.Find("Trigger_OperatingRoom_Blackout");
            if (orBlackout != null)
            {
                var tz = orBlackout.GetComponent<HospitalLightTriggerZone>();
                if (tz != null)
                {
                    tz.Configure("Trigger_OperatingRoom_Blackout", HospitalLightEventType.FlickerThenBlackout, "ALL", 1.8f, onEnter: true, once: true);
                    EditorUtility.SetDirty(tz);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene)
            {
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[PowerBreakerInstaller] Installed MainPowerBreakerPanel at {breakerPos} + LoopingCorridor switches (Total room switches={allSwitches.Length})!");
        }

        private static void ConfigureSprites()
        {
            foreach (string path in new[] { BreakerOnSpritePath, BreakerOffSpritePath, NoPowerSpritePath })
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

        private static void UpdateWallSwitchPrefabWithNoPowerSprite(Sprite keyESp, Sprite noPowerSp)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SwitchPrefabPath) == null) return;

            GameObject root = PrefabUtility.LoadPrefabContents(SwitchPrefabPath);
            try
            {
                var sw = root.GetComponent<HospitalLightSwitch>();
                if (sw != null)
                {
                    var so = new SerializedObject(sw);
                    var pKey = so.FindProperty("promptKeyESprite");
                    var pNoPow = so.FindProperty("promptNoPowerSprite");
                    if (pKey != null && keyESp != null) pKey.objectReferenceValue = keyESp;
                    if (pNoPow != null && noPowerSp != null) pNoPow.objectReferenceValue = noPowerSp;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, SwitchPrefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void SetLightTargetAllSortingLayers(Light2D light2D)
        {
            int[] allIds = SortingLayer.layers.Select(l => l.id).ToArray();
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

        private static GameObject CreateOrUpdateBreakerPrefab(Sprite onSp, Sprite offSp, Sprite keyESp)
        {
            Material litMat = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");
            Material unlitMat = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");

            GameObject root = new GameObject("PF_MainPowerBreaker");
            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = onSp;
            sr.sortingLayerName = "WalkInfront";
            sr.sortingOrder = 5;
            if (litMat != null) sr.sharedMaterial = litMat;

            // Emergency status beacon light (calm green when ON, pulsing red in pitch darkness when tripped OFF!)
            GameObject beaconObj = new GameObject("BreakerBeaconLED");
            beaconObj.transform.SetParent(root.transform, false);
            beaconObj.transform.localPosition = new Vector3(-0.25f, 0.35f, 0f);
            var beacon = beaconObj.AddComponent<Light2D>();
            beacon.lightType = Light2D.LightType.Point;
            beacon.color = new Color(0.32f, 0.94f, 0.58f, 1f);
            beacon.intensity = 0.35f;
            beacon.pointLightInnerRadius = 0.1f;
            beacon.pointLightOuterRadius = 1.5f;
            beacon.falloffIntensity = 0.6f;
            beacon.shadowsEnabled = false;
            SetLightTargetAllSortingLayers(beacon);

            // Floating unlit [E] prompt above the breaker cabinet
            GameObject promptObj = new GameObject("PromptKeyE");
            promptObj.transform.SetParent(root.transform, false);
            promptObj.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            var promptSr = promptObj.AddComponent<SpriteRenderer>();
            promptSr.sprite = keyESp;
            promptSr.sortingLayerName = "Decor";
            promptSr.sortingOrder = 9500;
            if (unlitMat != null) promptSr.sharedMaterial = unlitMat;
            promptSr.enabled = false;

            var panel = root.AddComponent<MainPowerBreakerPanel>();
            panel.Configure("MainPowerBreakerPanel", onSp, offSp, beacon, promptObj.transform, promptSr);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BreakerPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void UpsertRoomSwitch(
            Transform parent,
            GameObject switchPrefab,
            string name,
            Vector2 pos,
            string zone,
            Sprite onSp,
            Sprite offSp,
            Sprite keyESp,
            Sprite noPowerSp)
        {
            if (switchPrefab == null) return;
            Transform existing = parent.Find(name);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(switchPrefab, parent);
            inst.name = name;
            inst.transform.position = new Vector3(pos.x, pos.y, 0f);

            var sw = inst.GetComponent<HospitalLightSwitch>();
            Transform ledTf = inst.transform.Find("SwitchIndicatorLED");
            Transform promptTf = inst.transform.Find("PromptKeyE");
            Light2D led = ledTf != null ? ledTf.GetComponent<Light2D>() : null;
            SpriteRenderer promptSr = promptTf != null ? promptTf.GetComponent<SpriteRenderer>() : null;
            if (sw != null)
            {
                sw.Configure(name, zone, initialOn: true, onSp, offSp, led, promptTf, promptSr, keyESp, noPowerSp);
                EditorUtility.SetDirty(sw);
            }
        }
    }
}
