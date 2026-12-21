using System;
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
    /// Aligns the bottom edge of every furniture/prop BoxCollider2D precisely to its visual base,
    /// updates ShadowCaster2D collider shapes, configures the Player's grounded feet collider,
    /// and attaches YSortByFeet for accurate near-overhead top-down occlusion.
    /// </summary>
    public static class HospitalColliderFixer
    {
        private const string ScenePath = "Assets/Scenes/Hospital/AbandonedHospital.unity";

        // (prefabPath, colSize, colOffset, visualBottomY)
        private static readonly (string path, Vector2 size, Vector2 offset, float visBottomY)[] Specs =
        {
            ("Assets/Prefabs/Furniture/PF_BedsideCabinet.prefab",    new Vector2(0.80f, 0.70f), new Vector2(0f,  0.27f), -0.08f),
            ("Assets/Prefabs/Furniture/PF_ChairSingle.prefab",       new Vector2(0.67f, 0.65f), new Vector2(0f,  0.24f), -0.08f),
            ("Assets/Prefabs/Furniture/PF_ComputerDesk.prefab",      new Vector2(1.67f, 0.93f), new Vector2(0f,  0.34f), -0.13f),
            ("Assets/Prefabs/Furniture/PF_FilingCabinet.prefab",     new Vector2(0.80f, 0.95f), new Vector2(0f,  0.30f), -0.17f),
            ("Assets/Prefabs/Furniture/PF_Gurney.prefab",            new Vector2(2.42f, 0.89f), new Vector2(0f,  0.26f), -0.19f),
            ("Assets/Prefabs/Furniture/PF_HospitalBed_H.prefab",     new Vector2(2.54f, 1.02f), new Vector2(0f,  0.34f), -0.17f),
            ("Assets/Prefabs/Furniture/PF_HospitalBed_V_Clean.prefab", new Vector2(1.54f, 1.98f), new Vector2(0f, 0.51f), -0.48f),
            ("Assets/Prefabs/Furniture/PF_HospitalBed_V_Worn.prefab",  new Vector2(1.54f, 1.98f), new Vector2(0f, 0.51f), -0.48f),
            ("Assets/Prefabs/Furniture/PF_IVStand.prefab",           new Vector2(0.55f, 0.59f), new Vector2(0f, -0.01f), -0.30f),
            ("Assets/Prefabs/Furniture/PF_MedicalTray.prefab",       new Vector2(0.67f, 0.54f), new Vector2(0f,  0.12f), -0.15f),
            ("Assets/Prefabs/Furniture/PF_MedicineCabinet.prefab",   new Vector2(1.67f, 0.98f), new Vector2(0f,  0.32f), -0.17f),
            ("Assets/Prefabs/Furniture/PF_NurseCounter.prefab",      new Vector2(2.79f, 1.08f), new Vector2(0f,  0.37f), -0.17f),
            ("Assets/Prefabs/Furniture/PF_OfficeChair.prefab",       new Vector2(0.67f, 0.65f), new Vector2(0f,  0.24f), -0.08f),
            ("Assets/Prefabs/Furniture/PF_OperatingTable.prefab",    new Vector2(2.42f, 0.93f), new Vector2(0f,  0.30f), -0.17f),
            ("Assets/Prefabs/Furniture/PF_ReceptionCounter.prefab",  new Vector2(2.79f, 1.02f), new Vector2(0f,  0.34f), -0.17f),
            ("Assets/Prefabs/Furniture/PF_StorageShelf.prefab",      new Vector2(2.67f, 0.98f), new Vector2(0f,  0.32f), -0.17f),
            ("Assets/Prefabs/Furniture/PF_SurgicalLamp.prefab",      new Vector2(0.75f, 0.60f), new Vector2(0f,  0.13f), -0.17f),
            ("Assets/Prefabs/Furniture/PF_VitalsMonitor.prefab",     new Vector2(1.04f, 0.95f), new Vector2(0f,  0.24f), -0.23f),
            ("Assets/Prefabs/Furniture/PF_WaitingChairsRow.prefab",  new Vector2(2.54f, 0.78f), new Vector2(0f,  0.24f), -0.15f),
            ("Assets/Prefabs/Furniture/PF_Wheelchair.prefab",        new Vector2(1.17f, 0.82f), new Vector2(0f,  0.34f), -0.07f),
            ("Assets/Prefabs/Decorations/PF_CardboardBoxes.prefab",  new Vector2(1.17f, 0.68f), new Vector2(0f,  0.26f), -0.08f),
            ("Assets/Prefabs/Decorations/PF_MopBucket.prefab",       new Vector2(0.55f, 0.59f), new Vector2(0f,  0.21f), -0.08f),
            ("Assets/Prefabs/Decorations/PF_TrashBin.prefab",        new Vector2(0.55f, 0.49f), new Vector2(0f,  0.14f), -0.10f),
        };

        [MenuItem("Tools/The Looping Hall/Fix Furniture & Player Colliders")]
        public static void FixAllColliders()
        {
            int updatedPrefabs = 0;
            foreach (var spec in Specs)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(spec.path) == null)
                {
                    Debug.LogWarning("[ColliderFixer] Missing prefab: " + spec.path);
                    continue;
                }

                GameObject root = PrefabUtility.LoadPrefabContents(spec.path);
                try
                {
                    var box = root.GetComponent<BoxCollider2D>();
                    if (box == null) box = root.AddComponent<BoxCollider2D>();
                    box.size = spec.size;
                    box.offset = spec.offset;
                    box.isTrigger = false;

                    var ysort = root.GetComponent<YSortByFeet>();
                    if (ysort == null) ysort = root.AddComponent<YSortByFeet>();
                    ysort.Configure(spec.visBottomY, dynamicObject: false);

                    // Keep ShadowCaster2D bound cleanly to the updated BoxCollider2D
                    var caster = root.GetComponent<ShadowCaster2D>();
                    if (caster != null)
                    {
                        var so = new SerializedObject(caster);
                        var compProp = so.FindProperty("m_ShadowShape2DComponent");
                        if (compProp != null) compProp.objectReferenceValue = box;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(caster);
                    }

                    PrefabUtility.SaveAsPrefabAsset(root, spec.path);
                    updatedPrefabs++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            // Update Player grounded feet BoxCollider2D and YSortByFeet inside AbandonedHospital.unity
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError("[ColliderFixer] Failed to open scene: " + ScenePath);
                return;
            }

            var player = GameObject.Find("Player");
            if (player != null)
            {
                var pCol = player.GetComponent<BoxCollider2D>();
                if (pCol != null)
                {
                    // Grounded boots/feet collider so the player's head doesn't hit the bottom of furniture prematurely
                    pCol.size = new Vector2(0.68f, 0.50f);
                    pCol.offset = new Vector2(-0.02f, -0.70f);
                    EditorUtility.SetDirty(pCol);
                }

                var pSort = player.GetComponent<YSortByFeet>();
                if (pSort == null) pSort = player.AddComponent<YSortByFeet>();
                pSort.Configure(-0.95f, dynamicObject: true);
                EditorUtility.SetDirty(pSort);
            }

            // Refresh all YSortByFeet instances in the scene so sortingOrders are baked cleanly
            foreach (var ys in UnityEngine.Object.FindObjectsByType<YSortByFeet>(FindObjectsSortMode.None))
            {
                ys.UpdateSortingOrder();
                EditorUtility.SetDirty(ys);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[ColliderFixer] Updated {updatedPrefabs} furniture/prop prefabs + Player grounded feet collider + YSortByFeet!");
        }
    }
}
